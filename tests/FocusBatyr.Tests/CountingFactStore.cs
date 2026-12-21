using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace FocusBatyr.Tests;

internal sealed class CountingFactStore : IFactStore
{
    private readonly ConcurrentDictionary<(ScopeAddress Floor, string Name), ConcurrentQueue<StoredFact>> slots = new();
    private readonly ConcurrentDictionary<Guid, StoredFact> facts = new();

    internal ConcurrentQueue<(ScopeAddress Floor, StoredFact Fact)> Saves { get; } = new();

    internal ConcurrentQueue<(ScopeAddress Floor, string Name, bool All)> Reads { get; } = new();

    internal ConcurrentQueue<Guid> Finds { get; } = new();

    internal Func<StoredFact, CancellationToken, Task>? BeforeSave { get; set; }

    internal Func<ScopeAddress, string, CancellationToken, Task>? BeforeRead { get; set; }

    internal ServiceProvider BuildServices() => new ServiceCollection()
        .AddSingleton<IFactStore>(this)
        .AddFocusBatyr(typeof(Dealership).Assembly)
        .BuildServiceProvider();

    public async Task SaveAsync(ScopeAddress floor, StoredFact fact, CancellationToken ct)
    {
        Saves.Enqueue((floor, fact));
        if (BeforeSave is { } beforeSave)
        {
            await beforeSave(fact, ct);
        }

        ct.ThrowIfCancellationRequested();
        if (!facts.TryAdd(fact.Id, fact))
        {
            throw new InvalidOperationException($"A saved fact already has ID {fact.Id}.");
        }

        slots.GetOrAdd((floor, fact.Name), _ => new ConcurrentQueue<StoredFact>()).Enqueue(fact);
    }

    public async Task<StoredFact?> LatestAsync(ScopeAddress floor, string name, CancellationToken ct)
    {
        Reads.Enqueue((floor, name, false));
        if (BeforeRead is { } beforeRead)
        {
            await beforeRead(floor, name, ct);
        }

        ct.ThrowIfCancellationRequested();
        return slots.TryGetValue((floor, name), out var versions) ? versions.LastOrDefault() : null;
    }

    public Task<IReadOnlyList<StoredFact>> AllAsync(ScopeAddress floor, string name, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Reads.Enqueue((floor, name, true));
        return Task.FromResult<IReadOnlyList<StoredFact>>(
            slots.TryGetValue((floor, name), out var versions) ? versions.ToArray() : []);
    }

    public Task<StoredFact?> FindAsync(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Finds.Enqueue(id);
        return Task.FromResult(facts.GetValueOrDefault(id));
    }
}
