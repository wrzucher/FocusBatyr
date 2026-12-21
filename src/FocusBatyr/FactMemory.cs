namespace FocusBatyr;

internal sealed class FactMemory(IFactStore store)
{
    private readonly Dictionary<Scope, Floor> floors = [];
    private readonly Dictionary<Guid, Scope> openedFloors = [];
    private readonly Dictionary<Guid, Fact> history = [];

    internal void Open(Scope scope, Fact ownFact)
    {
        floors.Add(scope, new Floor(ownFact));
        openedFloors.Add(ownFact.Id, scope);
    }

    internal async Task LoadAsync(Scope scope, CancellationToken ct)
    {
        if (!floors.TryGetValue(scope, out var floor))
        {
            floor = new Floor(null);
            floors.Add(scope, floor);
        }

        if (floor.Loaded)
        {
            return;
        }

        var records = await store.LoadAsync(scope.Path, ct).ConfigureAwait(false);
        var restored = new List<Fact>(records.Count);
        foreach (var record in records)
        {
            restored.Add(await RestoreAsync(record, ct).ConfigureAwait(false));
        }

        if (floor.OwnFact is { } ownFact)
        {
            var savedOwnFact = restored.Find(fact => fact.Id == ownFact.Id);
            floor.OwnFactSaved = savedOwnFact is not null;
            var currentOwnFact = savedOwnFact ?? ownFact;
            history.TryAdd(ownFact.Id, currentOwnFact);
            floor.Publish(currentOwnFact, accumulates: false);
        }

        foreach (var fact in restored)
        {
            if (fact.Id != floor.OwnFact?.Id)
            {
                floor.Publish(fact, scope.Accumulates(fact.Name));
            }
        }

        floor.Loaded = true;
    }

    internal IReadOnlyList<Fact> OnFloor(Scope scope, string name) => floors[scope].Current.GetValueOrDefault(name) ?? [];

    internal async Task SaveAsync(Scope scope, Fact fact, bool accumulates, CancellationToken ct)
    {
        // Historical inputs must be retrievable even when their original floors are not open.
        foreach (var input in fact.BasedOn)
        {
            if (openedFloors.TryGetValue(input.Id, out var inputScope) && !floors[inputScope].OwnFactSaved)
            {
                await store.SaveAsync(inputScope.Path, Snapshot(input), ct).ConfigureAwait(false);
                floors[inputScope].OwnFactSaved = true;
            }
        }

        await store.SaveAsync(scope.Path, Snapshot(fact), ct).ConfigureAwait(false);
        history.Add(fact.Id, fact);
        floors[scope].Publish(fact, accumulates);
    }

    internal async Task<Fact?> FindAsync(Guid id, CancellationToken ct)
    {
        if (history.TryGetValue(id, out var fact))
        {
            return fact;
        }

        var record = await store.FindAsync(id, ct).ConfigureAwait(false);
        if (record is not null)
        {
            return await RestoreAsync(record, ct).ConfigureAwait(false);
        }

        return openedFloors.TryGetValue(id, out var scope) ? floors[scope].OwnFact : null;
    }

    private async Task<Fact> RestoreAsync(StoredFact record, CancellationToken ct)
    {
        if (history.TryGetValue(record.Id, out var fact))
        {
            return fact;
        }

        var inputs = new List<Fact>(record.BasedOn.Count);
        foreach (var (id, name) in record.BasedOn)
        {
            var input = id == Guid.Empty
                ? Fact.EmptySlot(name)
                : await FindAsync(id, ct).ConfigureAwait(false)
                    ?? throw new FocusException($"Input '{name}' ({id}) for fact '{record.Name}' is missing from the store.");
            inputs.Add(input);
        }

        fact = new Fact(record.Id, record.Name, record.Value, record.Author, record.CreatedAt, inputs.AsReadOnly());
        history.Add(fact.Id, fact);
        return fact;
    }

    private static StoredFact Snapshot(Fact fact)
    {
        var inputs = fact.BasedOn.Select(input => (input.Id, input.Name)).ToArray();
        return new StoredFact(fact.Id, fact.Name, fact.Value, fact.Author, fact.CreatedAt, Array.AsReadOnly(inputs));
    }

    private sealed class Floor(Fact? ownFact)
    {
        internal Fact? OwnFact { get; } = ownFact;

        internal bool OwnFactSaved { get; set; }

        internal bool Loaded { get; set; }

        internal Dictionary<string, List<Fact>> Current { get; } = new(StringComparer.Ordinal);

        internal void Publish(Fact fact, bool accumulates)
        {
            if (!Current.TryGetValue(fact.Name, out var versions) || !accumulates)
            {
                versions = [];
                Current[fact.Name] = versions;
            }

            versions.Add(fact);
        }
    }
}
