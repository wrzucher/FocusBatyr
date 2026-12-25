namespace FocusBatyr;

/// <summary>A display produced for one desk, with its original evidence.</summary>
public abstract class Card
{
    private protected Card(Desk owner, string name, Fact? projection, IReadOnlyList<Fact> sources, IReadOnlyList<FactRef> inputs)
    {
        Owner = owner.Id;
        Name = name;
        Projection = projection;
        Sources = sources;
        Inputs = inputs;
    }

    /// <summary>Gets the display name.</summary>
    public string Name { get; }

    /// <summary>Gets the rule version used to produce this card, or null for a direct display.</summary>
    public Fact? Projection { get; }

    /// <summary>Gets the actual source versions, including withdrawals.</summary>
    public IReadOnlyList<Fact> Sources { get; }

    internal Guid Owner { get; }
    internal IReadOnlyList<FactRef> Inputs { get; }
}

/// <summary>A card with a typed display value.</summary>
public sealed class Card<T> : Card
{
    internal Card(Desk owner, string name, T value, Fact? projection, IReadOnlyList<Fact> sources, IReadOnlyList<FactRef> inputs)
        : base(owner, name, projection, sources, inputs) => Value = value;

    /// <summary>Gets the value shown to this specialist.</summary>
    public T Value { get; }
}
