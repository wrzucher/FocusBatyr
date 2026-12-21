using System.Collections.Immutable;

namespace FocusBatyr;

internal sealed class MemoryFactStore : IFactStore
{
    private StoreState state = new(
        ImmutableDictionary<(ScopeAddress Floor, string Name), ImmutableList<StoredFact>>.Empty,
        ImmutableDictionary<Guid, StoredFact>.Empty);

    public Task SaveAsync(ScopeAddress floor, StoredFact fact, CancellationToken ct)
    {
        var slot = (floor, fact.Name);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var current = Volatile.Read(ref state);
            var versions = current.Slots.GetValueOrDefault(slot) ?? [];
            var updated = new StoreState(
                current.Slots.SetItem(slot, versions.Add(fact)),
                current.Facts.Add(fact.Id, fact));
            if (ReferenceEquals(Interlocked.CompareExchange(ref state, updated, current), current))
            {
                return Task.CompletedTask;
            }
        }
    }

    public Task<StoredFact?> LatestAsync(ScopeAddress floor, string name, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var versions = Volatile.Read(ref state).Slots.GetValueOrDefault((floor, name));
        return Task.FromResult<StoredFact?>(versions is null ? null : versions[^1]);
    }

    public Task<IReadOnlyList<StoredFact>> AllAsync(ScopeAddress floor, string name, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<StoredFact> versions = Volatile.Read(ref state).Slots.GetValueOrDefault((floor, name)) ?? [];
        return Task.FromResult(versions);
    }

    public Task<StoredFact?> FindAsync(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(Volatile.Read(ref state).Facts.GetValueOrDefault(id));
    }

    private sealed record StoreState(
        ImmutableDictionary<(ScopeAddress Floor, string Name), ImmutableList<StoredFact>> Slots,
        ImmutableDictionary<Guid, StoredFact> Facts);
}
