namespace FocusBatyr;

/// <summary>Lets the application supply a fact requested by a desk.</summary>
public interface IFactResolver
{
    /// <summary>Attempts to supply a missing fact by writing through an application desk.</summary>
    /// <param name="scope">The scope of the requesting desk.</param>
    /// <param name="key">The requested fact's name and value type.</param>
    /// <param name="ct">The requesting desk's cancellation token.</param>
    /// <returns>A task that completes when the attempt finishes.</returns>
    Task ResolveAsync(Scope scope, FactKey key, CancellationToken ct);
}
