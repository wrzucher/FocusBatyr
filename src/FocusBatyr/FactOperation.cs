using System.Reflection;

namespace FocusBatyr;

internal sealed record FactResolution(IReadOnlyList<StoredEntry> Entries, MissingFact? Missing = null)
{
    internal static FactResolution Single(StoredEntry entry) => new([entry]);
    internal static FactResolution Absent(MissingFact missing) => new([], missing);
}

internal sealed record ResolutionPath(FloorNode Floor, Type Kind, ResolutionPath? Parent, bool Local = false)
{
    internal IEnumerable<ResolutionPath> Up()
    {
        for (ResolutionPath? node = this; node is not null; node = node.Parent)
        {
            yield return node;
        }
    }
}

internal sealed class LocalArea(LocalArea? parent = null)
{
    private readonly Dictionary<Type, StoredEntry> _entries = [];

    internal StoredEntry? Find(Type kind) =>
        _entries.GetValueOrDefault(kind) ?? parent?.Find(kind);

    internal void Remember(StoredEntry entry) => _entries.Add(entry.Kind, entry);
}

internal sealed record ProviderCall(
    Type Kind, FloorNode Home, ResolutionPath Path, CancellationToken Token, LocalArea? Parent)
{
    internal LocalArea Area { get; } = new(Parent);
    internal List<StoredEntry> Inputs { get; } = [];
    internal Episode? Episode { get; init; }
}

internal sealed class FactOperation(ScopeStore store, FloorNode chain, IServiceProvider services, CancellationToken token)
{
    private readonly LocalArea _rootArea = new();
    private readonly Dictionary<(object Scope, Type Kind), MissingFact> _nullResults = [];

    internal CancellationToken Token => token;

    internal Entry<T> Entry<T>(StoredEntry entry) where T : class => new(entry, store);

    internal Entry<T> Entry<T>(StoredEntry entry, T value) where T : class => new(entry, store, value);

    internal ViewProjections View(Type view) => store.View(view);

    internal FocusMissingFactException Missing(Type kind, MissingFact missing) =>
        new(kind, missing, store.Explain(missing));

    internal async Task<ProjectedResolution> ProjectAsync(Projection projection, bool all, bool compute,
        ProviderCall? caller, Episode? episode, CancellationToken ct)
    {
        var result = await ReadAsync(projection.Fact, all, compute, caller, ct);
        var entries = new List<ProjectedEntry>();
        foreach (var entry in result.Entries)
        {
            ct.ThrowIfCancellationRequested();
            object value;
            try
            {
                value = await projection.Invoke(services, caller?.Home ?? chain, entry.Value, ct)
                    ?? throw new InvalidOperationException("The projection returned null.");
            }
            catch (Exception exception) when (!(exception is OperationCanceledException && ct.IsCancellationRequested))
            {
                throw new FocusException(
                    $"Projection {projection.Name} failed while showing {projection.Fact}.", exception);
            }

            entries.Add(new(entry, value));
            episode?.Inputs.Add(new(entry.Id, projection, (value as Text)?.Value));
        }

        ct.ThrowIfCancellationRequested();
        return new(entries, result.Missing);
    }

    internal async Task<IReadOnlyList<Text>> TextsAsync(Type view, IReadOnlyList<Type> excluded,
        bool compute, ProviderCall? caller, Episode? episode, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var projections = View(view).Texts.Where(projection => !excluded.Contains(projection.Fact))
            .OrderBy(projection => store.HomeDepth(projection.Fact))
            .ThenBy(projection => projection.Order)
            .ThenBy(projection => projection.Fact.Name, StringComparer.Ordinal)
            .ThenBy(projection => projection.Fact.AssemblyQualifiedName, StringComparer.Ordinal);
        var texts = new List<Text>();
        foreach (var projection in projections)
        {
            var result = await ProjectAsync(projection, store.Kind(projection.Fact).Accumulates,
                compute, caller, episode, ct);
            texts.AddRange(result.Entries.Select(entry => (Text)entry.Value));
        }

        return texts.AsReadOnly();
    }

    internal async Task<FactResolution> ReadAsync(
        Type type, bool all, bool compute, ProviderCall? caller, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var kind = store.Kind(type);
        if (kind.Accumulates != all)
        {
            throw new InvalidOperationException(kind.Accumulates
                ? $"Fact kind {type} accumulates. Read it with ReadAllAsync or GetAllAsync."
                : $"Fact kind {type} is single-value. Read it with ReadAsync or ResolveAsync.");
        }

        var leaf = caller?.Home ?? chain;
        FactResolution result;
        if (kind.Local)
        {
            result = await ReadLocalAsync(type, compute, caller, ct);
        }
        else if (caller?.Kind == type)
        {
            result = new(caller.Home.Active(type).ToArray(),
                new MissingFact($"No previous version of {type.Name} is stored on its home floor."));
        }
        else if (compute && !all)
        {
            result = await ResolveAsync(leaf, type, caller?.Path, ct);
        }
        else
        {
            var entries = all
                ? leaf.Up().Reverse().SelectMany(floor => floor.Active(type))
                : leaf.Up().SelectMany(floor => floor.Active(type)).Take(1);
            result = new(entries.ToArray());
        }

        caller?.Inputs.AddRange(result.Entries);
        return result;
    }

    private async Task<FactResolution> ReadLocalAsync(
        Type type, bool compute, ProviderCall? caller, CancellationToken ct)
    {
        // A local kind has no home floor, so reading it while it is being computed has no previous version.
        if (caller?.Kind == type)
        {
            return new([], new MissingFact($"No previous version of {type.Name} is stored for a local kind."));
        }

        var area = caller?.Area ?? _rootArea;
        if (area.Find(type) is { } found)
        {
            return FactResolution.Single(found);
        }

        if (!compute)
        {
            return new([]);
        }

        var provider = store.Provider(type);
        if (provider is null)
        {
            return FactResolution.Absent(new MissingFact($"No provider is available for local kind {type.Name}."));
        }

        // A durable provider starts a separate local chain. Within the same chain, A -> B -> A is a cycle.
        var path = new ResolutionPath(caller?.Home ?? chain, type, caller?.Path, Local: true);
        var repeated = path.Parent?.Up().TakeWhile(step => step.Local).FirstOrDefault(step => step.Kind == type);
        if (repeated is not null)
        {
            var cycle = path.Up().Reverse().SkipWhile(step => !ReferenceEquals(step, repeated));
            throw new FocusCycleException(string.Join(" -> ", cycle.Select(step => step.Kind.Name)));
        }

        return await ComputeAsync(provider, path, stale: null, area, ct);
    }

    private Task<FactResolution> ResolveAsync(
        FloorNode leaf, Type type, ResolutionPath? parent, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var kind = store.Kind(type);
        var home = leaf.Up().FirstOrDefault(floor => floor.Floor == kind.HomeFloor);
        var path = new ResolutionPath(home ?? leaf, type, parent);
        bool SameFact(ResolutionPath step) => step.Floor == path.Floor && step.Kind == type;
        if (parent?.Up().Any(SameFact) == true)
        {
            var cycle = path.Up().Reverse().SkipWhile(step => !SameFact(step));
            throw new FocusCycleException(string.Join(" -> ", cycle.Select(step => step.Kind.Name)));
        }

        var provider = home is null ? null : store.Provider(type);
        return ResolveSingleAsync(leaf, path, home, provider, ct);
    }

    private async Task<FactResolution> ResolveSingleAsync(
        FloorNode leaf, ResolutionPath path, FloorNode? home, FactProvider? provider, CancellationToken ct)
    {
        MissingFact? failure = null;
        foreach (var floor in leaf.Up())
        {
            var entry = floor.Active(path.Kind).LastOrDefault();
            if (entry is not null && await IsFreshAsync(entry, path, ct))
            {
                return FactResolution.Single(entry);
            }

            if (floor == home && provider is not null)
            {
                var computed = await ComputeAsync(provider, path, entry, destination: null, ct);
                if (computed.Entries.Count != 0)
                {
                    return computed;
                }

                failure = computed.Missing;
            }
        }

        var homeType = store.Kind(path.Kind).HomeFloor;
        return FactResolution.Absent(failure ?? new MissingFact(home is null
            ? $"Home floor {homeType?.Name} for {path.Kind.Name} is absent from the chain."
            : $"No fresh entry or provider is available for {path.Kind.Name}."));
    }

    private async Task<bool> IsFreshAsync(StoredEntry entry, ResolutionPath path, CancellationToken ct)
    {
        if (store.IsDirectlyStale(entry))
        {
            return false;
        }

        if (store.Kind(entry.Kind).StaleBehavior != StaleBehavior.Cascade)
        {
            return true;
        }

        var unchanged = true;
        foreach (var inputs in store.CascadeGrounds(entry).GroupBy(input => input.Kind))
        {
            // If a newer input is already visible, there is no old input left to refresh.
            if (inputs.Any(input => !store.StillServes(entry.Floor, input, includeStale: true)))
            {
                unchanged = false;
                continue;
            }

            if (!store.Kind(inputs.Key).Accumulates)
            {
                var current = await ResolveAsync(entry.Floor, inputs.Key, path, ct);
                unchanged &= inputs.All(input => current.Entries.Contains(input));
            }
        }

        return unchanged;
    }

    private async Task<FactResolution> ComputeAsync(
        FactProvider provider, ResolutionPath path, StoredEntry? stale, LocalArea? destination, CancellationToken ct)
    {
        // A local result belongs to the requesting call. A durable result always belongs to its home floor.
        var scope = (object?)destination ?? path.Floor;
        if (_nullResults.TryGetValue((scope, provider.Kind), out var previous))
        {
            Withdraw(stale, provider);

            return FactResolution.Absent(previous);
        }

        var call = new ProviderCall(provider.Kind, path.Floor, path, ct, destination)
        {
            Episode = provider.View is null ? null : new Episode(provider.View)
        };
        var arguments = new object?[provider.Parameters.Count];
        for (var index = 0; index < arguments.Length; index++)
        {
            var parameter = provider.Parameters[index];
            if (parameter.Source is ParameterSource.Fact or ParameterSource.List)
            {
                var all = parameter.Source == ParameterSource.List;
                object?[] values;
                MissingFact? missing;
                if (parameter.Projection is { } projection)
                {
                    var input = await ProjectAsync(projection, all, compute: true, call, call.Episode, ct);
                    values = input.Entries.Select(entry => entry.Value).ToArray();
                    missing = input.Missing;
                }
                else
                {
                    var input = await ReadAsync(parameter.Type, all, compute: true, call, ct);
                    values = input.Entries.Select(entry => entry.Value).ToArray();
                    missing = input.Missing;
                }

                if (!all && !parameter.Optional && values.Length == 0)
                {
                    Withdraw(stale, provider);

                    return FactResolution.Absent(new MissingFact(
                        $"{provider.Name} could not run: required input {parameter.Type.Name} is unavailable.",
                        missing, Inputs: call.Inputs.ToArray()));
                }

                arguments[index] = all ? Values(parameter.Type, values) : values.FirstOrDefault();
            }
            else
            {
                arguments[index] = parameter.Source switch
                {
                    ParameterSource.Key => GetKey(call.Home, parameter.Type),
                    ParameterSource.Facts => provider.ViewFacts?.Invoke(this, call) ?? new OperationFacts(this, call),
                    ParameterSource.Texts => await TextsAsync(provider.View!, provider.Parameters
                        .Select(input => input.Projection?.Fact).OfType<Type>().ToArray(),
                        compute: true, call, call.Episode, ct),
                    _ => ct
                };
            }
        }

        ct.ThrowIfCancellationRequested();
        object? value;
        ProviderExecution execution;
        try
        {
            var service = provider.Method.Resolve(services);
            try
            {
                value = await provider.Method.Invoke(service, arguments);
            }
            finally
            {
                execution = store.RecordExecution(provider, call.Inputs, call.Episode);
            }
        }
        catch (FocusMissingFactException exception)
        {
            Withdraw(stale, provider);

            return FactResolution.Absent(new MissingFact(
                $"{provider.Name} could not obtain a required input.", exception.Missing, call.Episode, call.Inputs.DistinctBy(input => input.Id).ToArray()));
        }
        catch (Exception exception) when (exception is not FocusException &&
            !(exception is OperationCanceledException && ct.IsCancellationRequested))
        {
            throw new FocusException($"Provider {provider.Name} failed while computing {provider.Kind}.", exception);
        }

        ct.ThrowIfCancellationRequested();
        if (value is null)
        {
            var missing = new MissingFact($"{provider.Name} returned null for {provider.Kind.Name}.",
                Episode: execution.Episode, Inputs: execution.Inputs);
            _nullResults[(scope, provider.Kind)] = missing;
            Withdraw(stale, provider);

            return FactResolution.Absent(missing);
        }

        var computed = destination is null
            ? store.Append(call.Home, provider.Kind, value, provider.Author, execution: execution)
            : store.AppendLocal(destination, call.Home, provider.Kind, value, provider.Author, execution);
        return FactResolution.Single(computed);
    }

    private void Withdraw(StoredEntry? entry, FactProvider provider)
    {
        if (entry is not null && entry.Floor.Active(entry.Kind).Contains(entry))
        {
            store.Change(entry, EntryChangeKind.Retract, provider.Author, because: null);
        }
    }

    internal static object? GetKey(FloorNode home, Type parameterType)
    {
        var keyType = Nullable.GetUnderlyingType(parameterType) ?? parameterType;
        var floor = keyType.GetGenericArguments()[0];
        var node = home.Up().FirstOrDefault(node => node.Floor == floor);
        if (node is not null)
        {
            return Activator.CreateInstance(keyType, BindingFlags.Instance | BindingFlags.NonPublic,
                null, [node.Key], null);
        }

        return keyType != parameterType ? null : throw new FocusException($"Required floor {floor} is absent from the chain.");
    }

    private static Array Values(Type item, object?[] entries)
    {
        var values = Array.CreateInstance(item, entries.Length);
        Array.Copy(entries, values, entries.Length);

        return values;
    }
}
