namespace FocusBatyr;

/// <summary>Reads facts within the current chain and operation.</summary>
public interface IFacts
{
    /// <summary>Reads a stored single value, including a stale value.</summary>
    Task<T?> ReadAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Reads a stored single entry, including a stale entry.</summary>
    Task<Entry<T>?> ReadEntryAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Reads stored accumulating entries in floor and append order.</summary>
    Task<IReadOnlyList<Entry<T>>> ReadAllAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Gets a single value, computing it when needed.</summary>
    Task<T?> GetAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Gets a single value, computing it when needed, or throws if it is unavailable.</summary>
    Task<T> GetRequiredAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Gets a single entry, computing it when needed, or throws if it is unavailable.</summary>
    Task<Entry<T>> GetRequiredEntryAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Gets stored accumulating entries in floor and append order.</summary>
    Task<IReadOnlyList<Entry<T>>> GetAllAsync<T>(CancellationToken ct = default) where T : class;
}
