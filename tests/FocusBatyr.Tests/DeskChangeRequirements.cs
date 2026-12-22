using System.Runtime.CompilerServices;
using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class DeskChangeRequirements
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);

    /// <summary>W1. `Desk.ChangesAsync` first returns the current cards on a fresh desk in desk order.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task A_fresh_screen_shows_the_desk_in_its_given_order()
    {
        // The stockroom saved a code and a sales note.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var stockroom = turn.Desk(Roles.Manager);
        var stock = await stockroom.PutAsync(DealerFacts.StockCode, "HATCH-01");
        var note = await stockroom.PutAsync(DealerFacts.Remark, "Offer a test drive.");
        using var deadline = new CancellationTokenSource(Timeout);

        // The consultant opens a screen with the note listed first.
        var desk = turn.Desk(Roles.Consultant, DealerFacts.Remark, DealerFacts.StockCode);
        await using var screen = desk.ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        // The screen presents both saved cards in the desk's order.
        Assert.Equal(note.Id, (await NextAsync(screen)).Id);
        Assert.Equal(stock.Id, (await NextAsync(screen)).Id);
    }

    /// <summary>W2. `Desk.ChangesAsync` first returns the current cards the specialist has yet to take.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task A_screen_skips_a_card_already_taken_at_its_desk()
    {
        // The consultant has taken the stock code and has yet to take the note.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var stockroom = turn.Desk(Roles.Manager);
        await stockroom.PutAsync(DealerFacts.StockCode, "HATCH-01");
        var note = await stockroom.PutAsync(DealerFacts.Remark, "Offer delivery.");
        var desk = turn.Desk(Roles.Consultant, DealerFacts.StockCode, DealerFacts.Remark);
        await desk.GetAsync(DealerFacts.StockCode);
        using var deadline = new CancellationTokenSource(Timeout);

        // The consultant opens the screen.
        await using var screen = desk.ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        // The note is the first card still to show.
        Assert.Equal(note.Id, (await NextAsync(screen)).Id);
    }

    /// <summary>
    /// W3. `Desk.ChangesAsync` follows a changed card, a newly available card, and a withdrawal of a card it has
    /// shown.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task The_screen_follows_a_replacement_new_card_and_withdrawal()
    {
        // The consultant opens a screen with a code and a slot for a future note.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var stockroom = turn.Desk(Roles.Manager);
        var first = await stockroom.PutAsync(DealerFacts.StockCode, "HATCH-01");
        using var deadline = new CancellationTokenSource(Timeout);
        await using var screen = turn.Desk(Roles.Consultant, DealerFacts.StockCode, DealerFacts.Remark)
            .ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        Assert.Equal(first.Id, (await NextAsync(screen)).Id);

        // The stockroom corrects the code, posts a note and withdraws the code.
        var replacement = await stockroom.PutAsync(DealerFacts.StockCode, "HATCH-02");
        Assert.Equal(replacement.Id, (await NextAsync(screen)).Id);
        var note = await stockroom.PutAsync(DealerFacts.Remark, "Ask about delivery.");
        Assert.Equal(note.Id, (await NextAsync(screen)).Id);
        var withdrawal = await stockroom.PutAsync(DealerFacts.StockCode, null);

        // The screen receives the null-valued withdrawal.
        var card = await NextAsync(screen);
        Assert.Equal(withdrawal.Id, card.Id);
        Assert.Null(card.Value);
    }

    /// <summary>W4. `Desk.ChangesAsync` returns the specialist's own cards both at the start and after a new write.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task A_screen_shows_the_specialists_own_initial_card_and_later_edit()
    {
        // The consultant has a previous answer on file.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var writer = turn.Desk(Roles.Consultant);
        var original = await writer.PutAsync(new Answer("Visit after noon."));
        using var deadline = new CancellationTokenSource(Timeout);
        await using var screen = turn.Desk(Roles.Consultant, typeof(Answer)).ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        // The consultant reloads the screen and edits the answer.
        var previous = await NextAsync(screen);
        var replacement = await writer.PutAsync(new Answer("Visit after three."));
        var current = await NextAsync(screen);

        // Both cards belong to the consultant.
        Assert.Equal(original.Id, previous.Id);
        Assert.Equal(replacement.Id, current.Id);
        Assert.Equal(Roles.Consultant, previous.Author);
        Assert.Equal(Roles.Consultant, current.Author);
    }

    /// <summary>
    /// W5. `Desk.ChangesAsync` returns a withdrawal once for a card already taken or shown. Null items of
    /// accumulating facts and withdrawals of unknown cards are omitted.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task Only_a_known_single_card_is_withdrawn_and_it_is_shown_once()
    {
        // A known code sits beside an unknown note and an empty journal item.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var stockroom = turn.Desk(Roles.Manager);
        await stockroom.PutAsync(DealerFacts.StockCode, "HATCH-01");
        await stockroom.PutAsync(DealerFacts.Remark, null);
        await stockroom.PutAsync(DealerFacts.Journal, null);
        var desk = turn.Desk(Roles.Consultant, DealerFacts.Remark, DealerFacts.Journal, DealerFacts.StockCode);
        await desk.GetAsync(DealerFacts.StockCode);
        using var deadline = new CancellationTokenSource(Timeout);
        await using var screen = desk.ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        // The stockroom withdraws the code twice and later posts a journal entry.
        var firstChange = NextAsync(screen);
        var withdrawal = await stockroom.PutAsync(DealerFacts.StockCode, null);
        Assert.Equal(withdrawal.Id, (await firstChange).Id);
        await stockroom.PutAsync(DealerFacts.StockCode, null);
        var entry = await stockroom.PutAsync(DealerFacts.Journal, "Inventory is confirmed.");

        // The repeated withdrawal does not get in front of the new entry.
        Assert.Equal(entry.Id, (await NextAsync(screen)).Id);
    }

    /// <summary>
    /// W6. When `Desk.ChangesAsync` reports a change to a draft's inputs, the draft's late write is still refused.
    /// The canceled draft can start another watch.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task Showing_a_change_does_not_allow_the_draft_to_save_a_late_answer()
    {
        // The consultant has taken a code for the draft.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var stockroom = turn.Desk(Roles.Manager);
        await stockroom.PutAsync(DealerFacts.StockCode, "HATCH-01");
        var draft = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        await draft.GetAllAsync();
        using var deadline = new CancellationTokenSource(Timeout);
        await using var screen = draft.ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        // The stockroom corrects the code and the screen displays it.
        var pending = NextAsync(screen);
        var correction = await stockroom.PutAsync(DealerFacts.StockCode, "HATCH-02");
        Assert.Equal(correction.Id, (await pending).Id);

        // The draft cannot answer late, and a reloaded screen can still read the correction.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => draft.PutAsync(new Answer("I found HATCH-01.")));
        Assert.True(draft.Token.IsCancellationRequested);
        Assert.Null(await turn.GetAsync<Answer>());
        await using var reload = draft.ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        Assert.Equal(correction.Id, (await NextAsync(reload)).Id);
    }

    /// <summary>W7. Showing a card through `Desk.ChangesAsync` leaves the desk's recorded inputs and token as they were.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task A_screen_card_never_becomes_an_input_to_the_consultants_answer()
    {
        // The consultant took the stock code from a two-card desk.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var stockroom = turn.Desk(Roles.Manager);
        var code = await stockroom.PutAsync(DealerFacts.StockCode, "HATCH-01");
        var note = await stockroom.PutAsync(DealerFacts.Remark, "Offer delivery.");
        var desk = turn.Desk(Roles.Consultant, DealerFacts.StockCode, DealerFacts.Remark);
        await desk.GetAsync(DealerFacts.StockCode);
        using var deadline = new CancellationTokenSource(Timeout);

        // The screen displays the untaken note while the consultant records an answer.
        await using var screen = desk.ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        Assert.Equal(note.Id, (await NextAsync(screen)).Id);
        var answer = await desk.PutAsync(new Answer("The hatchback is in stock."));

        // Only the code was taken for the decision.
        Assert.Equal(code.Id, Assert.Single(answer.BasedOn).Id);
        Assert.False(desk.Token.IsCancellationRequested);
    }

    /// <summary>W8. `Desk.ChangesAsync` delivers the latest value when a write lands during an earlier read of that card.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task A_write_during_the_first_read_reaches_the_screen_without_another_write()
    {
        // The first store read holds a snapshot of the original stock code.
        var store = new ReadGateStore();
        using var services = new ServiceCollection()
            .AddSingleton<IFactStore>(store)
            .AddFocusBatyr(typeof(Dealership).Assembly)
            .BuildServiceProvider();
        var turn = Dealership.OpenTurn(services);
        var stockroom = turn.Desk(Roles.Manager);
        var original = await stockroom.PutAsync(DealerFacts.StockCode, "HATCH-01");
        using var deadline = new CancellationTokenSource(Timeout);
        await using var screen = turn.Desk(Roles.Consultant, DealerFacts.StockCode).ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        // The stockroom writes a correction after the store took its snapshot.
        var first = NextAsync(screen);
        await store.Captured.Task.WaitAsync(deadline.Token);
        var correction = await stockroom.PutAsync(DealerFacts.StockCode, "HATCH-02");
        store.Release.SetResult();
        Assert.Equal(original.Id, (await first).Id);

        // The correction arrives even though there will be no further write.
        Assert.Equal(correction.Id, (await NextAsync(screen)).Id);
    }

    /// <summary>
    /// W9. Concurrent `Desk.ChangesAsync` watches on the same desk and on different desks independently receive the
    /// final cards after parallel writes.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task Parallel_stockroom_writes_reach_every_screens_final_card()
    {
        // Several buyers each have two watches on one desk and a third on a separate desk.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        using var deadline = new CancellationTokenSource(Timeout);
        var turns = Enumerable.Range(0, 6)
            .Select(index => company.Open(new Client($"buyer-{index}")).Open(new Turn("first")))
            .ToArray();
        var screens = turns.SelectMany((turn, index) =>
        {
            var desk = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
            var other = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
            var final = $"Buyer {index}, final.";
            return new[]
            {
                FollowFinalAsync(desk, final, deadline.Token),
                FollowFinalAsync(desk, final, deadline.Token),
                FollowFinalAsync(other, final, deadline.Token),
            };
        }).ToArray();

        // Stockrooms for different buyers update their cards in parallel.
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writers = turns.Select((turn, index) => Task.Run(async () =>
        {
            await start.Task;
            var stockroom = turn.Desk(Roles.Manager);
            for (var pass = 0; pass < 20; pass++)
            {
                await stockroom.PutAsync(DealerFacts.StockCode, $"Buyer {index}, draft {pass}.");
            }

            await stockroom.PutAsync(DealerFacts.StockCode, $"Buyer {index}, final.");
        })).ToArray();
        start.SetResult();
        await Task.WhenAll(writers);

        // Every screen saw the final value for its own buyer.
        var finalCards = await Task.WhenAll(screens);
        Assert.Equal(18, finalCards.Length);
    }

    /// <summary>
    /// W10. An active `Desk.ChangesAsync` watch keeps its desk and scope alive through garbage collection, and they
    /// are collectible after the watch ends.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task An_active_screen_keeps_its_desk_alive_and_releases_it_when_closed()
    {
        // The company stays open while a tokenless screen waits for its first card.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var shown = new TaskCompletionSource<Fact>(TaskCreationOptions.RunContinuationsAsynchronously);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var watch = OpenTokenlessScreen(company, shown, closed);

        // The caller kept only weak references when the stockroom posts its first card.
        CollectClosedScreens();
        var stayedAlive = watch.Desk.IsAlive && watch.Turn.IsAlive;
        try
        {
            var written = await company.Open(new Client("buyer")).Open(new Turn("first"))
                .Desk(Roles.Manager).PutAsync(DealerFacts.StockCode, "HATCH-01");
            var card = await shown.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
            Assert.Equal(written.Id, card.Id);
            Assert.True(stayedAlive);
        }
        finally
        {
            company.Open(new Client("buyer")).Open(new Turn("first")).Cancel();
        }

        // Closing the turn ends the screen and releases both objects.
        await closed.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        using var deadline = new CancellationTokenSource(Timeout);
        do
        {
            // Let the cancellation completion unwind before checking for surviving references.
            await Task.Yield();
            CollectClosedScreens();
        }
        while ((watch.Desk.IsAlive || watch.Turn.IsAlive) && !deadline.IsCancellationRequested);

        // Both objects can be collected after the screen closes.
        Assert.False(watch.Desk.IsAlive);
        Assert.False(watch.Turn.IsAlive);
        GC.KeepAlive(company);
    }

    /// <summary>W11. Canceling the caller's token ends `Desk.ChangesAsync` with `OperationCanceledException`.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task Canceling_the_screen_request_throws_a_cancellation_exception()
    {
        // An empty screen is waiting on a stock card.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        using var request = new CancellationTokenSource();
        await using var screen = turn.Desk(Roles.Consultant, DealerFacts.StockCode).ChangesAsync(request.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        var pending = screen.MoveNextAsync().AsTask();

        // The caller closes the request.
        request.Cancel();

        // The caller sees normal .NET cancellation.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(Timeout, TestContext.Current.CancellationToken));
    }

    /// <summary>W12. Canceling the scope ends `Desk.ChangesAsync` normally.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task Canceling_the_turn_ends_its_screen_normally()
    {
        // The consultant waits for a stock card in an empty turn.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        using var deadline = new CancellationTokenSource(Timeout);
        await using var screen = turn.Desk(Roles.Consultant, DealerFacts.StockCode).ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        var pending = screen.MoveNextAsync().AsTask();

        // The dealership cancels the turn.
        turn.Cancel();

        // The stream reaches the end without an exception.
        Assert.False(await pending);
    }

    /// <summary>W13. Canceling the desk alone leaves its `Desk.ChangesAsync` watch running.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task Canceling_an_individual_desk_does_not_close_its_screen()
    {
        // The consultant's screen is waiting for a stock code.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var desk = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        using var deadline = new CancellationTokenSource(Timeout);
        await using var screen = desk.ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        var pending = NextAsync(screen);

        // The consultant stops working, then the stockroom supplies the code.
        desk.Cancel();
        var code = await turn.Desk(Roles.Manager).PutAsync(DealerFacts.StockCode, "HATCH-01");

        // The screen still displays the new code.
        Assert.Equal(code.Id, (await pending).Id);
    }

    /// <summary>W14. `Desk.ChangesAsync` leaves absent cards out without calling the resolver or raising `Missing`.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task A_screen_leaves_an_absent_card_without_asking_the_resolver()
    {
        // The desk has a note and its stock-code slot is empty.
        var resolver = new CountingResolver();
        using var services = new ServiceCollection()
            .AddSingleton<IFactResolver>(resolver)
            .AddFocusBatyr(typeof(Dealership).Assembly)
            .BuildServiceProvider();
        var turn = Dealership.OpenTurn(services);
        var note = await turn.Desk(Roles.Manager).PutAsync(DealerFacts.Remark, "Ask about delivery.");
        var missing = 0;
        turn.Missing += (_, _) => missing++;
        using var deadline = new CancellationTokenSource(Timeout);

        // The screen reads the desk with the absent code listed first.
        await using var screen = turn.Desk(Roles.Consultant, DealerFacts.StockCode, DealerFacts.Remark)
            .ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);

        // Only the existing note is shown.
        Assert.Equal(note.Id, (await NextAsync(screen)).Id);
        Assert.Equal(0, resolver.Requests);
        Assert.Equal(0, missing);
    }

    /// <summary>
    /// W15. A stock write for one client causes no store reads by another client's `Desk.ChangesAsync` screen.
    /// A promotion written on their shared company floor wakes the screen.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task A_stock_write_leaves_other_screens_idle_and_a_shared_promotion_wakes_them()
    {
        // The company runs a promotion for two buyers, each with a separate turn.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var company = Dealership.OpenCompany(services);
        var stockTurn = company.Open(new Client("stock-buyer")).Open(new Turn("first"));
        var screenTurn = company.Open(new Client("screen-buyer")).Open(new Turn("first"));
        var manager = company.Desk(Roles.Manager);
        var initial = await manager.PutAsync(new CompanyPromotion("Free delivery"));
        using var deadline = new CancellationTokenSource(Timeout);
        await using var screen = screenTurn.Desk(Roles.Consultant, typeof(CompanyPromotion), DealerFacts.StockCode)
            .ChangesAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        Assert.Equal(initial.Id, (await NextAsync(screen)).Id);
        store.Reads.Clear();

        // The stockroom writes for the other buyer while the screen is between cards.
        await stockTurn.Desk(Roles.Manager).PutAsync(DealerFacts.StockCode, "HATCH-01");
        var pending = NextAsync(screen);
        var localReads = store.Reads.ToArray();

        // A company promotion reaches this screen, and the stock write caused no reads.
        var shared = await manager.PutAsync(new CompanyPromotion("Free winter tires"));
        Assert.Equal(shared.Id, (await pending).Id);
        Assert.Empty(localReads);
    }

    private static async Task<Fact> NextAsync(IAsyncEnumerator<Fact> screen)
    {
        Assert.True(await screen.MoveNextAsync());
        return screen.Current;
    }

    private static async Task<Fact> FollowFinalAsync(Desk desk, string expected, CancellationToken ct)
    {
        await foreach (var card in desk.ChangesAsync(ct))
        {
            if (card.Value is string value && value == expected)
            {
                return card;
            }
        }

        throw new InvalidOperationException("The screen closed before the final stock code.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Desk, WeakReference Turn) OpenTokenlessScreen(
        Scope company, TaskCompletionSource<Fact> shown, TaskCompletionSource closed)
    {
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        var desk = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        _ = FollowWithoutTokenAsync(desk, shown, closed);
        return (new WeakReference(desk), new WeakReference(turn));
    }

    private static async Task FollowWithoutTokenAsync(Desk desk, TaskCompletionSource<Fact> shown, TaskCompletionSource closed)
    {
        try
        {
            await foreach (var card in desk.ChangesAsync())
            {
                shown.TrySetResult(card);
            }

            closed.TrySetResult();
        }
        catch (Exception error)
        {
            shown.TrySetException(error);
            closed.TrySetException(error);
        }
    }

    private static void CollectClosedScreens()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    private sealed class ReadGateStore : IFactStore
    {
        private readonly CountingFactStore inner = new();
        private int gated;

        internal TaskCompletionSource Captured { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task SaveAsync(ScopeAddress floor, StoredFact fact, CancellationToken ct) => inner.SaveAsync(floor, fact, ct);

        public async Task<StoredFact?> LatestAsync(ScopeAddress floor, string name, CancellationToken ct)
        {
            var snapshot = await inner.LatestAsync(floor, name, ct);
            if (name == DealerFacts.StockCode.Name && Interlocked.Exchange(ref gated, 1) == 0)
            {
                Captured.SetResult();
                await Release.Task.WaitAsync(ct);
            }

            return snapshot;
        }

        public Task<IReadOnlyList<StoredFact>> AllAsync(ScopeAddress floor, string name, CancellationToken ct) =>
            inner.AllAsync(floor, name, ct);

        public Task<StoredFact?> FindAsync(Guid id, CancellationToken ct) => inner.FindAsync(id, ct);
    }

    private sealed class CountingResolver : IFactResolver
    {
        internal int Requests { get; private set; }

        public Task ResolveAsync(Scope scope, FactKey key, CancellationToken ct)
        {
            Requests++;
            return Task.CompletedTask;
        }
    }
}
