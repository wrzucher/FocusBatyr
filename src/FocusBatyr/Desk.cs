namespace FocusBatyr;

/// <summary>The text cards supplied to a view provider for one result version.</summary>
public sealed class Desk
{
    internal Desk(Episode episode)
    {
        Cards = Array.AsReadOnly(episode.Inputs
            .Where(input => input.Text is not null)
            .Select(input => new ShownCard(input.Source, input.Projection.Fact, input.Text!))
            .ToArray());
    }

    /// <summary>Gets the cards in projection order, including repeated displays of the same source.</summary>
    public IReadOnlyList<ShownCard> Cards { get; }
}

/// <summary>A rendered text and the exact fact version it came from.</summary>
public readonly struct ShownCard
{
    internal ShownCard(EntryId source, Type factType, string text)
    {
        Source = source;
        FactType = factType;
        Text = text;
    }

    /// <summary>Gets the source version for retrieval by ID.</summary>
    public EntryId Source { get; }

    /// <summary>Gets the kind of the source fact.</summary>
    public Type FactType { get; }

    /// <summary>Gets the original rendered text.</summary>
    public string Text { get; }
}
