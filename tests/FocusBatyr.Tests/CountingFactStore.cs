using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace FocusBatyr.Tests;

internal sealed class CountingFactStore : IFactStore
{
    internal sealed record Save(ScopeAddress Floor, Fact Fact);

    private readonly ConcurrentDictionary<Guid, Fact> facts = new();

    internal ConcurrentQueue<Save> Saves { get; } = new();

    internal ConcurrentQueue<IReadOnlyList<FactRef>> Reads { get; } = new();

    internal Func<Fact, CancellationToken, Task>? BeforeSave { get; set; }

    internal ServiceProvider BuildServices() => new ServiceCollection()
        .AddSingleton<IFactStore>(this)
        .AddFocusBatyr(typeof(Dealership).Assembly)
        .BuildServiceProvider();

    public async Task SaveAsync<T>(ScopeAddress floor, Fact<T> fact, CancellationToken ct)
    {
        Saves.Enqueue(new Save(floor, fact));
        if (BeforeSave is { } beforeSave)
        {
            await beforeSave(fact, ct);
        }

        ct.ThrowIfCancellationRequested();
        if (!facts.TryAdd(fact.Id, fact))
        {
            throw new InvalidOperationException($"A saved fact already has ID {fact.Id}.");
        }
    }

    public Task<IReadOnlyList<FactLookup>> FindManyAsync(IReadOnlyList<FactRef> requested, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Reads.Enqueue(requested.ToArray());
        return Task.FromResult<IReadOnlyList<FactLookup>>(requested.Select(reference =>
            new FactLookup(reference, facts.TryGetValue(reference.Id, out var fact) && fact.Name == reference.Name
                ? fact : null)).ToArray());
    }
}
