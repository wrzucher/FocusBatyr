namespace FocusBatyr;

/// <summary>A saved fact version and the IDs and names of the inputs it took.</summary>
/// <param name="Id">The version ID.</param>
/// <param name="Name">The fact's name.</param>
/// <param name="Value">The fact's value in the form supplied by the store.</param>
/// <param name="Author">The specialist who wrote the fact, if it was written at a desk.</param>
/// <param name="CreatedAt">The time the version was created.</param>
/// <param name="BasedOn">The inputs, with <see cref="Guid.Empty"/> identifying a named empty slot.</param>
public sealed record StoredFact(
    Guid Id,
    string Name,
    object? Value,
    string? Author,
    DateTimeOffset CreatedAt,
    IReadOnlyList<(Guid Id, string Name)> BasedOn);
