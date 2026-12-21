using System.Collections.Immutable;

namespace FocusBatyr;

internal sealed record FloorState(
    ImmutableDictionary<string, ImmutableList<Fact>> Current,
    ImmutableDictionary<Guid, Fact> FactsById)
{
    internal static FloorState Empty { get; } = new(
        ImmutableDictionary.Create<string, ImmutableList<Fact>>(StringComparer.Ordinal),
        ImmutableDictionary<Guid, Fact>.Empty);

    internal ImmutableList<Fact> OnFloor(string name) => Current.GetValueOrDefault(name) ?? [];

    internal FloorState Publish(Fact fact, bool accumulates)
    {
        var versions = accumulates ? OnFloor(fact.Name).Add(fact) : ImmutableList.Create(fact);
        return new FloorState(Current.SetItem(fact.Name, versions), FactsById.SetItem(fact.Id, fact));
    }
}
