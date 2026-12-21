namespace FocusBatyr;

internal sealed class FactRestoration(
    IFactStore store,
    Func<Guid, Fact?> findLoaded,
    IReadOnlyList<StoredFact> floorRecords)
{
    private readonly Dictionary<Guid, StoredFact> recordsById = floorRecords.ToDictionary(record => record.Id);
    private readonly Dictionary<Guid, Fact> restored = [];

    internal async Task<Fact?> FindAsync(Guid id)
    {
        if (restored.TryGetValue(id, out var fact))
        {
            return fact;
        }

        if (recordsById.TryGetValue(id, out var record))
        {
            return await RestoreAsync(record).ConfigureAwait(false);
        }

        if (findLoaded(id) is { } loaded)
        {
            return loaded;
        }

        record = await store.FindAsync(id, CancellationToken.None).ConfigureAwait(false);
        return record is null ? null : await RestoreAsync(record).ConfigureAwait(false);
    }

    internal async Task<Fact> RestoreAsync(StoredFact record)
    {
        if (restored.TryGetValue(record.Id, out var fact))
        {
            return fact;
        }

        var inputs = new List<Fact>(record.BasedOn.Count);
        foreach (var (id, name) in record.BasedOn)
        {
            var input = id == Guid.Empty
                ? Fact.EmptySlot(name)
                : await FindAsync(id).ConfigureAwait(false)
                    ?? throw new FocusException($"Input '{name}' ({id}) for fact '{record.Name}' is missing from the store.");
            inputs.Add(input);
        }

        fact = new Fact(record.Id, record.Name, record.Value, record.Author, record.CreatedAt, inputs.AsReadOnly());
        restored.Add(record.Id, fact);
        return fact;
    }
}
