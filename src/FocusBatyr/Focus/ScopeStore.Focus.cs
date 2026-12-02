using System.Globalization;
using System.Text;

namespace FocusBatyr;

public sealed partial class ScopeStore
{
    private readonly Dictionary<EpisodeId, EpisodeRecord> _episodes = [];

    public EpisodeRecord Episode(EpisodeId id) => _episodes[id];

    internal EpisodeId RecordEpisode(Projection projection)
    {
        var id = new EpisodeId(Guid.NewGuid());
        _episodes.Add(id, new(id, projection));
        return id;
    }

    public string FormatDecisionTree(EntryId entry)
    {
        var text = new StringBuilder();
        var expanded = new HashSet<EntryId>();
        AppendEntry(entry, "");
        return text.ToString();

        void AppendEntry(EntryId id, string indent)
        {
            var node = GetEntry(id);
            var time = node.CreatedAt.ToString("O", CultureInfo.InvariantCulture);
            var source = node.Source is null ? "" : $" from {node.Source}";
            var description = node.Role == EntryRole.Confirmation ? $"Confirmed {node.Kind.Name}" : node.Kind.Name;
            text.AppendLine($"{indent}{description} [{id.Value}] by {node.Author}{source} on {node.Floor.Name} at {time}");
            if (!expanded.Add(id))
            {
                return;
            }

            text.AppendLine($"{indent}  Value: {node.Value}");
            if (node.Confirms is { } factId)
            {
                text.AppendLine($"{indent}  Confirms [{factId.Value}]");
            }

            if (node.EpisodeId is { } episodeId)
            {
                WriteProjection(text, indent + "  ", Episode(episodeId).Projection);
            }

            foreach (var input in node.InputIds)
            {
                AppendEntry(input, indent + "  ");
            }

            if (_confirmations.TryGetValue(id, out var confirmations))
            {
                foreach (var confirmation in confirmations)
                {
                    AppendEntry(confirmation.Id, indent + "  ");
                }
            }
        }
    }

    private static void WriteProjection(StringBuilder text, string indent, Projection projection)
    {
        text.AppendLine($"{indent}Role {projection.Role} from {projection.Source}");
        text.AppendLine($"{indent}Instruction: {projection.Instruction}");
        foreach (var card in projection.InstructionCards)
        {
            text.AppendLine($"{indent}Instruction card {card.Title} [{card.Entry.Value}]: {card.Text}");
        }

        foreach (var card in projection.Cards)
        {
            text.AppendLine($"{indent}Context card {card.Title} [{card.Entry.Value}]: {card.Text}");
        }

        foreach (var stream in projection.Streams)
        {
            foreach (var line in stream.Lines)
            {
                text.AppendLine($"{indent}{stream.Name} ({line.Position}, {line.Speaker}) [{line.Entry.Value}]: {line.Payload}");
            }
        }
    }
}
