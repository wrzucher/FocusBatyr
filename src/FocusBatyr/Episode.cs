namespace FocusBatyr;

internal readonly record struct EpisodeId(Guid Value);

internal sealed class Episode(Type view)
{
    internal EpisodeId Id { get; } = new(Guid.NewGuid());
    internal Type View { get; } = view;
    internal List<EpisodeInput> Inputs { get; } = [];

    internal IReadOnlyList<ShownCard> CaptureShownCards() =>
        Array.AsReadOnly(Inputs
            .Where(input => input.Text is not null)
            .Select(input => new ShownCard(input.Source, input.Projection.Fact, input.Text!))
            .ToArray());
}

internal sealed record EpisodeInput(EntryId Source, Projection Projection, string? Text);

internal sealed record ProjectedEntry(StoredEntry Source, object Value);

internal sealed record ProjectedResolution(IReadOnlyList<ProjectedEntry> Entries, MissingFact? Missing);

internal sealed record Explanation(string Detail, IEnumerable<Explanation> Causes)
{
    internal string Format()
    {
        var lines = new List<string>();
        AddLines(this, 0);
        return string.Join(Environment.NewLine, lines);

        void AddLines(Explanation explanation, int depth)
        {
            lines.Add(new string(' ', depth * 2) + explanation.Detail);
            foreach (var cause in explanation.Causes)
            {
                AddLines(cause, depth + 1);
            }
        }
    }

    internal static Explanation For(Episode episode) => new(
        $"Episode {episode.Id.Value} for view {episode.View.Name}",
        episode.Inputs.Select(input => new Explanation(
            $"{input.Projection.Fact.Name} [{input.Source.Value}] via {input.Projection.Name}" +
            (input.Text is { } text ? $" shown as {text}" : ""), [])));
}
