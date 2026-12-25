using System.Runtime.CompilerServices;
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
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var client = Dealership.OpenClient(services);
        var first = client.Open(new Turn("first")).Desk(Roles.Customer);
        var second = client.Open(new Turn("second")).Desk(Roles.Customer);
        var allowSaves = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        store.BeforeSave = (_, _) => allowSaves.Task;

        // The two messages are both ready to save.
        var firstWrite = first.PutAsync(new Message("Can I see the hatchback?"));
        var secondWrite = second.PutAsync(new Message("I also need a delivery quote."));
        var savesInProgress = store.Saves.Count;
        allowSaves.SetResult();
        var written = await Task.WhenAll(firstWrite, secondWrite);

        // Both decisions are current on the shared client floor and present in the store.
        Assert.Equal(2, savesInProgress);
        var messages = await client.GetAllAsync<Message>();
        Assert.Equal(written.Select(fact => fact.Id).Order(), messages.Select(fact => fact.Id).Order());
        var restored = await store.FindManyAsync(written.Select(fact => fact.Ref).ToArray(), TestContext.Current.CancellationToken);
        Assert.Equal(written.Select(fact => fact.Id), restored.Select(item => item.Found!.Id));
    }

    /// <summary>
    /// P3. Calls to `Scope.Open` for the same address return the same scope object while it is reachable, including
    /// concurrent opens.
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
    /// P5. A write through `Desk.PutAsync` on one client leaves `Desk.Token` active on a desk that took an input with
    /// the same name on a sibling client.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.Token))]
    public async Task A_write_leaves_both_clients_active()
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

        // Both consultants can use the messages already taken.
        Assert.False(firstConsultant.Token.IsCancellationRequested);
        Assert.False(secondConsultant.Token.IsCancellationRequested);
        var answer = await secondConsultant.PutAsync(new Answer("The wagon is available."));
        Assert.Equal(secondMessage.Id, Assert.Single(answer.BasedOn).Id);
    }

    /// <summary>P6. Canceling one desk waiting on a deferred import leaves the shared load running for the other desk.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task Canceling_one_consultant_leaves_the_shared_stock_check_running()
    {
        // Two consultants need the same stock check.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var release = new TaskCompletionSource<Fact<string>?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        turn.Import(DealerFacts.StockCode, token =>
        {
            Interlocked.Increment(ref calls);
            return release.Task.WaitAsync(token);
        });
        var first = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        var second = turn.Desk(Roles.Manager, DealerFacts.StockCode);
        var canceled = first.GetAsync(DealerFacts.StockCode);
        var waiting = second.GetAsync(DealerFacts.StockCode);

        // The first consultant stops before the stockroom replies.
        first.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            canceled.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.False(waiting.IsCompleted);
        var stock = Fact<string>.Restore(new FactRef(Guid.NewGuid(), DealerFacts.StockCode.Name),
            "HATCH", Roles.Manager, DateTimeOffset.UtcNow, []);
        release.SetResult(stock);

        // One check served the surviving desk.
        Assert.Equal(stock.Ref, (await waiting)?.Ref);
        Assert.Empty(first.Taken);
        Assert.Equal(1, calls);
    }

    /// <summary>P8. A write through a reopened `Scope` updates the shared input without canceling an existing desk or changing its earlier observations.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task Writing_through_a_reopened_address_preserves_the_original_observation()
    {
        // The consultant is holding a desk after reading a message.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var original = company.Open(new Client("buyer")).Open(new Turn("first"));
        var first = await original.Desk(Roles.Customer).PutAsync(new Message("I want a hatchback."));
        var consultant = original.Desk(Roles.Consultant);
        await consultant.GetAsync<Message>();

        // An independent opener uses the same address to record a change.
        var reopened = company.Open(new Client("buyer")).Open(new Turn("first"));
        var latest = await reopened.Desk(Roles.Customer).PutAsync(new Message("I want a wagon."));

        // The live consultant was working with the earlier message.
        Assert.False(consultant.Token.IsCancellationRequested);
        Assert.Equal(first.Ref, Assert.Single(consultant.Taken));
        Assert.Equal(latest.Ref, (await original.GetAsync<Message>())?.Ref);
    }

    /// <summary>P9. `Scope.Open` retains child scopes and their facts for the run. After the service scope ends, 10,000 clients, their turns and their desks are collectible.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Open))]
    public async Task Finished_clients_are_released_with_the_service_scope()
    {
        // One run serves a large group of buyers.
        using var services = Dealership.BuildServices();
        var finished = new List<WeakReference>(30000);

        // The dealer closes this run but keeps the application running.
        await FinishRunAsync(services, finished);
        CollectFinishedWork();

        // The application retains no clients, turns or desks from the completed run.
        Assert.Equal(30000, finished.Count);
        Assert.All(finished, reference => Assert.False(reference.IsAlive));
        GC.KeepAlive(services);
    }

    /// <summary>
    /// P10. A `Scope.Desk` that has taken an input is collectible after its caller drops it, even if its scope is
    /// still reachable and the desk was never canceled.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Desk))]
    public async Task An_uncanceled_desk_can_be_collected_while_its_turn_stays_open()
    {
        // The dealer keeps the turn open with a message on file.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        await turn.Desk(Roles.Customer).PutAsync(new Message("Do you have a wagon?"));

        // The consultant reads the message and leaves without canceling.
        var abandoned = await LeaveDeskAsync(turn);
        CollectFinishedWork();

        // The desk can be collected even though the turn is still open.
        Assert.False(abandoned.IsAlive);
        GC.KeepAlive(turn);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task FinishRunAsync(ServiceProvider services, List<WeakReference> finished)
    {
        using var run = services.CreateScope();
        var company = Dealership.OpenCompany(run.ServiceProvider);
        for (var buyer = 0; buyer < 10000; buyer++)
        {
            var client = company.Open(new Client($"buyer-{buyer}"));
            var turn = client.Open(new Turn("first"));
            var desk = turn.Desk(Roles.Consultant);
            await desk.PutAsync(new Answer("A test drive is available."));
            finished.Add(new WeakReference(client));
            finished.Add(new WeakReference(turn));
            finished.Add(new WeakReference(desk));
        }

        CollectFinishedWork();
        Assert.True(finished[0].IsAlive);
        Assert.True(finished[1].IsAlive);
        var reopened = company.Open(new Client("buyer-0")).Open(new Turn("first"));
        Assert.Equal("A test drive is available.", (await reopened.GetAsync<Answer>())?.Value?.Text);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<WeakReference> LeaveDeskAsync(Scope turn)
    {
        var desk = turn.Desk(Roles.Consultant);
        await desk.GetAsync<Message>();
        Assert.False(desk.Token.IsCancellationRequested);
        return new WeakReference(desk);
    }

    private static void CollectFinishedWork()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
