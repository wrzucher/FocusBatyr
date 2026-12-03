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
        for (var node = _leaf; node is not null; node = node.Parent)
        {
            if (node.Floor == typeof(TFloor))
            {
                return new Scope(_store, node);
            }
        }

        throw new InvalidOperationException($"Floor {typeof(TFloor)} is missing from the chain.");
    }

    /// <summary>Appends a fact to the current floor and returns the new version's ID.</summary>
    public Task<EntryId> SetAsync<T>(T value, string author, CancellationToken ct = default) where T : class
    {
        ct.ThrowIfCancellationRequested();
        _store.Kind(typeof(T));
        return Task.FromResult(_store.Append(_leaf, value, author));
    }

    /// <summary>Reads the newest visible value of a single-value kind, or null when it is absent.</summary>
    /// <exception cref="InvalidOperationException">The kind accumulates.</exception>
    public async Task<T?> ReadAsync<T>(CancellationToken ct = default) where T : class =>
        (await ReadEntryAsync<T>(ct))?.Value;

    /// <summary>Reads the newest visible entry of a single-value kind, or null when it is absent.</summary>
    /// <exception cref="InvalidOperationException">The kind accumulates.</exception>
    public Task<Entry<T>?> ReadEntryAsync<T>(CancellationToken ct = default) where T : class
    {
        ct.ThrowIfCancellationRequested();
        var type = typeof(T);
        if (_store.Kind(type).Accumulates)
        {
            throw new InvalidOperationException($"Fact kind {type} accumulates. Read it with {nameof(ReadAllAsync)}.");
        }

        return Task.FromResult(FindEntry<T>());
    }

    /// <summary>Reads accumulating entries in root-to-leaf order and in append order per floor.</summary>
    /// <exception cref="InvalidOperationException">The kind is single-value.</exception>
    public Task<IReadOnlyList<Entry<T>>> ReadAllAsync<T>(CancellationToken ct = default) where T : class
    {
        ct.ThrowIfCancellationRequested();
        var type = typeof(T);
        if (!_store.Kind(type).Accumulates)
        {
            throw new InvalidOperationException($"Fact kind {type} is single-value. Read it with {nameof(ReadAsync)}.");
        }

        var floors = new Stack<FloorNode>();
        for (var node = _leaf; node is not null; node = node.Parent)
        {
            floors.Push(node);
        }

        var visible = new List<Entry<T>>();
        foreach (var floor in floors)
        {
            if (floor.Entries.TryGetValue(type, out var entries))
            {
                visible.AddRange(entries.Cast<Entry<T>>());
            }
        }

        return Task.FromResult<IReadOnlyList<Entry<T>>>(visible.AsReadOnly());
    }

    /// <summary>Gets the visible single value. This version reads only stored facts.</summary>
    /// <exception cref="InvalidOperationException">The kind accumulates.</exception>
    public Task<T?> GetAsync<T>(CancellationToken ct = default) where T : class => ReadAsync<T>(ct);

    /// <summary>Gets the visible entries of an accumulating kind. This version reads only stored facts.</summary>
    /// <exception cref="InvalidOperationException">The kind is single-value.</exception>
    public Task<IReadOnlyList<Entry<T>>> GetAllAsync<T>(CancellationToken ct = default) where T : class => ReadAllAsync<T>(ct);

    private Entry<T>? FindEntry<T>() where T : class
    {
        for (var node = _leaf; node is not null; node = node.Parent)
        {
            if (node.Entries.TryGetValue(typeof(T), out var entries))
            {
                return (Entry<T>)entries[^1];
            }
        }

        return null;
    }
}
