namespace FocusBatyr;

/// <summary>Identifies a fact entry, including a replaced version.</summary>
public readonly record struct EntryId
{
    /// <summary>Creates an entry ID from its stored value.</summary>
    public EntryId(Guid value) => Value = value;

    /// <summary>Gets the unique value assigned by the store.</summary>
    public Guid Value { get; }
}

/// <summary>A stored version of a fact and its write metadata.</summary>
public sealed class Entry<T> where T : class
{
    private readonly StoredEntry _entry;
    private readonly ScopeStore _store;

    internal Entry(StoredEntry entry, ScopeStore store, T value)
    {
        _entry = entry;
        _store = store;
        Value = value;
    }

    // A projection of the result must not disclose the text shown to its provider.
    internal Entry(StoredEntry entry, ScopeStore store) : this(entry, store, (T)entry.Value) =>
        ShownCards = entry.ShownCards;

    /// <summary>Gets the ID used to retrieve this version from the store.</summary>
    public EntryId Id => _entry.Id;

    /// <summary>Gets the recorded fact value.</summary>
    public T Value { get; }

    /// <summary>Gets the author recorded for the write.</summary>
    public string Author => _entry.Author;

    /// <summary>Gets the UTC timestamp assigned by the store's clock.</summary>
    public DateTimeOffset CreatedAt => _entry.CreatedAt;

    /// <summary>Gets whether this entry is stale on its floor.</summary>
    public bool IsStale => _store.IsStale(_entry);

    /// <summary>Gets the IDs of entries received or read by the computation.</summary>
    public IReadOnlyList<EntryId> InputIds => _entry.InputIds;

    /// <summary>Gets the original text cards for this result. Null for projected entries,
    /// direct writes and providers without a view. Reading these cards runs no providers or projections.</summary>
    public IReadOnlyList<ShownCard>? ShownCards { get; }
}

internal enum EntryChangeKind { Stale, Confirm, Retract }

internal sealed record EntryChange(EntryChangeKind Kind, string Author, DateTimeOffset At, EntryId? Because);

internal readonly record struct FactKey(Type ValueType, string? Name = null)
{
    internal string Description => Name is null ? ValueType.ToString() : $"'{Name}' ({ValueType})";
}

internal sealed class StoredEntry(
    FactKey key, object value, string author, DateTimeOffset createdAt, TimeSpan? staleAfter,
    FloorNode floor, ProviderExecution? execution)
{
    internal EntryId Id { get; } = new(Guid.NewGuid());
    internal FactKey Key { get; } = key;
    internal Type Kind => Key.ValueType;
    internal object Value { get; } = value;
    internal string Author { get; } = author;
    internal DateTimeOffset CreatedAt { get; } = createdAt;
    internal FloorNode Floor { get; } = floor;
    internal ProviderExecution? Execution { get; } = execution;
    internal IReadOnlyList<ShownCard>? ShownCards { get; } = execution?.Episode?.CaptureShownCards();
    internal EpisodeId? EpisodeId { get; } = execution?.Episode?.Id;
    internal IReadOnlyList<StoredEntry> Inputs => Execution?.Inputs ?? [];
    internal IReadOnlyList<EntryId> InputIds => Execution?.InputIds ?? [];
    internal List<EntryChange> Changes { get; } = [];

    internal bool IsDirectlyStale(DateTimeOffset now)
    {
        var change = Changes.LastOrDefault(change => change.Kind != EntryChangeKind.Retract);
        return change?.Kind == EntryChangeKind.Stale ||
            (staleAfter is { } period && now - (change?.At ?? CreatedAt) >= period);
    }
}
