using Microsoft.Extensions.DependencyInjection;
using System.Globalization;

namespace FocusBatyr;

/// <summary>Owns the in-memory floors and entry history for a FocusBatyr registration.</summary>
public sealed class ScopeStore
{
    private readonly FocusConfiguration _configuration;
    private readonly TimeProvider _time;
    private readonly Dictionary<(FloorNode? Parent, Type Floor, string Key), FloorNode> _floors = [];
    private readonly Dictionary<(FloorNode Parent, Type Floor), int> _nextNumber = [];
    private readonly Dictionary<EntryId, StoredEntry> _entries = [];
    private readonly Dictionary<string, Type> _namedTypes = new(StringComparer.Ordinal);
    // Executions that failed or returned null have no entry to carry their input history.
    private readonly List<ProviderExecution> _executions = [];
    private readonly Dictionary<EpisodeId, Episode> _episodes = [];
    private readonly IServiceScopeFactory _scopes;

    internal ScopeStore(FocusConfiguration configuration, TimeProvider time, IServiceScopeFactory scopes)
    {
        _configuration = configuration;
        _time = time;
        _scopes = scopes;
    }

    /// <summary>Opens a registered root floor, reusing it when the type and key match.</summary>
    public Scope Open<TFloor>(string key) where TFloor : IFloor => new(this, OpenFloor(null, typeof(TFloor), key));

    /// <summary>Retrieves a fact version by ID, including a version that has been replaced.</summary>
    /// <exception cref="KeyNotFoundException">The ID does not identify an entry in this store.</exception>
    /// <exception cref="InvalidCastException">The ID identifies an entry of a different kind.</exception>
    public Task<Entry<T>> GetEntryAsync<T>(EntryId id, CancellationToken ct = default) where T : class
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(GetEntry<T>(id));
    }

    /// <summary>Retrieves the exact version of a named fact by ID, including a version that has been replaced.</summary>
    /// <exception cref="KeyNotFoundException">The ID does not identify an entry in this store.</exception>
    /// <exception cref="InvalidCastException">The ID identifies an entry with a different name or value type.</exception>
    /// <exception cref="InvalidOperationException">The fact handle is the default value.</exception>
    public Task<Entry<T>> GetEntryAsync<T>(Fact<T> fact, EntryId id, CancellationToken ct = default) where T : class
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(GetEntry<T>(id, fact.Name));
    }

    private Entry<T> GetEntry<T>(EntryId id, string? name = null) where T : class =>
        new(FindEntry(id, new FactKey(typeof(T), name)), this);

    private StoredEntry FindEntry(EntryId id, FactKey key)
    {
        var entry = _entries[id];
        if (entry.Key != key)
        {
            throw new InvalidCastException($"Entry {id} is a {entry.Key.Description}, not a {key.Description}.");
        }

        return entry;
    }

    /// <summary>Formats an entry's causal history, including providers, view episodes, and changes.</summary>
    /// <exception cref="KeyNotFoundException">The ID does not identify an entry in this store.</exception>
    public Task<string> ExplainAsync(EntryId entryId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(Trace(_entries[entryId], [], ct).Format());
    }

    internal IReadOnlyCollection<Episode> Episodes => _episodes.Values;

    internal string Explain(MissingFact missing) => TraceMissing(missing).Format();

    private Explanation TraceMissing(MissingFact missing)
    {
        var causes = new List<Explanation>();
        if (missing.Cause is { } cause)
        {
            causes.Add(TraceMissing(cause));
        }

        if (missing.Episode is { } episode)
        {
            causes.Add(Explanation.For(episode));
        }

        causes.AddRange((missing.Inputs ?? []).Select(input => Trace(input, [], CancellationToken.None)));
        return new(missing.Detail, causes);
    }

    private Explanation Trace(StoredEntry entry, HashSet<EntryId> path, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var detail = $"{entry.Key.Name ?? entry.Kind.Name} [{entry.Id.Value}] by {entry.Author} at {entry.CreatedAt:O}";
        if (!path.Add(entry.Id))
        {
            return new(detail + " (already on this path)", []);
        }

        var causes = new List<Explanation>();
        if (entry.Execution is { } execution)
        {
            var inputs = new List<Explanation>();
            if (entry.EpisodeId is { } episodeId)
            {
                inputs.Add(Explanation.For(_episodes[episodeId]));
            }

            inputs.AddRange(execution.Inputs.Select(input => Trace(input, path, ct)));
            causes.Add(new($"Provider {execution.Provider.Name}", inputs));
        }

        foreach (var change in entry.Changes)
        {
            var changeDetail = $"{change.Kind} by {change.Author} at {change.At:O}";
            if (change.Because is { } because)
            {
                changeDetail += $" because [{because.Value}]";
                causes.Add(new(changeDetail,
                    _entries.TryGetValue(because, out var source) ? [Trace(source, path, ct)] : []));
            }
            else
            {
                causes.Add(new(changeDetail, []));
            }
        }

        path.Remove(entry.Id);
        return new(detail, causes);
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

    internal FactProvider? Provider(Type type) => _configuration.Providers.GetValueOrDefault(type);

    internal ViewProjections View(Type view) => FocusBatyrBuilder.RequireView(_configuration.Views, view);

    internal int HomeDepth(Type fact)
    {
        if (Kind(fact).HomeFloor is not Type home)
        {
            return int.MaxValue;
        }

        var depth = 0;
        for (Type? floor = home; floor is not null; floor = _configuration.Parents[floor])
        {
            depth++;
        }

        return depth;
    }

    internal Task<TResult> ReadAsync<TResult>(FloorNode chain, Func<IFacts, Task<TResult>> read, CancellationToken ct) =>
        RunOperationAsync(chain, operation => read(new OperationFacts(operation)), ct);

    internal async Task<TResult> RunOperationAsync<TResult>(
        FloorNode chain, Func<FactOperation, Task<TResult>> read, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await using var scope = _scopes.CreateAsyncScope();
        return await read(new FactOperation(this, chain, scope.ServiceProvider, ct));
    }

    internal void RecordEpisode(Episode? episode)
    {
        if (episode is not null)
        {
            _episodes.Add(episode.Id, episode);
        }
    }

    internal ProviderExecution RecordExecution(FactProvider provider, IEnumerable<StoredEntry> inputs, Episode? episode)
    {
        RecordEpisode(episode);
        var execution = new ProviderExecution(provider, inputs.DistinctBy(input => input.Id).ToArray(), episode);
        _executions.Add(execution);
        return execution;
    }

    internal StoredEntry Append(
        FloorNode floor, Type type, object value, string author, TimeSpan? staleAfter = null,
        ProviderExecution? execution = null)
    {
        var kind = Kind(type);
        if (kind.Local)
        {
            throw new InvalidOperationException($"Fact kind {type} is local and cannot be written to a floor.");
        }

        if (kind.Accumulates && staleAfter is not null)
        {
            throw new InvalidOperationException($"Accumulating fact kind {type} cannot expire.");
        }

        return AppendFloorEntry(floor, new FactKey(type), value, author, kind.Accumulates,
            staleAfter ?? kind.StaleAfter, execution);
    }

    internal EntryId AppendNamed<T>(FloorNode floor, string name, T value, string author) where T : class
    {
        var key = NamedKey(name, typeof(T));
        var entry = AppendFloorEntry(floor, key, value, author, accumulates: false);
        _namedTypes.TryAdd(name, key.ValueType);
        return entry.Id;
    }

    internal void AcceptNamed(FloorNode floor, FactKey key, EntryId id)
    {
        var entry = FindEntry(id, key);
        if (entry.Floor.Parent != floor)
        {
            throw new InvalidOperationException($"Entry {id} was not created on a direct child of this floor.");
        }

        ActivateFloorEntry(floor, entry, accumulates: false);
    }

    internal Entry<T>? ReadNamedEntry<T>(FloorNode floor, string name) where T : class
    {
        var key = NamedKey(name, typeof(T));
        var entry = floor.Visible(key).FirstOrDefault();
        return entry is null ? null : new Entry<T>(entry, this);
    }

    private FactKey NamedKey(string name, Type valueType)
    {
        if (_namedTypes.TryGetValue(name, out var registeredType) && registeredType != valueType)
        {
            throw new InvalidOperationException($"Named fact '{name}' stores {registeredType}, not {valueType}.");
        }

        return new FactKey(valueType, name);
    }

    private StoredEntry AppendFloorEntry(
        FloorNode floor, FactKey key, object value, string author, bool accumulates,
        TimeSpan? staleAfter = null, ProviderExecution? execution = null)
    {
        var entry = new StoredEntry(key, value, author, _time.GetUtcNow(), staleAfter, floor, execution);
        _entries.Add(entry.Id, entry);
        ActivateFloorEntry(floor, entry, accumulates);
        return entry;
    }

    private static void ActivateFloorEntry(FloorNode floor, StoredEntry entry, bool accumulates)
    {
        if (!floor.Entries.TryGetValue(entry.Key, out var active))
        {
            active = [];
            floor.Entries.Add(entry.Key, active);
        }

        if (!accumulates)
        {
            active.Clear();
        }

        active.Add(entry);
    }

    internal StoredEntry AppendLocal(
        LocalArea area, FloorNode chain, Type type, object value, string author, ProviderExecution execution)
    {
        // Reachable by EntryId for inputs and Explain, and absent from every floor's active list.
        var entry = new StoredEntry(new FactKey(type), value, author, _time.GetUtcNow(), staleAfter: null, chain, execution);
        _entries.Add(entry.Id, entry);
        area.Remember(entry);
        return entry;
    }

    internal void Change(FloorNode floor, Type type, EntryChangeKind change, string author, EntryId? because)
    {
        var kind = Kind(type);
        if (kind.Local)
        {
            throw new InvalidOperationException($"Fact kind {type} is local and has no floor entry.");
        }

        if (kind.Accumulates)
        {
            throw new InvalidOperationException($"Accumulating fact kind {type} does not support {change}.");
        }

        var entry = floor.Active(type).LastOrDefault();
        if (entry is null)
        {
            if (floor.Floor == kind.HomeFloor && change != EntryChangeKind.Confirm)
            {
                return;
            }

            throw new InvalidOperationException($"Floor {floor.Floor} has no active entry of kind {type}.");
        }

        Change(entry, change, author, because);
    }

    internal void Change(StoredEntry entry, EntryChangeKind change, string author, EntryId? because)
    {
        entry.Changes.Add(new(change, author, _time.GetUtcNow(), because));
        if (change == EntryChangeKind.Retract)
        {
            entry.Floor.Entries[entry.Key].Remove(entry);
        }
    }

    internal bool IsDirectlyStale(StoredEntry entry) => entry.IsDirectlyStale(_time.GetUtcNow());

    internal bool IsStale(StoredEntry entry) => IsDirectlyStale(entry) ||
        (entry.Key.Name is null && Kind(entry.Kind).StaleBehavior == StaleBehavior.Cascade &&
            CascadeGrounds(entry).Any(input => !StillServes(entry.Floor, input)));

    internal IEnumerable<StoredEntry> CascadeGrounds(StoredEntry entry)
    {
        var grounds = new List<StoredEntry>();
        Collect(entry);
        return grounds;

        void Collect(StoredEntry current)
        {
            foreach (var input in current.Inputs)
            {
                if (input.Kind == entry.Kind)
                {
                    continue;
                }

                if (Kind(input.Kind).Local)
                {
                    Collect(input);
                }
                else
                {
                    grounds.Add(input);
                }
            }
        }
    }

    internal bool StillServes(FloorNode chain, StoredEntry input, bool includeStale = false)
    {
        var kind = Kind(input.Kind);
        if (kind.HomeFloor is not Type home)
        {
            return false;
        }

        bool Candidate(StoredEntry entry) => !IsDirectlyStale(entry) || (includeStale && entry == input) ||
            (entry.Floor.Floor == home && Provider(input.Kind) is not null);

        if (kind.Accumulates)
        {
            return chain.Up().Contains(input.Floor) && input.Floor.Active(input.Kind).Contains(input);
        }

        return chain.Up().SelectMany(floor => floor.Active(input.Kind)).FirstOrDefault(Candidate) == input;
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
            node = new FloorNode(floor, parent, key);
            _floors.Add((parent, floor, key), node);
        }

        return node;
    }
}

internal sealed class FloorNode(Type floor, FloorNode? parent, string key)
{
    internal Type Floor { get; } = floor;
    internal FloorNode? Parent { get; } = parent;
    internal string Key { get; } = key;
    internal Dictionary<FactKey, List<StoredEntry>> Entries { get; } = [];

    internal IReadOnlyList<StoredEntry> Active(Type type) => Active(new FactKey(type));

    internal IEnumerable<StoredEntry> Visible(FactKey key) => Up().SelectMany(floor => floor.Active(key));

    private IReadOnlyList<StoredEntry> Active(FactKey key) => Entries.TryGetValue(key, out var entries) ? entries : [];

    internal IEnumerable<FloorNode> Up()
    {
        for (FloorNode? node = this; node is not null; node = node.Parent)
        {
            yield return node;
        }
    }
}
