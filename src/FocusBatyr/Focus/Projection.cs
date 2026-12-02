namespace FocusBatyr;

/// <summary>Captures what a duty's role sees on the current chain after the duty's fact inputs have been resolved.</summary>
/// <param name="Role">The role name, taken from the staff member's type name.</param>
/// <param name="Source">The role's source URI.</param>
/// <param name="Instruction">The role's instruction text.</param>
/// <param name="InstructionCards">The fact cards shown alongside the instruction.</param>
/// <param name="Cards">The fact cards shown in the context.</param>
/// <param name="Streams">The streams with recorded lines, after each lens filters and positions the lines.</param>
/// <param name="Answer">The described public readable instance properties of the result kind, excluding indexers.</param>
/// <param name="AbsentKinds">The names of kinds with a lens and no visible fact.</param>
/// <param name="AbsentStreams">The names of streams with a lens and no recorded lines on the chain.</param>
public sealed record Projection(
    string Role,
    string Source,
    string Instruction,
    IReadOnlyList<Card> InstructionCards,
    IReadOnlyList<Card> Cards,
    IReadOnlyList<ShownStream> Streams,
    IReadOnlyList<AnswerField> Answer,
    IReadOnlyList<string> AbsentKinds,
    IReadOnlyList<string> AbsentStreams);

/// <summary>Shows a visible fact in the words of the role's lens and identifies the exact version shown.</summary>
/// <param name="Kind">The simple type name of the fact kind.</param>
/// <param name="Title">The title supplied by the lens.</param>
/// <param name="Text">The text rendered by the lens for the visible fact.</param>
/// <param name="Entry">The ID of the fact entry shown.</param>
public sealed record Card(string Kind, string Title, string Text, EntryId Entry);

/// <summary>Groups the lines of a stream shown by one lens in the order they were said.</summary>
/// <param name="Name">The simple type name of the stream.</param>
/// <param name="Lines">The visible lines, which may be empty when the lens hides every speaker.</param>
public sealed record ShownStream(string Name, IReadOnlyList<ShownLine> Lines);

/// <summary>Shows a recorded stream line from the role's point of view.</summary>
/// <param name="Speaker">The original speaker of the line.</param>
/// <param name="Position">How the lens positions the speaker relative to the role.</param>
/// <param name="Payload">The original content of the line.</param>
/// <param name="Entry">The ID of the recorded line.</param>
public sealed record ShownLine(string Speaker, ActorPosition Position, object Payload, EntryId Entry);

/// <summary>Describes one property the role can fill in the kind its duty computes.</summary>
/// <param name="Name">The exact property name on the kind.</param>
/// <param name="Description">The description supplied by the role's field declaration.</param>
public sealed record AnswerField(string Name, string Description);

/// <summary>Determines whether a speaker is shown and how the role sees that speaker in a stream.</summary>
public enum ActorPosition
{
    /// <summary>Leaves the speaker's lines out of the projection.</summary>
    Hidden,
    /// <summary>Shows the speaker as the role itself.</summary>
    Self,
    /// <summary>Shows the speaker as the role's counterpart.</summary>
    Counterpart,
    /// <summary>Shows the speaker as a nearby participant.</summary>
    Nearby,
}
