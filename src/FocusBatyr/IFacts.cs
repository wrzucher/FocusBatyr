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

    /// <summary>Resolves a single value, invoking its provider when needed.</summary>
    Task<T?> ResolveAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Resolves a single value, invoking its provider when needed, or throws if it is unavailable.</summary>
    Task<T> ResolveRequiredAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Resolves a single entry, invoking its provider when needed, or throws if it is unavailable.</summary>
    Task<Entry<T>> ResolveRequiredEntryAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Gets stored accumulating entries in floor and append order.</summary>
    Task<IReadOnlyList<Entry<T>>> GetAllAsync<T>(CancellationToken ct = default) where T : class;
}
