namespace FocusBatyr;

public readonly record struct EpisodeId(Guid Value);

public sealed record EpisodeRecord(EpisodeId Id, Projection Projection);
