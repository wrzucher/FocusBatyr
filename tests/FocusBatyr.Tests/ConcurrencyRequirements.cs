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
        using var fresh = store.BuildServices();
        var restored = await Dealership.OpenClient(fresh).GetAllAsync<Message>();
        Assert.Equal(written.Select(fact => fact.Id).Order(), restored.Select(fact => fact.Id).Order());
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
    /// P6. Canceling a desk waiting on a store read through `Desk.GetAsync` leaves another desk able to finish
    /// reading the same fact.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task Canceling_one_pending_reader_leaves_the_other_reader_active()
    {
        // The saved answer is waiting behind a gate in the dealership store.
        var store = new CountingFactStore();
        using var previous = store.BuildServices();
        var saved = await Dealership.OpenTurn(previous).Desk(Roles.Consultant).PutAsync(new Answer("Visit after noon."));
        var floor = Assert.Single(store.Saves).Floor;
        var allowRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        store.BeforeRead = (address, _, token) => address.Equals(floor) ? allowRead.Task.WaitAsync(token) : Task.CompletedTask;
        using var fresh = store.BuildServices();
        var turn = Dealership.OpenTurn(fresh);
        var first = turn.Desk(Roles.Supervisor);
        var second = turn.Desk(Roles.Supervisor);

        // Both desks ask for the answer, then one of them stops.
        var canceled = first.GetAsync<Answer>();
        var waiting = second.GetAsync<Answer>();
        first.Cancel();
        allowRead.SetResult();

        // The live desk finishes its own read.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceled);
        Assert.Equal(saved.Id, (await waiting)?.Id);
        Assert.Equal(2, store.Reads.Count);
    }

    /// <summary>
    /// P8. `Desk.PutAsync` cancels a live desk that observed the replaced input, even when the writer opened a scope
    /// at the same address in a separate `Scope.Open` call.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task Writing_through_a_reopened_address_cancels_its_live_observer()
    {
        // The consultant is holding a desk after reading a message.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var original = company.Open(new Client("buyer")).Open(new Turn("first"));
        await original.Desk(Roles.Customer).PutAsync(new Message("I want a hatchback."));
        var consultant = original.Desk(Roles.Consultant);
        await consultant.GetAsync<Message>();

        // An independent opener uses the same address to record a change.
        var reopened = company.Open(new Client("buyer")).Open(new Turn("first"));
        await reopened.Desk(Roles.Customer).PutAsync(new Message("I want a wagon."));

        // The live consultant was working with the earlier message.
        Assert.True(consultant.Token.IsCancellationRequested);
    }

    /// <summary>
    /// P9. After 10,000 clients each open a turn with `Scope.Open`, write, and are dropped, the client scopes, turn
    /// scopes, and desks are collectible while the company remains reachable.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Open))]
    public async Task Ten_thousand_finished_clients_leave_no_live_scopes_or_desks()
    {
        // The dealership keeps its company open while serving 10,000 buyers.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var finished = new List<WeakReference>(30000);

        // Each buyer finishes a turn and the dealership drops the client, turn, and desk.
        for (var buyer = 0; buyer < 10000; buyer++)
        {
            var (client, turn, desk) = await FinishTurnAsync(company, buyer);
            finished.Add(client);
            finished.Add(turn);
            finished.Add(desk);
        }

        CollectFinishedWork();

        // The company survives and the finished work can be collected.
        Assert.All(finished, reference => Assert.False(reference.IsAlive));
        GC.KeepAlive(company);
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
    private static async Task<(WeakReference Client, WeakReference Turn, WeakReference Desk)> FinishTurnAsync(Scope company, int buyer)
    {
        var client = company.Open(new Client($"buyer-{buyer}"));
        var turn = client.Open(new Turn("first"));
        var desk = turn.Desk(Roles.Consultant);
        await desk.PutAsync(new Answer("A test drive is available."));
        return (new WeakReference(client), new WeakReference(turn), new WeakReference(desk));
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
