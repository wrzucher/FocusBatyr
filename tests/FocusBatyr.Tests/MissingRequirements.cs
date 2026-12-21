using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class MissingRequirements
{
    /// <summary>
    /// M1. On an allowed request for an absent fact, `Desk.GetAsync` awaits `IFactResolver.ResolveAsync` with the
    /// request's scope and key, then returns the fact if it was written. It does not raise `Scope.Missing` in that
    /// case.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task The_desk_waits_for_the_resolver_and_takes_the_fact_it_writes()
    {
        // The consultant's desk already shows an empty stock-code slot.
        var stockroomReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stockroom = new Stockroom(async (scope, _, _) =>
        {
            await stockroomReady.Task;
            await scope.Desk(Roles.Manager).PutAsync(DealerFacts.StockCode, "HATCH-01");
        });
        using var services = BuildServices(stockroom);
        var turn = Dealership.OpenTurn(services);
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        Assert.Empty(await consultant.GetAllAsync());
        var missing = 0;
        turn.Missing += (_, _) => missing++;

        // The consultant waits while the stockroom writes the requested code.
        var pending = consultant.GetAsync(DealerFacts.StockCode);
        var wasWaiting = !pending.IsCompleted;
        stockroomReady.SetResult();
        var found = await pending;
        var answer = await consultant.PutAsync(new Answer("The hatchback is available."));

        // The requested fact reaches the same active desk and is used for the answer.
        Assert.True(wasWaiting);
        Assert.Equal("HATCH-01", found?.Value);
        var request = Assert.Single(stockroom.Requests);
        Assert.Same(turn, request.Scope);
        Assert.Same(DealerFacts.StockCode, request.Key);
        Assert.Equal(consultant.Token, request.Token);
        Assert.False(consultant.Token.IsCancellationRequested);
        Assert.Equal(found?.Id, Assert.Single(answer.BasedOn).Id);
        Assert.Equal(0, missing);
    }

    /// <summary>
    /// M2. If the fact remains absent after `IFactResolver.ResolveAsync` completes, `Desk.GetAsync` raises
    /// `Scope.Missing` for the requesting desk and key, then returns `null`.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task The_desk_reports_a_miss_after_the_resolver_finishes_without_a_fact()
    {
        // The stockroom checks its inventory but does not have the requested code.
        var checkedStock = false;
        var stockroom = new Stockroom(async (_, _, _) =>
        {
            await Task.Yield();
            checkedStock = true;
        });
        using var services = BuildServices(stockroom);
        var turn = Dealership.OpenTurn(services);
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        var misses = new List<(Desk Desk, FactKey Key, bool Checked)>();
        turn.Missing += (desk, key) => misses.Add((desk, key, checkedStock));

        // The consultant asks the stockroom and then records an answer.
        var stock = await consultant.GetAsync(DealerFacts.StockCode);
        var answer = await consultant.PutAsync(new Answer("I'll confirm the stock code later."));

        // The missing notice and the empty slot follow the completed stock check.
        Assert.Null(stock);
        var miss = Assert.Single(misses);
        Assert.Same(consultant, miss.Desk);
        Assert.Same(DealerFacts.StockCode, miss.Key);
        Assert.True(miss.Checked);
        var slot = Assert.Single(answer.BasedOn);
        Assert.Equal(Guid.Empty, slot.Id);
        Assert.Equal(DealerFacts.StockCode.Name, slot.Name);
    }

    /// <summary>
    /// M3. With no resolver registered, an allowed request for an absent fact through `Desk.GetAsync` raises
    /// `Scope.Missing` for the requesting desk and key and returns `null`.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task An_allowed_absent_fact_raises_missing_without_a_resolver()
    {
        // The showroom has no stockroom resolver and the consultant may ask for a code.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        var misses = new List<(Desk Desk, FactKey Key)>();
        turn.Missing += (desk, key) => misses.Add((desk, key));

        // The consultant asks for the code.
        var stock = await consultant.GetAsync(DealerFacts.StockCode);

        // The desk has no code and the turn reports the request.
        Assert.Null(stock);
        var miss = Assert.Single(misses);
        Assert.Same(consultant, miss.Desk);
        Assert.Same(DealerFacts.StockCode, miss.Key);
    }

    /// <summary>
    /// M4. `Desk.GetAsync` returns an existing fact with a `null` value without calling `IFactResolver.ResolveAsync`
    /// or raising `Scope.Missing`.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task A_fact_with_a_null_value_never_calls_the_resolver_or_raises_missing()
    {
        // The consultant deliberately leaves no answer for the supervisor.
        var stockroom = new Stockroom((_, _, _) => Task.CompletedTask);
        using var services = BuildServices(stockroom);
        var turn = Dealership.OpenTurn(services);
        var saved = await turn.Desk(Roles.Consultant).PutAsync<Answer>(null);
        var missing = 0;
        turn.Missing += (_, _) => missing++;

        // The supervisor looks for the recorded answer.
        var answer = await turn.Desk(Roles.Supervisor).GetAsync<Answer>();

        // The supervisor finds the decision the consultant already made.
        Assert.NotNull(answer);
        Assert.Equal(saved.Id, answer.Id);
        Assert.Null(answer.Value);
        Assert.Empty(stockroom.Requests);
        Assert.Equal(0, missing);
    }

    /// <summary>
    /// M5. `Desk.GetAllAsync` leaves absent facts out of its result without calling `IFactResolver.ResolveAsync` or
    /// raising `Scope.Missing`.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAllAsync))]
    public async Task A_bulk_read_leaves_out_an_absent_fact_without_resolving_it()
    {
        // The desk has a buyer message and a slot for a stock code.
        var stockroom = new Stockroom((_, _, _) => Task.CompletedTask);
        using var services = BuildServices(stockroom);
        var turn = Dealership.OpenTurn(services);
        var message = await turn.Desk(Roles.Customer).PutAsync(new Message("Is the hatchback available?"));
        var missing = 0;
        turn.Missing += (_, _) => missing++;

        // The consultant takes the whole desk.
        var facts = await turn.Desk(Roles.Consultant, typeof(Message), DealerFacts.StockCode).GetAllAsync();

        // The bulk read shows the message and leaves the stockroom undisturbed.
        Assert.Equal(message.Id, Assert.Single(facts).Id);
        Assert.Empty(stockroom.Requests);
        Assert.Equal(0, missing);
    }

    /// <summary>
    /// M6. An absent fact read through `Scope.GetAsync` returns `null` without calling `IFactResolver.ResolveAsync`
    /// or raising `Scope.Missing`.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_scope_read_of_an_absent_fact_does_not_request_a_resolver()
    {
        // A turn can reach the stockroom from a desk, but no code has been written.
        var stockroom = new Stockroom((_, _, _) => Task.CompletedTask);
        using var services = BuildServices(stockroom);
        var turn = Dealership.OpenTurn(services);
        var missing = 0;
        turn.Missing += (_, _) => missing++;

        // The showroom checks whether a code is already recorded.
        var stock = await turn.GetAsync(DealerFacts.StockCode);

        // The scope check reports absence without asking the stockroom.
        Assert.Null(stock);
        Assert.Empty(stockroom.Requests);
        Assert.Equal(0, missing);
    }

    /// <summary>
    /// M7. `Desk.GetAsync` raises `Scope.Missing` on the requesting desk's scope and on every ancestor scope when the
    /// requested fact remains absent.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task The_turn_and_each_ancestor_hear_a_missing_request()
    {
        // The company is listening for requests from both clients.
        using var services = Dealership.BuildServices();
        var root = services.GetRequiredService<Scope>();
        var company = Dealership.OpenCompany(services);
        var client = company.Open(new Client("buyer"));
        var turn = client.Open(new Turn("first"));
        var otherClient = company.Open(new Client("another-buyer"));
        var consultant = turn.Desk(Roles.Consultant, typeof(CompanyPromotion));
        var notices = new List<(Scope Scope, Desk Desk, FactKey Key)>();
        foreach (var scope in new[] { root, company, client, turn, otherClient })
        {
            scope.Missing += (desk, key) => notices.Add((scope, desk, key));
        }

        // The consultant asks for a promotion that the company has yet to announce.
        Assert.Null(await consultant.GetAsync<CompanyPromotion>());

        // Exactly the requesting scope and its ancestors receive the desk and fact key.
        Assert.Equal(4, notices.Count);
        foreach (var scope in new[] { root, company, client, turn })
        {
            var notice = Assert.Single(notices, item => item.Scope == scope);
            Assert.Same(consultant, notice.Desk);
            Assert.Equal(nameof(CompanyPromotion), notice.Key.Name);
            Assert.Equal(typeof(CompanyPromotion), notice.Key.Type);
        }
    }

    /// <summary>M8. An exception thrown by `IFactResolver.ResolveAsync` propagates out of `Desk.GetAsync` unchanged.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task The_stockrooms_exception_reaches_the_requesting_desk_unchanged()
    {
        // The stockroom is unavailable.
        var failure = new InvalidOperationException("The stockroom is offline.");
        var stockroom = new Stockroom((_, _, _) => Task.FromException(failure));
        using var services = BuildServices(stockroom);
        var turn = Dealership.OpenTurn(services);
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.StockCode);

        // The consultant tries to look up the code.
        var received = await Assert.ThrowsAsync<InvalidOperationException>(() => consultant.GetAsync(DealerFacts.StockCode));

        // The desk receives the original failure.
        Assert.Same(failure, received);
    }

    private static ServiceProvider BuildServices(Stockroom stockroom)
    {
        return new ServiceCollection()
            .AddSingleton<IFactResolver>(stockroom)
            .AddFocusBatyr(typeof(Dealership).Assembly)
            .BuildServiceProvider();
    }

    private sealed class Stockroom(Func<Scope, FactKey, CancellationToken, Task> lookup) : IFactResolver
    {
        internal List<(Scope Scope, FactKey Key, CancellationToken Token)> Requests { get; } = [];

        public Task ResolveAsync(Scope scope, FactKey key, CancellationToken ct)
        {
            Requests.Add((scope, key, ct));
            return lookup(scope, key, ct);
        }
    }
}
