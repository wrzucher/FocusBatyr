namespace FocusBatyr;

/// <summary>Persists and restores fact versions for an application.</summary>
public interface IFactStore
{
    /// <summary>Saves a fact version on its home floor.</summary>
    /// <param name="floor">The stable path of the home floor.</param>
    /// <param name="fact">The version to save.</param>
    /// <param name="ct">The cancellation token for the save.</param>
    /// <returns>A task that completes when the version is saved.</returns>
    Task SaveAsync(string floor, StoredFact fact, CancellationToken ct);

    /// <summary>Loads a floor's saved versions in write order.</summary>
    /// <param name="floor">The stable path of the floor to load.</param>
    /// <param name="ct">The cancellation token for the load.</param>
    /// <returns>The floor's saved versions.</returns>
    Task<IReadOnlyList<StoredFact>> LoadAsync(string floor, CancellationToken ct);

    /// <summary>Finds a saved fact version independently of its floor.</summary>
    /// <param name="id">The version ID.</param>
    /// <param name="ct">The cancellation token for the lookup.</param>
    /// <returns>The saved version or null if it is absent.</returns>
    Task<StoredFact?> FindAsync(Guid id, CancellationToken ct);
}
