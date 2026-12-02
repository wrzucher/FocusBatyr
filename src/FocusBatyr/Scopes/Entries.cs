namespace FocusBatyr;

/// <summary>Marks a type as a floor of a scope chain.</summary>
public interface IFloor;

/// <summary>Marks a stream whose lines are written to the nearest floor of the specified type in the chain.</summary>
/// <typeparam name="TFloor">The type of floor on which the stream lives.</typeparam>
public interface IStream<TFloor> where TFloor : IFloor;

/// <summary>Identifies a store entry, including a fact version that has since been replaced.</summary>
/// <param name="Value">The unique value assigned to the entry by the store.</param>
public readonly record struct EntryId(Guid Value);

/// <summary>Distinguishes fact versions, stream lines and confirmations in the store's entry history.</summary>
public enum EntryRole
{
    /// <summary>A given or computed version of a fact.</summary>
    Fact,
    /// <summary>A line said into a stream.</summary>
    Said,
    /// <summary>A check that kept an existing fact version fresh.</summary>
    Confirmation,
}

/// <summary>Records a fact version, stream line or confirmation together with its provenance.</summary>
/// <param name="Id">The ID used to look up this entry in the store.</param>
/// <param name="Sequence">The entry's position in the store's append order, starting at one.</param>
/// <param name="Floor">The floor type on which the entry was written.</param>
/// <param name="Kind">The fact kind or stream type recorded by the entry.</param>
/// <param name="Value">The fact value, line payload or value kept by a confirmation.</param>
/// <param name="Author">The staff member's type name, the speaker of a line or the source of a given fact.</param>
/// <param name="Source">The recorded origin, when supplied.</param>
/// <param name="InputIds">The distinct entries used by the duty or confirmation check.</param>
/// <param name="CreatedAt">The time the store appended the entry, measured by its time provider.</param>
/// <param name="Role">Whether this entry is a fact, line or confirmation.</param>
/// <param name="Speaker">The speaker of a stream line, or <see langword="null"/> for other entries.</param>
/// <param name="Confirms">The fact version kept by a confirmation, or <see langword="null"/> for other entries.</param>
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
    /// <summary>Identifies the episode shown to the duty that computed this entry, when it received a projection.</summary>
    public EpisodeId? EpisodeId { get; init; }
}

/// <summary>Reports a duty, confirmation or projection failure with its author, kind and underlying exception.</summary>
public sealed class FactException : Exception
{
    internal FactException(Duty duty, Exception inner)
        : base($"Author {duty.Author}, kind {duty.Kind.Name}, floor {duty.Floor.Name}: {inner.Message}", inner)
    {
        Author = duty.Author;
        Kind = duty.Kind;
    }

    /// <summary>Gets the type name of the staff member that declared the duty.</summary>
    public string Author { get; }
    /// <summary>Gets the kind of fact the duty computes.</summary>
    public Type Kind { get; }
}
