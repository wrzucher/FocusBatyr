namespace FocusBatyr;

/// <summary>A handle to the chain of floors ending at the current floor.</summary>
public sealed class Scope
{
    private readonly ScopeStore _store;
    private readonly FloorNode _leaf;

    internal Scope(ScopeStore store, FloorNode leaf)
    {
        _store = store;
        _leaf = leaf;
    }

    /// <summary>Opens a direct child floor, reusing it when the type and key match.</summary>
    public Scope Then<TFloor>(string key) where TFloor : IFloor =>
        new(_store, _store.OpenFloor(_leaf, typeof(TFloor), key));

    /// <summary>Opens the next sequential child floor of the specified type.</summary>
    public Task<Scope> NextAsync<TFloor>(CancellationToken ct = default) where TFloor : IFloor
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(new Scope(_store, _store.OpenNextFloor(_leaf, typeof(TFloor))));
    }

    /// <summary>Returns the chain ending at the specified floor type.</summary>
    /// <exception cref="InvalidOperationException">The floor type is absent from the chain.</exception>
    public Scope At<TFloor>() where TFloor : IFloor
    {
        var node = _leaf.Up().FirstOrDefault(node => node.Floor == typeof(TFloor));
        if (node is not null)
        {
            return new Scope(_store, node);
        }

        throw new InvalidOperationException($"Floor {typeof(TFloor)} is missing from the chain.");
    }

    /// <summary>Appends a fact to the current floor and returns the new version's ID.</summary>
    public Task<EntryId> SetAsync<T>(T value, string author, CancellationToken ct = default) where T : class =>
        AppendAsync(value, author, staleAfter: null, ct);

    /// <summary>Appends a single-value fact with a per-entry staleness period.</summary>
    public Task<EntryId> SetAsync<T>(T value, string author, TimeSpan staleAfter, CancellationToken ct = default)
        where T : class => AppendAsync(value, author, staleAfter, ct);

    /// <summary>Writes a named fact to the current floor and returns its new version's ID.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="author"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The fact handle is default or its name is bound to a different value type.</exception>
    public Task<EntryId> SetAsync<T>(Fact<T> fact, T value, string author, CancellationToken ct = default)
        where T : class
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(author);
        return Task.FromResult(_store.AppendNamed(_leaf, fact.Name, value, author));
    }

    /// <summary>Makes the specified named entry from a direct child active on the current floor.</summary>
    /// <remarks>Older versions can be accepted by ID. Acceptance preserves the original entry and its history.</remarks>
    /// <exception cref="KeyNotFoundException">The ID does not identify an entry in this store.</exception>
    /// <exception cref="InvalidCastException">The ID identifies an entry with a different name or value type.</exception>
    /// <exception cref="InvalidOperationException">The fact handle is default or the entry was created outside a direct child of the current floor.</exception>
    /// <exception cref="OperationCanceledException">The cancellation token is canceled.</exception>
    public Task AcceptAsync<T>(Fact<T> fact, EntryId id, CancellationToken ct = default) where T : class
    {
        ct.ThrowIfCancellationRequested();
        _store.AcceptNamed(_leaf, new FactKey(typeof(T), fact.Name), id);
        return Task.CompletedTask;
    }

    /// <summary>Creates a separate handle that supplies the given author for named writes.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="author"/> is null.</exception>
    public AuthoredScope WithAuthor(string author)
    {
        ArgumentNullException.ThrowIfNull(author);
        return new(this, author);
    }

    /// <summary>Marks the current floor's active entry stale.</summary>
    public Task StaleAsync<T>(string author, CancellationToken ct = default) where T : class =>
        ChangeAsync<T>(EntryChangeKind.Stale, author, null, ct);

    /// <summary>Marks the current floor's active entry stale and records the cause.</summary>
    public Task StaleAsync<T>(string author, EntryId because, CancellationToken ct = default) where T : class =>
        ChangeAsync<T>(EntryChangeKind.Stale, author, because, ct);

    /// <summary>Confirms the current floor's active entry and resets its expiration.</summary>
    public Task ConfirmAsync<T>(string author, CancellationToken ct = default) where T : class =>
        ChangeAsync<T>(EntryChangeKind.Confirm, author, null, ct);

    /// <summary>Withdraws the current floor's active entry.</summary>
    public Task RetractAsync<T>(string author, CancellationToken ct = default) where T : class =>
        ChangeAsync<T>(EntryChangeKind.Retract, author, null, ct);

    /// <summary>Withdraws the current floor's active entry and records the cause.</summary>
    public Task RetractAsync<T>(string author, EntryId because, CancellationToken ct = default) where T : class =>
        ChangeAsync<T>(EntryChangeKind.Retract, author, because, ct);

    /// <summary>Reads a stored single value, including a stale value.</summary>
    public Task<T?> ReadAsync<T>(CancellationToken ct = default) where T : class =>
        _store.ReadAsync(_leaf, facts => facts.ReadAsync<T>(ct), ct);

    /// <summary>Reads the nearest stored value of a named fact, or null if it is absent.</summary>
    /// <exception cref="InvalidOperationException">The fact handle is default or its name is bound to a different value type.</exception>
    public async Task<T?> ReadAsync<T>(Fact<T> fact, CancellationToken ct = default) where T : class =>
        (await ReadEntryAsync(fact, ct))?.Value;

    /// <summary>Reads a stored single entry, including a stale entry.</summary>
    public Task<Entry<T>?> ReadEntryAsync<T>(CancellationToken ct = default) where T : class =>
        _store.ReadAsync(_leaf, facts => facts.ReadEntryAsync<T>(ct), ct);

    /// <summary>Reads the nearest stored entry of a named fact, or null if it is absent.</summary>
    /// <exception cref="InvalidOperationException">The fact handle is default or its name is bound to a different value type.</exception>
    public Task<Entry<T>?> ReadEntryAsync<T>(Fact<T> fact, CancellationToken ct = default) where T : class
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_store.ReadNamedEntry<T>(_leaf, fact.Name));
    }

    /// <summary>Reads stored accumulating entries in floor and append order.</summary>
    public Task<IReadOnlyList<Entry<T>>> ReadAllAsync<T>(CancellationToken ct = default) where T : class =>
        _store.ReadAsync(_leaf, facts => facts.ReadAllAsync<T>(ct), ct);

    /// <summary>Resolves a single value, invoking its provider when needed.</summary>
    public Task<T?> ResolveAsync<T>(CancellationToken ct = default) where T : class =>
        _store.ReadAsync(_leaf, facts => facts.ResolveAsync<T>(ct), ct);

    /// <summary>Resolves a single value, invoking its provider when needed, or throws if it is unavailable.</summary>
    public Task<T> ResolveRequiredAsync<T>(CancellationToken ct = default) where T : class =>
        _store.ReadAsync(_leaf, facts => facts.ResolveRequiredAsync<T>(ct), ct);

    /// <summary>Resolves a single entry, invoking its provider when needed, or throws if it is unavailable.</summary>
    public Task<Entry<T>> ResolveRequiredEntryAsync<T>(CancellationToken ct = default) where T : class =>
        _store.ReadAsync(_leaf, facts => facts.ResolveRequiredEntryAsync<T>(ct), ct);

    /// <summary>Gets stored accumulating entries in floor and append order.</summary>
    public Task<IReadOnlyList<Entry<T>>> GetAllAsync<T>(CancellationToken ct = default) where T : class =>
        _store.ReadAsync(_leaf, facts => facts.GetAllAsync<T>(ct), ct);

    /// <summary>Reads the current chain through the specified view's projections.</summary>
    public IFacts<TView> As<TView>() where TView : IView => new ViewFacts<TView>(_store, _leaf);

    private Task<EntryId> AppendAsync<T>(T value, string author, TimeSpan? staleAfter, CancellationToken ct)
        where T : class
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_store.Append(_leaf, typeof(T), value, author, staleAfter).Id);
    }

    private Task ChangeAsync<T>(EntryChangeKind change, string author, EntryId? because, CancellationToken ct)
        where T : class
    {
        ct.ThrowIfCancellationRequested();
        _store.Change(_leaf, typeof(T), change, author, because);
        return Task.CompletedTask;
    }
}
