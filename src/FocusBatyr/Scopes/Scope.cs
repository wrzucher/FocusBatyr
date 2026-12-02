using System.Reflection;
using System.Runtime.ExceptionServices;

namespace FocusBatyr;

public sealed class Scope
{
    private readonly ScopeStore _store;
    private readonly FloorNode _leaf;
    private readonly Invocation? _invocation;

    internal Scope(ScopeStore store, FloorNode leaf) : this(store, leaf, null)
    {
    }

    private Scope(ScopeStore store, FloorNode leaf, Invocation? invocation)
    {
        _store = store;
        _leaf = leaf;
        _invocation = invocation;
    }

    public Scope Then<TFloor>(string? key = null) where TFloor : IFloor =>
        new(_store, _store.OpenFloor(_leaf, typeof(TFloor), key), _invocation);

    public Scope At<TFloor>() where TFloor : IFloor =>
        new(_store, RequireFloor(typeof(TFloor), _leaf), _invocation);

    public EntryId Set<T>(T value, string source) where T : notnull =>
        _store.Append(_leaf, typeof(T), value, source, source, []).Id;

    public EntryId Say<TStream>(string speaker, object payload, string? source = null) =>
        _store.Append(StreamNode<TStream>(), typeof(TStream), payload, speaker, source, [], EntryRole.Said, speaker).Id;

    public IReadOnlyList<(string Speaker, object Payload)> Said<TStream>()
    {
        var lines = _store.Lines(_leaf, typeof(TStream));
        foreach (var line in lines)
        {
            Track(line);
        }

        return lines.Select(line => (line.Speaker!, line.Value)).ToArray();
    }

    public EntryRecord? Entry<T>()
    {
        var entry = FindVisible(typeof(T));
        Track(entry);
        return entry;
    }

    public async Task<T?> GetAsync<T>(CancellationToken ct = default) where T : class
    {
        var entry = await ResolveFactAsync(typeof(T), _invocation?.Resolution ?? new Resolution(), ct);
        Track(entry);
        return (T?)entry?.Value;
    }

    public async Task<IReadOnlyList<string>> EnsureAsync(IEnumerable<string> names, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var resolution = _invocation?.Resolution ?? new Resolution();
        var unavailable = new List<string>();
        foreach (var name in names)
        {
            if (_store.FindNamedDuty(name) is { Asked: false } duty)
            {
                Track(await ResolveFactAsync(duty.Kind, resolution, ct));
            }
            else
            {
                unavailable.Add(name);
            }
        }

        return unavailable;
    }

    public async Task ComputeAllAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var resolution = _invocation?.Resolution ?? new Resolution();
        foreach (var duty in _store.AutomaticDuties)
        {
            if (FindFloor(duty.Floor, _leaf) is not null)
            {
                Track(await ResolveFactAsync(duty.Kind, resolution, ct));
            }
        }
    }

    public async Task<T?> AskAsync<T>(CancellationToken ct = default) where T : class
    {
        ct.ThrowIfCancellationRequested();
        if (_store.FindDuty(typeof(T)) is not { Asked: true } duty)
        {
            throw new InvalidOperationException($"Kind {typeof(T).Name} has no asked duty.");
        }

        var floor = FindFloor(duty.Floor, _leaf);
        if (floor is null)
        {
            return null;
        }

        var resolution = _invocation?.Resolution ?? new Resolution();
        Enter(duty, floor, resolution);
        try
        {
            var previous = _store.LatestFact(floor, duty.Kind);
            var result = await CallAsync(duty, duty.Compute, previous, resolution, ct);
            if (result.Value is null)
            {
                return null;
            }

            var entry = _store.Append(floor, duty.Kind, result.Value, duty.Author, duty.Source, result.Inputs,
                episodeId: result.Episode);
            Track(entry);
            return (T)entry.Value;
        }
        finally
        {
            resolution.Active.Remove((floor, duty.Kind));
        }
    }

    private void Track(EntryRecord? entry)
    {
        if (entry is not null)
        {
            _invocation?.Inputs.Add(entry.Id);
        }
    }

    private static FloorNode? FindFloor(Type floor, FloorNode? start)
    {
        for (var node = start; node is not null; node = node.Parent)
        {
            if (node.Floor == floor)
            {
                return node;
            }
        }

        return null;
    }

    private static FloorNode RequireFloor(Type floor, FloorNode start) =>
        FindFloor(floor, start) ?? throw new InvalidOperationException($"Floor {floor.Name} is missing from the chain.");

    private FloorNode StreamNode<TStream>()
    {
        var stream = typeof(TStream);
        var floor = ScopeStore.StreamFloor(stream)
            ?? throw new InvalidOperationException($"Stream {stream.Name} must declare its floor through IStream<TFloor>.");
        return FindFloor(floor, _leaf)
            ?? throw new InvalidOperationException($"Stream {stream.Name} needs floor {floor.Name}, which is missing from the chain.");
    }

    private EntryRecord? FindVisible(Type kind)
    {
        var duty = _store.FindDuty(kind);
        var outcome = _leaf.Outcomes.GetValueOrDefault(kind);
        var hiddenFloor = duty is not null && (outcome is TurnOutcome.Abstained or TurnOutcome.Missing)
            ? FindFloor(duty.Floor, _leaf)
            : null;

        for (var node = _leaf; node is not null; node = node.Parent)
        {
            if (node != hiddenFloor && _store.LatestFact(node, kind) is { } entry)
            {
                return entry;
            }
        }

        return null;
    }

    private async Task<EntryRecord?> ResolveFactAsync(Type kind, Resolution resolution, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var duty = _store.FindDuty(kind);
        var floor = duty is { Asked: false } ? FindFloor(duty.Floor, _leaf) : null;
        if (duty is null || floor is null)
        {
            return FindVisible(kind);
        }

        for (var node = _leaf; node != floor; node = node.Parent!)
        {
            if (_store.LatestFact(node, kind) is { } local)
            {
                return local;
            }
        }

        var previous = _store.LatestFact(floor, kind);
        var hasOutcome = _leaf.Outcomes.TryGetValue(kind, out var outcome);
        if (hasOutcome && outcome == TurnOutcome.Abstained)
        {
            return null;
        }

        if (hasOutcome && outcome == TurnOutcome.Fresh)
        {
            return previous;
        }

        Enter(duty, floor, resolution);
        try
        {
            if (previous is not null && !hasOutcome)
            {
                if (!IsStale(duty, floor, previous))
                {
                    _leaf.Outcomes[kind] = TurnOutcome.Fresh;
                    return previous;
                }

                outcome = TurnOutcome.Stale;
                _leaf.Outcomes[kind] = outcome;
            }

            if (previous is not null && outcome == TurnOutcome.Stale && duty.Check is { } check)
            {
                var confirmation = await CallAsync(duty, check, previous, resolution, ct);
                if (confirmation.Value is true)
                {
                    _store.Append(floor, kind, previous.Value, duty.Author, null, confirmation.Inputs,
                        EntryRole.Confirmation, confirms: previous.Id);
                    _leaf.Outcomes[kind] = TurnOutcome.Fresh;
                    return previous;
                }
            }

            var result = await CallAsync(duty, duty.Compute, previous, resolution, ct);
            if (result.Value is null)
            {
                _leaf.Outcomes[kind] = result.Ran ? TurnOutcome.Abstained : TurnOutcome.Missing;
                return null;
            }

            var entry = _store.Append(floor, kind, result.Value, duty.Author, duty.Source, result.Inputs,
                episodeId: result.Episode);
            _leaf.Outcomes[kind] = TurnOutcome.Fresh;
            return entry;
        }
        finally
        {
            resolution.Active.Remove((floor, kind));
        }
    }

    private static void Enter(Duty duty, FloorNode floor, Resolution resolution)
    {
        if (!resolution.Active.Add((floor, duty.Kind)))
        {
            throw new InvalidOperationException(
                $"Dependency cycle while resolving {duty.Kind.Name} by {duty.Author} on {duty.Floor.Name}.");
        }
    }

    private bool IsStale(Duty duty, FloorNode floor, EntryRecord entry)
    {
        foreach (var trigger in duty.Triggers)
        {
            var triggerFloor = _store.FindDuty(trigger.Kind)?.Floor ?? ScopeStore.StreamFloor(trigger.Kind);
            if (triggerFloor is not null && FindFloor(triggerFloor, floor) is null)
            {
                throw new InvalidOperationException(
                    $"{duty.Author}'s {duty.Kind.Name} on {duty.Floor.Name} cannot use {trigger.Kind.Name} on {triggerFloor.Name} "
                    + "as a staleness trigger. The trigger must live on the same floor or an ancestor.");
            }
        }

        var baseline = _store.GetConfirmation(entry.Id) ?? entry;
        return (duty.Period is { } period && _store.Now - baseline.CreatedAt > period) ||
            (duty.Triggers.Length > 0 && _store.HasNewerTrigger(floor, duty.Triggers, baseline.Sequence));
    }

    private async Task<(bool Ran, object? Value, IEnumerable<EntryId> Inputs, EpisodeId? Episode)> CallAsync(
        Duty duty, Handler handler, EntryRecord? previous, Resolution resolution, CancellationToken ct)
    {
        var invocation = new Invocation(resolution);
        var frame = new Scope(_store, _leaf, invocation);
        var arguments = new object?[handler.Inputs.Length];

        for (var i = 0; i < arguments.Length; i++)
        {
            var input = handler.Inputs[i];
            if (input.Type == typeof(Scope))
            {
                arguments[i] = frame;
            }
            else if (input.Type == typeof(CancellationToken))
            {
                arguments[i] = ct;
            }
            else if (input.IsFact)
            {
                var entry = input.Type == duty.Kind
                    ? previous
                    : await ResolveFactAsync(input.Type, resolution, ct);
                if (entry is null && !input.Optional)
                {
                    return (false, null, [], null);
                }

                if (entry is not null)
                {
                    invocation.Inputs.Add(entry.Id);
                    arguments[i] = entry.Value;
                }
            }
        }

        try
        {
            EpisodeId? episode = null;
            if (handler.NeedsProjection)
            {
                var role = duty.Role ?? throw new InvalidOperationException($"Staff member {duty.Author} has no role.");
                // Resolve the delegate's fact inputs before taking the view of the turn.
                var projection = ProjectionBuilder.Build(role, duty.Answer, frame.FindVisible,
                    stream => _store.Lines(_leaf, stream));
                for (var i = 0; i < arguments.Length; i++)
                {
                    if (handler.Inputs[i].Type == typeof(Projection))
                    {
                        arguments[i] = projection;
                    }
                }

                episode = _store.RecordEpisode(projection);
                invocation.Inputs.AddRange(projection.InstructionCards.Concat(projection.Cards).Select(card => card.Entry));
                invocation.Inputs.AddRange(projection.Streams.SelectMany(stream => stream.Lines).Select(line => line.Entry));
            }

            var value = await handler.RunAsync(arguments);
            return (true, value, invocation.Inputs, episode);
        }
        catch (Exception exception)
        {
            var cause = exception is TargetInvocationException { InnerException: { } inner } ? inner : exception;
            if (cause is FactException)
            {
                ExceptionDispatchInfo.Throw(cause);
            }

            throw new FactException(duty, cause);
        }
    }

    private sealed class Resolution
    {
        internal HashSet<(FloorNode Floor, Type Kind)> Active { get; } = [];
    }

    private sealed class Invocation(Resolution resolution)
    {
        internal Resolution Resolution { get; } = resolution;
        internal List<EntryId> Inputs { get; } = [];
    }
}
