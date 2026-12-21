using System.Collections.Immutable;

namespace FocusBatyr;

internal sealed class MemoryFactStore : IFactStore
{
    private StoreState state = new(
        ImmutableDictionary.Create<string, ImmutableList<StoredFact>>(StringComparer.Ordinal),
        ImmutableDictionary<Guid, StoredFact>.Empty);

    public Task SaveAsync(string floor, StoredFact fact, CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var current = Volatile.Read(ref state);
            var versions = current.Floors.GetValueOrDefault(floor) ?? [];
            var updated = new StoreState(
                current.Floors.SetItem(floor, versions.Add(fact)),
                current.Facts.Add(fact.Id, fact));
            if (ReferenceEquals(Interlocked.CompareExchange(ref state, updated, current), current))
            {
                return Task.CompletedTask;
            }
        }
    }

    public Task<IReadOnlyList<StoredFact>> LoadAsync(string floor, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<StoredFact> versions = Volatile.Read(ref state).Floors.GetValueOrDefault(floor) ?? [];
        return Task.FromResult(versions);
    }

    public Task<StoredFact?> FindAsync(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(Volatile.Read(ref state).Facts.GetValueOrDefault(id));
    }

    private sealed record StoreState(
        ImmutableDictionary<string, ImmutableList<StoredFact>> Floors,
        ImmutableDictionary<Guid, StoredFact> Facts);
}
