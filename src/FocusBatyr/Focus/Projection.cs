namespace FocusBatyr;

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

public sealed record Card(string Kind, string Title, string Text, EntryId Entry);

public sealed record ShownStream(string Name, IReadOnlyList<ShownLine> Lines);

public sealed record ShownLine(string Speaker, ActorPosition Position, object Payload, EntryId Entry);

public sealed record AnswerField(string Name, string Description);

public enum ActorPosition
{
    Hidden,
    Self,
    Counterpart,
    Nearby,
}
