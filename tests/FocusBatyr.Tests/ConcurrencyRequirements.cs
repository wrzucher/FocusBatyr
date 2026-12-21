using System.Collections.Concurrent;
using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class ConcurrencyRequirements
{
    /// <summary>
    /// P1. When 64 clients under one company each run 30 turns in parallel, every client can read all 30 of its
    /// accumulating messages through `Scope.GetAllAsync` and each turn can read its own answer through
    /// `Scope.GetAsync`.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAllAsync))]
    public async Task Sixty_four_clients_keep_their_own_messages_and_answers()
    {
        // The showroom is about to serve 64 buyers.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Each buyer has 30 turns and its own consultant desk at each turn.
        var buyers = Enumerable.Range(0, 64).Select(buyer => Task.Run(async () =>
        {
            await start.Task;
            var client = company.Open(new Client($"buyer-{buyer}"));
            for (var visit = 0; visit < 30; visit++)
            {
                var turn = client.Open(new Turn($"turn-{visit}"));
                await turn.Desk(Roles.Customer).PutAsync(new Message($"Buyer {buyer}, visit {visit}"));
                var consultant = turn.Desk(Roles.Consultant);
                var message = await consultant.GetAsync<Message>();
                await consultant.PutAsync(new Answer($"Confirmed: {message?.Value?.Text}"));
            }

            // The buyer can revisit every message and its matching answer.
            var messages = await client.GetAllAsync<Message>();
            var expected = Enumerable.Range(0, 30).Select(visit => $"Buyer {buyer}, visit {visit}");
            Assert.Equal(expected, messages.Select(message => message.Value?.Text));
            for (var visit = 0; visit < 30; visit++)
            {
                var turn = client.Open(new Turn($"turn-{visit}"));
                Assert.Equal($"Confirmed: Buyer {buyer}, visit {visit}", (await turn.GetAsync<Answer>())?.Value?.Text);
            }
        })).ToArray();

        start.SetResult();
        await Task.WhenAll(buyers);
    }

    /// <summary>
    /// P2. When two turns of one client call `Desk.PutAsync` concurrently for an accumulating message on the client
    /// floor, both messages are retained.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task Concurrent_turns_keep_both_messages_on_the_client_floor()
    {
        // A buyer is talking to the dealer from two turns.
        var store = new DealershipStore();
        using var services = BuildServices(store);
        var client = Dealership.OpenClient(services);
        var first = client.Open(new Turn("first")).Desk(Roles.Customer);
        var second = client.Open(new Turn("second")).Desk(Roles.Customer);
        var allowSaves = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        store.BeforeSave = _ => allowSaves.Task;

        // The two messages are both ready to save.
        var firstWrite = first.PutAsync(new Message("Can I see the hatchback?"));
        var secondWrite = second.PutAsync(new Message("I also need a delivery quote."));
        var savesInProgress = store.SaveCalls.Count;
        allowSaves.SetResult();
        var written = await Task.WhenAll(firstWrite, secondWrite);

        // Both decisions are current on the shared client floor and present in the store.
        Assert.Equal(2, savesInProgress);
        var messages = await client.GetAllAsync<Message>();
        Assert.Equal(written.Select(fact => fact.Id).Order(), messages.Select(fact => fact.Id).Order());
        using var fresh = BuildServices(store);
        var restored = await Dealership.OpenClient(fresh).GetAllAsync<Message>();
        Assert.Equal(written.Select(fact => fact.Id).Order(), restored.Select(fact => fact.Id).Order());
    }

    /// <summary>
    /// P3. Concurrent calls to `Scope.Open` for the same floor type and key under the same parent return the same
    /// scope instance.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Open))]
    public async Task Concurrent_openers_share_one_scope_for_the_same_buyer()
    {
        // Several showroom desks are opening the same buyer's file.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // All the desks open the file together.
        var openings = Enumerable.Range(0, 64).Select(_ => Task.Run(async () =>
        {
            await start.Task;
            return company.Open(new Client("returning-buyer"));
        })).ToArray();
        start.SetResult();
        var scopes = await Task.WhenAll(openings);

        // Every desk uses the same scope.
        Assert.All(scopes, scope => Assert.Same(scopes[0], scope));
    }

    /// <summary>
    /// P4. Concurrent first reads through `Scope.GetAsync` of the same floor share one call to `IFactStore.LoadAsync`
    /// for that floor.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task Concurrent_first_readers_share_the_turns_store_load()
    {
        // An answer is on file and the reopened turn's load is paused.
        var store = new DealershipStore();
        using var previous = BuildServices(store);
        var saved = await Dealership.OpenTurn(previous).Desk(Roles.Consultant).PutAsync(new Answer("Visit after noon."));
        var floor = Assert.Single(store.SaveCalls).Floor;
        store.LoadCalls.Clear();
        var allowLoad = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        store.BeforeLoad = path => path == floor ? allowLoad.Task : Task.CompletedTask;
        using var fresh = BuildServices(store);
        var turn = Dealership.OpenTurn(fresh);

        // Several desks ask the turn for the answer while the store is still loading it.
        var reads = Enumerable.Range(0, 32).Select(_ => turn.GetAsync<Answer>()).ToArray();
        var callsWhileLoading = store.LoadCalls.Count(path => path == floor);
        allowLoad.SetResult();
        var answers = await Task.WhenAll(reads);

        // All readers receive the one saved answer from the one load.
        Assert.Equal(1, callsWhileLoading);
        Assert.Single(store.LoadCalls, path => path == floor);
        Assert.All(answers, answer => Assert.Equal(saved.Id, answer?.Id));
    }

    /// <summary>
    /// P5. A write through `Desk.PutAsync` on one client leaves `Desk.Token` active on a desk that took an input with
    /// the same name on a sibling client.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.Token))]
    public async Task A_write_cancels_its_own_clients_observer_and_leaves_the_sibling_active()
    {
        // Two consultants have each read their own buyer's message.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var first = company.Open(new Client("first-buyer")).Open(new Turn("first"));
        var second = company.Open(new Client("second-buyer")).Open(new Turn("first"));
        await first.Desk(Roles.Customer).PutAsync(new Message("I want the hatchback."));
        var secondMessage = await second.Desk(Roles.Customer).PutAsync(new Message("I want the wagon."));
        var firstConsultant = first.Desk(Roles.Consultant);
        var secondConsultant = second.Desk(Roles.Consultant);
        await firstConsultant.GetAsync<Message>();
        await secondConsultant.GetAsync<Message>();

        // Only the first buyer changes their message.
        await first.Desk(Roles.Customer).PutAsync(new Message("I want the sedan instead."));

        // The first consultant stops and the second can use the message already taken.
        Assert.True(firstConsultant.Token.IsCancellationRequested);
        Assert.False(secondConsultant.Token.IsCancellationRequested);
        var answer = await secondConsultant.PutAsync(new Answer("The wagon is available."));
        Assert.Equal(secondMessage.Id, Assert.Single(answer.BasedOn).Id);
    }

    /// <summary>
    /// P6. Canceling a desk waiting on the first floor load through `Desk.GetAsync` leaves another reader able to
    /// finish using the same load.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task Canceling_one_reader_leaves_the_other_reader_on_the_same_load()
    {
        // Two specialists need a saved answer and the stockroom load is paused.
        var store = new DealershipStore();
        using var previous = BuildServices(store);
        var saved = await Dealership.OpenTurn(previous).Desk(Roles.Consultant).PutAsync(new Answer("Visit after noon."));
        var floor = Assert.Single(store.SaveCalls).Floor;
        store.LoadCalls.Clear();
        var allowLoad = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        store.BeforeLoad = path => path == floor ? allowLoad.Task : Task.CompletedTask;
        using var fresh = BuildServices(store);
        var turn = Dealership.OpenTurn(fresh);
        var first = turn.Desk(Roles.Supervisor);
        var second = turn.Desk(Roles.Supervisor);

        // The first specialist stops while the other is still waiting for the answer.
        var canceled = first.GetAsync<Answer>();
        var waiting = second.GetAsync<Answer>();
        first.Cancel();
        allowLoad.SetResult();

        // The second specialist finishes the shared load.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceled);
        Assert.Equal(saved.Id, (await waiting)?.Id);
        Assert.Single(store.LoadCalls, path => path == floor);
    }

    /// <summary>
    /// P7. After concurrent writes that reference the same floor fact, `Scope.FindAsync` on a fresh root can restore
    /// each decision and its original floor fact by ID.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.FindAsync))]
    public async Task Concurrent_decisions_can_restore_their_shared_floor_fact()
    {
        // Two turns read the same client identity before either answer is saved.
        var store = new DealershipStore();
        using var services = BuildServices(store);
        var client = Dealership.OpenClient(services);
        var first = client.Open(new Turn("first")).Desk(Roles.Consultant, typeof(Client));
        var second = client.Open(new Turn("second")).Desk(Roles.Consultant, typeof(Client));
        var identity = await first.GetAsync<Client>();
        Assert.NotNull(identity);
        Assert.Equal(identity.Id, (await second.GetAsync<Client>())?.Id);
        var allowIdentitySave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        store.BeforeSave = fact => fact.Id == identity.Id ? allowIdentitySave.Task : Task.CompletedTask;

        // Both consultants answer while the store holds the shared identity save.
        var firstWrite = first.PutAsync(new Answer("Visit after noon."));
        var secondWrite = second.PutAsync(new Answer("Bring your trade-in."));
        allowIdentitySave.SetResult();
        var answers = await Task.WhenAll(firstWrite, secondWrite);

        // A fresh showroom can find each answer and its shared client identity.
        Assert.Single(store.SaveCalls, call => call.Id == identity.Id);
        using var fresh = BuildServices(store);
        var root = fresh.GetRequiredService<Scope>();
        foreach (var answer in answers)
        {
            var restored = await root.FindAsync(answer.Id);
            Assert.NotNull(restored);
            Assert.Equal(identity.Id, Assert.Single(restored.BasedOn).Id);
        }
    }

    private static ServiceProvider BuildServices(IFactStore store)
    {
        return new ServiceCollection()
            .AddSingleton<IFactStore>(store)
            .AddFocusBatyr(typeof(Dealership).Assembly)
            .BuildServiceProvider();
    }

    private sealed class DealershipStore : IFactStore
    {
        private readonly ConcurrentDictionary<string, ConcurrentQueue<StoredFact>> floors = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<Guid, StoredFact> facts = new();

        internal ConcurrentQueue<(string Floor, Guid Id)> SaveCalls { get; } = new();

        internal ConcurrentQueue<string> LoadCalls { get; } = new();

        internal Func<StoredFact, Task>? BeforeSave { get; set; }

        internal Func<string, Task>? BeforeLoad { get; set; }

        public async Task SaveAsync(string floor, StoredFact fact, CancellationToken ct)
        {
            SaveCalls.Enqueue((floor, fact.Id));
            if (BeforeSave is { } beforeSave)
            {
                await beforeSave(fact);
            }

            ct.ThrowIfCancellationRequested();
            if (!facts.TryAdd(fact.Id, fact))
            {
                throw new InvalidOperationException($"A saved fact already has ID {fact.Id}.");
            }

            floors.GetOrAdd(floor, _ => new ConcurrentQueue<StoredFact>()).Enqueue(fact);
        }

        public async Task<IReadOnlyList<StoredFact>> LoadAsync(string floor, CancellationToken ct)
        {
            LoadCalls.Enqueue(floor);
            if (BeforeLoad is { } beforeLoad)
            {
                await beforeLoad(floor);
            }

            ct.ThrowIfCancellationRequested();
            return floors.TryGetValue(floor, out var versions) ? versions.ToArray() : [];
        }

        public Task<StoredFact?> FindAsync(Guid id, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(facts.GetValueOrDefault(id));
        }
    }
}
