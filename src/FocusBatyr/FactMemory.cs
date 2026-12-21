namespace FocusBatyr;

internal sealed class FactMemory
{
    private readonly Dictionary<Scope, Dictionary<string, List<Fact>>> floors = [];
    private readonly Dictionary<Guid, Fact> history = [];

    internal void Open(Scope scope, Fact floor)
    {
        Publish(scope, floor, accumulates: false);
    }

    internal Task<IReadOnlyList<Fact>> LoadAsync(Scope scope, string name)
    {
        IReadOnlyList<Fact> facts = floors.GetValueOrDefault(scope)?.GetValueOrDefault(name) ?? [];
        return Task.FromResult(facts);
    }

    internal Task SaveAsync(Scope scope, Fact fact, bool accumulates)
    {
        Publish(scope, fact, accumulates);
        return Task.CompletedTask;
    }

    internal Task<Fact?> FindAsync(Guid id) => Task.FromResult(history.GetValueOrDefault(id));

    private void Publish(Scope scope, Fact fact, bool accumulates)
    {
        if (!floors.TryGetValue(scope, out var floor))
        {
            floor = new Dictionary<string, List<Fact>>(StringComparer.Ordinal);
            floors.Add(scope, floor);
        }

        if (!floor.TryGetValue(fact.Name, out var facts) || !accumulates)
        {
            facts = [];
            floor[fact.Name] = facts;
        }

        facts.Add(fact);
        history.Add(fact.Id, fact);
    }
}
