namespace FocusBatyr;

/// <summary>Appends and reads fact versions for an application.</summary>
public interface IFactStore
{
    /// <summary>Appends a fact version on its home floor.</summary>
    /// <param name="floor">The address of the home floor.</param>
    /// <param name="fact">The version to save.</param>
    /// <param name="ct">The cancellation token for the save.</param>
    /// <returns>A task that completes when the version is saved.</returns>
    Task SaveAsync(ScopeAddress floor, StoredFact fact, CancellationToken ct);

    /// <summary>Reads the latest saved version of a named fact on a floor.</summary>
    /// <param name="floor">The floor address.</param>
    /// <param name="name">The fact name.</param>
    /// <param name="ct">The cancellation token for the read.</param>
    /// <returns>The latest version or null if it is absent.</returns>
    Task<StoredFact?> LatestAsync(ScopeAddress floor, string name, CancellationToken ct);

    /// <summary>Reads all saved versions of a named fact on a floor in write order.</summary>
    /// <param name="floor">The floor address.</param>
    /// <param name="name">The fact name.</param>
    /// <param name="ct">The cancellation token for the read.</param>
    /// <returns>The saved versions for that name and address.</returns>
    Task<IReadOnlyList<StoredFact>> AllAsync(ScopeAddress floor, string name, CancellationToken ct);

    /// <summary>Finds a saved fact version independently of its floor.</summary>
    /// <param name="id">The version ID.</param>
    /// <param name="ct">The cancellation token for the lookup.</param>
    /// <returns>The saved version or null if it is absent.</returns>
    Task<StoredFact?> FindAsync(Guid id, CancellationToken ct);
}
