namespace FocusBatyr;

internal sealed class MemoryFactStore : IFactStore
{
    private readonly Dictionary<string, List<StoredFact>> floors = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, StoredFact> facts = [];

    public Task SaveAsync(string floor, StoredFact fact, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!floors.TryGetValue(floor, out var versions))
        {
            versions = [];
            floors.Add(floor, versions);
        }

        facts.Add(fact.Id, fact);
        versions.Add(fact);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StoredFact>> LoadAsync(string floor, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<StoredFact> versions = floors.GetValueOrDefault(floor) ?? [];
        return Task.FromResult(versions);
    }

    public Task<StoredFact?> FindAsync(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(facts.GetValueOrDefault(id));
    }
}
