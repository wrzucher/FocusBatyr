namespace FocusBatyr;

/// <summary>Identifies the projection recorded for a duty invocation.</summary>
/// <param name="Value">The unique value assigned to the episode by the store.</param>
public readonly record struct EpisodeId(Guid Value);

/// <summary>Records what a role saw when its duty received a projection.</summary>
/// <param name="Id">The ID used to look up this episode in the store.</param>
/// <param name="Projection">The instruction, cards, streams and answer fields supplied to the duty.</param>
public sealed record EpisodeRecord(EpisodeId Id, Projection Projection);
