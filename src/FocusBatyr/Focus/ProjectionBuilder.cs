namespace FocusBatyr;

internal static class ProjectionBuilder
{
    internal static Projection Build(RoleDefinition role, IReadOnlyList<AnswerField> answer,
        Func<Type, EntryRecord?> findVisible, Func<Type, EntryRecord[]> readLines)
    {
        var instruction = new List<Card>();
        var cards = new List<Card>();
        var absentKinds = new List<string>();
        foreach (var lens in role.Lenses)
        {
            var entry = findVisible(lens.Kind);
            if (entry is null)
            {
                absentKinds.Add(lens.Kind.Name);
            }
            else if (lens.Render(entry.Value) is { } text && !string.IsNullOrWhiteSpace(text))
            {
                var destination = lens.InInstruction ? instruction : cards;
                destination.Add(new(lens.Kind.Name, lens.Title, text, entry.Id));
            }
        }

        var streams = new List<ShownStream>();
        var absentStreams = new List<string>();
        foreach (var lens in role.Streams)
        {
            var entries = readLines(lens.Stream);
            if (entries.Length == 0)
            {
                absentStreams.Add(lens.Stream.Name);
                continue;
            }

            var lines = new List<ShownLine>();
            foreach (var entry in entries)
            {
                var position = lens.Position(entry.Speaker!);
                if (position != ActorPosition.Hidden)
                {
                    lines.Add(new(entry.Speaker!, position, entry.Value, entry.Id));
                }
            }

            streams.Add(new(lens.Stream.Name, lines.AsReadOnly()));
        }

        return new(role.Name, role.Source, role.Instruction, instruction.AsReadOnly(), cards.AsReadOnly(),
            streams.AsReadOnly(), answer, absentKinds.AsReadOnly(), absentStreams.AsReadOnly());
    }
}
