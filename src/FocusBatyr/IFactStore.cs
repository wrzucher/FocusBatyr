namespace FocusBatyr;

/// <summary>Pairs a requested version with its archived fact, or null for an unavailable version.</summary>
public sealed record FactLookup(FactRef Requested, Fact? Found);

/// <summary>An optional diagnostic archive. Working reads use the current turn's memory.</summary>
public interface IFactStore
{
    /// <summary>Persists a new version and its direct references before publishing it in the turn.</summary>
    Task SaveAsync<T>(ScopeAddress floor, Fact<T> fact, CancellationToken ct);

    /// <summary>
    /// Looks up exact versions in request order, retaining duplicates and reporting empty or missing slots as null.
    /// A recorded null value still has a fact. Incompatible schemas and storage failures must surface as errors.
    /// </summary>
    Task<IReadOnlyList<FactLookup>> FindManyAsync(IReadOnlyList<FactRef> requested, CancellationToken ct);
}
