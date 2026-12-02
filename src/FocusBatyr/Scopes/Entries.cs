namespace FocusBatyr;

public interface IFloor;

public interface IStream<TFloor> where TFloor : IFloor;

public readonly record struct EntryId(Guid Value);

public enum EntryRole
{
    Fact,
    Said,
    Confirmation,
}

public sealed record EntryRecord(
    EntryId Id,
    long Sequence,
    Type Floor,
    Type Kind,
    object Value,
    string Author,
    string? Source,
    IReadOnlyList<EntryId> InputIds,
    DateTimeOffset CreatedAt,
    EntryRole Role,
    string? Speaker,
    EntryId? Confirms)
{
    public EpisodeId? EpisodeId { get; init; }
}

public sealed class FactException : Exception
{
    internal FactException(Duty duty, Exception inner)
        : base($"Author {duty.Author}, kind {duty.Kind.Name}, floor {duty.Floor.Name}: {inner.Message}", inner)
    {
        Author = duty.Author;
        Kind = duty.Kind;
    }

    public string Author { get; }
    public Type Kind { get; }
}
