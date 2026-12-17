namespace FocusBatyr;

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
