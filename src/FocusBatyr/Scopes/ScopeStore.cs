using System.Globalization;

namespace FocusBatyr;

/// <summary>Owns the floors, entry history and recorded episodes for a set of registered staff members. Opening a scope reuses the store's registered duties.</summary>
public sealed partial class ScopeStore
{
    private readonly TimeProvider _time;
    private readonly Dictionary<Type, Duty> _duties = [];
    private readonly Dictionary<string, Duty> _names = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(FloorNode? Parent, Type Floor, string Key), FloorNode> _floors = [];
    private readonly Dictionary<(FloorNode? Parent, Type Floor), int> _nextNumber = [];
    private readonly Dictionary<EntryId, EntryRecord> _entries = [];
    private readonly Dictionary<EntryId, List<EntryRecord>> _confirmations = [];

    /// <summary>Registers each supplied staff member's duties and role during store creation.</summary>
    /// <param name="staff">The staff members that author the store's computed facts.</param>
    /// <param name="time">The clock for entry timestamps and staleness checks, defaulting to the system clock.</param>
    /// <exception cref="InvalidOperationException">Declarations contain duplicate kinds, colliding kind names, invalid handler signatures or invalid answer fields.</exception>
    public ScopeStore(IEnumerable<Staff> staff, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        foreach (var member in staff)
        {
            var declarations = new Duties();
            member.Declare(declarations);
            var author = member.GetType().Name;
            var roleBuilder = new RoleBuilder();
            member.DescribeRole(roleBuilder);
            var role = roleBuilder.Build(author);
            foreach (var declaration in declarations.Declarations)
            {
                var duty = declaration.Build(author, role);
                if (_duties.TryGetValue(duty.Kind, out var other))
                {
                    throw new InvalidOperationException(
                        $"Kind {duty.Kind.Name} has two authors: {other.Author} on {other.Floor.Name} and {duty.Author} on {duty.Floor.Name}.");
                }

                if (_names.TryGetValue(duty.Kind.Name, out other))
                {
                    throw new InvalidOperationException(
                        $"Kind name {duty.Kind.Name} is shared by {other.Kind.FullName} ({other.Author} on {other.Floor.Name}) "
                        + $"and {duty.Kind.FullName} ({duty.Author} on {duty.Floor.Name}).");
                }

                _duties.Add(duty.Kind, duty);
                _names.Add(duty.Kind.Name, duty);
            }
        }

        DeclaredKindNames = Array.AsReadOnly(_duties.Values.Where(duty => !duty.Asked).Select(duty => duty.Kind.Name).ToArray());
    }

    /// <summary>Lists the simple type names of automatic kinds, excluding asked facts.</summary>
    public IReadOnlyCollection<string> DeclaredKindNames { get; }

    /// <summary>Opens a root floor, reusing the existing floor when its type and key match.</summary>
    public Scope Open<TFloor>(string key = "root") where TFloor : IFloor => new(this, OpenFloor(null, typeof(TFloor), key));

    /// <summary>Looks up any entry by ID, including a fact version that is hidden or has been replaced.</summary>
    /// <exception cref="KeyNotFoundException">The ID does not identify an entry in this store.</exception>
    public EntryRecord GetEntry(EntryId id) => _entries[id];

    /// <summary>Returns the latest confirmation of the specified fact version, or <see langword="null"/> if it has none.</summary>
    public EntryRecord? GetConfirmation(EntryId factId) => _confirmations.GetValueOrDefault(factId)?[^1];

    /// <summary>Reports required inputs unavailable from automatic duties or givens, duties that need a projection but have no role, and dependency cycles. The check invokes no duties or confirmation handlers.</summary>
    /// <param name="given">The fact kinds the caller plans to supply.</param>
    public IReadOnlyList<string> Check(params Type[] given)
    {
        var supplied = given.ToHashSet();
        var problems = new List<string>();
        foreach (var duty in _duties.Values)
        {
            if (duty.Compute.NeedsProjection && duty.Role is null)
            {
                problems.Add($"{duty.Author}'s duty for {duty.Kind.Name} on {duty.Floor.Name} takes a Projection but has no role.");
            }

            foreach (var handler in duty.Handlers)
            {
                foreach (var input in handler.Inputs)
                {
                    if (input.IsFact && !input.Optional && input.Type != duty.Kind &&
                        FindDuty(input.Type) is not { Asked: false } && !supplied.Contains(input.Type))
                    {
                        var operation = handler == duty.Check ? "confirmation" : "duty";
                        problems.Add($"{duty.Author}'s {operation} for {duty.Kind.Name} on {duty.Floor.Name} requires {input.Type.Name}.");
                    }
                }
            }
        }

        var order = _duties.Values.Select((duty, index) => (duty, index)).ToDictionary(item => item.duty.Kind, item => item.index);
        var dependencies = _duties.Values.ToDictionary(duty => duty.Kind, duty => duty.Handlers
            .SelectMany(handler => handler.Inputs)
            .Where(input => input.IsFact && input.Type != duty.Kind && FindDuty(input.Type) is { Asked: false })
            .Select(input => input.Type).Distinct().ToArray());

        foreach (var start in order.Keys)
        {
            var path = new List<Type> { start };
            Visit(start);

            void Visit(Type current)
            {
                foreach (var next in dependencies[current])
                {
                    if (next == start)
                    {
                        var cycle = path.Append(start).Select(kind =>
                        {
                            var duty = _duties[kind];
                            return $"{kind.Name} ({duty.Author} on {duty.Floor.Name})";
                        });
                        problems.Add($"Dependency cycle: {string.Join(" -> ", cycle)}.");
                    }
                    else if (order[next] > order[start] && !path.Contains(next))
                    {
                        path.Add(next);
                        Visit(next);
                        path.RemoveAt(path.Count - 1);
                    }
                }
            }
        }

        return problems;
    }

    internal IEnumerable<Duty> AutomaticDuties => _duties.Values.Where(duty => !duty.Asked);
    internal DateTimeOffset Now => _time.GetUtcNow();
    internal Duty? FindDuty(Type kind) => _duties.GetValueOrDefault(kind);
    internal Duty? FindNamedDuty(string name) => _names.GetValueOrDefault(name);

    internal FloorNode OpenFloor(FloorNode? parent, Type floor, string? key)
    {
        if (key is null)
        {
            var number = _nextNumber.GetValueOrDefault((parent, floor), 1);
            do
            {
                key = $"{floor.Name.ToLowerInvariant()}-{number.ToString("00", CultureInfo.InvariantCulture)}";
                number++;
            }
            while (_floors.ContainsKey((parent, floor, key)));

            _nextNumber[(parent, floor)] = number;
        }

        if (!_floors.TryGetValue((parent, floor, key), out var node))
        {
            node = new FloorNode(floor, parent);
            _floors.Add((parent, floor, key), node);
        }

        return node;
    }

    internal EntryRecord Append(FloorNode node, Type kind, object value, string author, string? source,
        IEnumerable<EntryId> inputs, EntryRole role = EntryRole.Fact, string? speaker = null, EntryId? confirms = null,
        EpisodeId? episodeId = null)
    {
        var entry = new EntryRecord(new(Guid.NewGuid()), _entries.Count + 1L, node.Floor, kind, value, author,
            source, Array.AsReadOnly(inputs.Distinct().ToArray()), Now, role, speaker, confirms)
        {
            EpisodeId = episodeId,
        };
        _entries.Add(entry.Id, entry);
        node.Entries.Add(entry);
        if (confirms is { } factId)
        {
            if (!_confirmations.TryGetValue(factId, out var history))
            {
                history = [];
                _confirmations.Add(factId, history);
            }

            history.Add(entry);
        }

        return entry;
    }

    internal EntryRecord? LatestFact(FloorNode node, Type kind) =>
        node.Entries.FindLast(entry => entry.Role == EntryRole.Fact && entry.Kind == kind);

    internal EntryRecord[] Lines(FloorNode floor, Type stream)
    {
        var lines = new List<EntryRecord>();
        for (var node = floor; node is not null; node = node.Parent)
        {
            lines.AddRange(node.Entries.Where(entry => entry.Role == EntryRole.Said && entry.Kind == stream));
        }

        return lines.OrderBy(entry => entry.Sequence).ToArray();
    }

    internal bool HasNewerTrigger(FloorNode floor, StaleTrigger[] triggers, long after)
    {
        for (var node = floor; node is not null; node = node.Parent)
        {
            if (node.Entries.Any(entry => entry.Sequence > after && entry.Role != EntryRole.Confirmation &&
                triggers.Any(trigger => entry.Kind == trigger.Kind &&
                    (trigger.Speaker is null || entry.Speaker == trigger.Speaker))))
            {
                return true;
            }
        }

        return false;
    }

    internal static Type? StreamFloor(Type stream) => stream.GetInterfaces()
        .Append(stream)
        .SingleOrDefault(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IStream<>))
        ?.GetGenericArguments()[0];
}

internal sealed class FloorNode(Type floor, FloorNode? parent)
{
    internal Type Floor { get; } = floor;
    internal FloorNode? Parent { get; } = parent;
    internal List<EntryRecord> Entries { get; } = [];
    internal Dictionary<Type, TurnOutcome> Outcomes { get; } = [];
}

internal enum TurnOutcome
{
    Fresh,
    Stale,
    Missing,
    Abstained,
}
