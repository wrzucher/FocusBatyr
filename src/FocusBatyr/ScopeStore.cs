using System.Globalization;

namespace FocusBatyr;

/// <summary>Owns the in-memory floors and entry history for a FocusBatyr registration.</summary>
public sealed class ScopeStore
{
    private readonly FocusConfiguration _configuration;
    private readonly TimeProvider _time;
    private readonly Dictionary<(FloorNode? Parent, Type Floor, string Key), FloorNode> _floors = [];
    private readonly Dictionary<(FloorNode Parent, Type Floor), int> _nextNumber = [];
    private readonly Dictionary<EntryId, object> _entries = [];

    internal ScopeStore(FocusConfiguration configuration, TimeProvider time)
    {
        _configuration = configuration;
        _time = time;
    }

    /// <summary>Opens a registered root floor, reusing it when the type and key match.</summary>
    public Scope Open<TFloor>(string key) where TFloor : IFloor => new(this, OpenFloor(null, typeof(TFloor), key));

    /// <summary>Retrieves a fact version by ID, including a version that has been replaced.</summary>
    /// <exception cref="KeyNotFoundException">The ID does not identify an entry in this store.</exception>
    /// <exception cref="InvalidCastException">The ID identifies an entry of a different kind.</exception>
    public Task<Entry<T>> GetEntryAsync<T>(EntryId id, CancellationToken ct = default) where T : class
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult((Entry<T>)_entries[id]);
    }

    internal FloorNode OpenFloor(FloorNode? parent, Type floor, string key)
    {
        RequireParent(floor, parent);
        return OpenRegisteredFloor(parent, floor, key);
    }

    internal FloorNode OpenNextFloor(FloorNode parent, Type floor)
    {
        RequireParent(floor, parent);
        var number = _nextNumber.GetValueOrDefault((parent, floor), 1);
        string key;
        do
        {
            key = $"{floor.Name.ToLowerInvariant()}-{number.ToString("00", CultureInfo.InvariantCulture)}";
            number++;
        }
        while (_floors.ContainsKey((parent, floor, key)));

        var child = OpenRegisteredFloor(parent, floor, key);
        _nextNumber[(parent, floor)] = number;
        return child;
    }

    internal FactKind Kind(Type type) => _configuration.Kinds.TryGetValue(type, out var kind)
        ? kind
        : throw new InvalidOperationException($"Fact kind {type} is not registered.");

    internal EntryId Append<T>(FloorNode floor, T value, string author) where T : class
    {
        var entry = new Entry<T>(value, author, _time.GetUtcNow());
        _entries.Add(entry.Id, entry);
        if (!floor.Entries.TryGetValue(typeof(T), out var versions))
        {
            versions = [];
            floor.Entries.Add(typeof(T), versions);
        }

        versions.Add(entry);
        return entry.Id;
    }

    private void RequireParent(Type floor, FloorNode? parent)
    {
        if (!_configuration.Parents.TryGetValue(floor, out var expected))
        {
            throw new InvalidOperationException($"Floor {floor} is not registered.");
        }

        if (expected != parent?.Floor)
        {
            throw new InvalidOperationException($"Floor {floor} requires {expected?.ToString() ?? "no parent"}; requested under {parent?.Floor.ToString() ?? "no parent"}.");
        }
    }

    private FloorNode OpenRegisteredFloor(FloorNode? parent, Type floor, string key)
    {
        if (!_floors.TryGetValue((parent, floor, key), out var node))
        {
            node = new FloorNode(floor, parent);
            _floors.Add((parent, floor, key), node);
        }

        return node;
    }
}

internal sealed class FloorNode(Type floor, FloorNode? parent)
{
    internal Type Floor { get; } = floor;
    internal FloorNode? Parent { get; } = parent;
    internal Dictionary<Type, List<object>> Entries { get; } = [];
}
