using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class MissingRequirements
{
    /// <summary>M1. `Desk.GetAsync` waits for the requested key's deferred import, takes its original version without saving it, and raises no `Scope.Missing` event.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task The_consultant_waits_for_the_original_stock_version()
    {
        // The stockroom has a version ready but the transfer is delayed.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var stock = Stock("HATCH-01");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = 0;
        turn.Import(DealerFacts.StockCode, async token =>
        {
            requests++;
            await release.Task.WaitAsync(token);
            return stock;
        });
        var missing = 0;
        turn.Missing += (_, _) => missing++;
        var desk = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        Assert.Equal(0, requests);

        // Only the explicit request starts loading.
        var pending = desk.GetAsync(DealerFacts.StockCode);
        Assert.False(pending.IsCompleted);
        release.SetResult();
        var found = await pending;

        // The original version and its references are available without a new write.
        Assert.NotNull(found);
        Assert.Equal(stock.Ref, found.Ref);
        Assert.Equal(stock.Author, found.Author);
        Assert.Equal(stock.CreatedAt, found.CreatedAt);
        Assert.Equal(stock.BasedOn, found.BasedOn);
        Assert.Equal(stock.Value, found.Value);
        Assert.Equal(stock.Ref, Assert.Single(desk.Taken));
        Assert.Empty(desk.Written);
        Assert.Empty(store.Reads);
        Assert.Empty(store.Saves);
        Assert.Equal(0, missing);
        Assert.Equal(1, requests);
    }

    /// <summary>M2. After a deferred import returns `null`, `Desk.GetAsync` reports `Scope.Missing` for the requesting desk and key. Further requests reuse the confirmed absence.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task A_confirmed_absence_is_shared_after_one_check()
    {
        // The stockroom confirms there is no such code.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var requests = 0;
        turn.Import(DealerFacts.StockCode, async _ =>
        {
            await Task.Yield();
            requests++;
            return null;
        });
        var desk = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        var misses = new List<Desk>();
        turn.Missing += (requester, key) =>
        {
            Assert.Equal(1, requests);
            Assert.Equal(DealerFacts.StockCode.Name, key.Name);
            misses.Add(requester);
        };

        // Another desk asks the same question.
        Assert.Null(await desk.GetAsync(DealerFacts.StockCode));
        var other = turn.Desk(Roles.Manager, DealerFacts.StockCode);
        Assert.Null(await other.GetAsync(DealerFacts.StockCode));

        // Each requester hears about the single stock check.
        Assert.Equal(new[] { desk, other }, misses);
        Assert.Equal(1, requests);
        Assert.Equal(new FactRef(Guid.Empty, DealerFacts.StockCode.Name), Assert.Single(desk.Taken));
    }

    /// <summary>M3. Without a deferred import, an allowed request for an absent fact through `Desk.GetAsync` raises `Scope.Missing` for the requesting desk and key and returns `null`.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task An_allowed_absent_fact_raises_missing_without_a_loader()
    {
        // The showroom has no stockroom loader and the consultant may ask for a code.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        var misses = new List<Notice>();
        turn.Missing += (desk, key) => misses.Add(new Notice(turn, desk, key));

        // The consultant asks for the code.
        var stock = await consultant.GetAsync(DealerFacts.StockCode);

        // The desk has no code and the turn reports the request.
        Assert.Null(stock);
        var miss = Assert.Single(misses);
        Assert.Same(consultant, miss.Desk);
        Assert.Same(DealerFacts.StockCode, miss.Key);
    }

    /// <summary>M4. `Desk.GetAsync` returns an existing withdrawal without calling the loader or raising `Scope.Missing`.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task The_withdrawn_answer_prevents_a_deferred_read()
    {
        // The consultant withdraws an answer before the supervisor asks.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var requests = 0;
        turn.Import(new FactKey<Answer>(nameof(Answer)), _ =>
        {
            requests++;
            return Task.FromResult<Fact<Answer>?>(null);
        });
        var saved = await turn.Desk(Roles.Consultant).PutAsync<Answer>(null);
        var missing = 0;
        turn.Missing += (_, _) => missing++;

        // The supervisor looks for the recorded answer.
        var answer = await turn.Desk(Roles.Supervisor).GetAsync<Answer>();

        // The withdrawal is a real version.
        Assert.NotNull(answer);
        Assert.Equal(saved.Id, answer.Id);
        Assert.Null(answer.Value);
        Assert.Equal(0, requests);
        Assert.Equal(0, missing);
    }

    /// <summary>M5. `Desk.GetAllAsync` omits absent facts without calling loaders or raising `Scope.Missing`.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAllAsync))]
    public async Task A_bulk_read_omits_an_unloaded_stock_code()
    {
        // A message and an unloaded stock code share a desk.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var requests = 0;
        turn.Import(DealerFacts.StockCode, _ =>
        {
            requests++;
            return Task.FromResult<Fact<string>?>(null);
        });
        var message = await turn.Desk(Roles.Customer).PutAsync(new Message("Is the hatchback available?"));
        var missing = 0;
        turn.Missing += (_, _) => missing++;

        // The consultant takes the whole desk.
        var facts = await turn.Desk(Roles.Consultant, typeof(Message), DealerFacts.StockCode).GetAllAsync();

        // Only the message is available.
        Assert.Equal(message.Id, Assert.Single(facts).Id);
        Assert.Equal(0, requests);
        Assert.Equal(0, missing);
    }

    /// <summary>M6. `Scope.GetAsync` and `Scope.GetAllAsync` use memory alone and raise no `Scope.Missing` event.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task Scope_reads_leave_the_stockroom_undisturbed()
    {
        // The stockroom can supply the missing code.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var requests = 0;
        turn.Import(DealerFacts.StockCode, _ =>
        {
            requests++;
            return Task.FromResult<Fact<string>?>(null);
        });
        var missing = 0;
        turn.Missing += (_, _) => missing++;

        // The showroom inspects current stock.
        Assert.Null(await turn.GetAsync(DealerFacts.StockCode));
        Assert.Empty(await turn.GetAllAsync(DealerFacts.StockCode));

        // Neither request ran the loader.
        Assert.Equal(0, requests);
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
        var notices = new List<Notice>();
        foreach (var scope in new[] { root, company, client, turn, otherClient })
        {
            scope.Missing += (desk, key) => notices.Add(new Notice(scope, desk, key));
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

    /// <summary>M8. `Desk.GetAsync` propagates a loader failure unchanged without reporting absence or retrying automatically. A later explicit request can retry.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task An_explicit_request_can_retry_after_a_stockroom_failure()
    {
        // The first request reaches an offline stockroom.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var failure = new IOException("Offline.");
        var requests = 0;
        var missing = 0;
        turn.Missing += (_, _) => missing++;
        var stock = Stock("HATCH");
        turn.Import(DealerFacts.StockCode, _ => ++requests == 1
            ? Task.FromException<Fact<string>?>(failure) : Task.FromResult<Fact<string>?>(stock));
        var desk = turn.Desk(Roles.Consultant, DealerFacts.StockCode);

        // The failure is passed on without manufacturing an empty slot.
        var received = await Assert.ThrowsAsync<IOException>(() => desk.GetAsync(DealerFacts.StockCode));
        Assert.Same(failure, received);
        Assert.Equal(1, requests);
        Assert.Empty(desk.Taken);
        Assert.Equal(0, missing);

        // Only a new request retries the check.
        Assert.Equal(stock.Ref, (await desk.GetAsync(DealerFacts.StockCode))?.Ref);
        Assert.Equal(2, requests);
    }

    /// <summary>M9. `Desk.GetAsync` checks access before loading and rejects a returned version with a different name.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task Access_and_version_name_are_checked_before_publication()
    {
        // The stockroom supplies a remark under the wrong key.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var requests = 0;
        var wrong = Fact<string>.Restore(new FactRef(Guid.NewGuid(), DealerFacts.Remark.Name),
            "Internal note", Roles.Manager, DateTimeOffset.UtcNow, []);
        turn.Import(DealerFacts.StockCode, _ =>
        {
            requests++;
            return Task.FromResult<Fact<string>?>(wrong);
        });

        // The buyer cannot trigger this read. The authorized consultant detects the wrong version.
        var buyer = turn.Desk(Roles.Customer, DealerFacts.Remark);
        await Assert.ThrowsAsync<FocusException>(() => buyer.GetAsync(DealerFacts.StockCode));
        Assert.Equal(0, requests);
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        await Assert.ThrowsAsync<FocusException>(() => consultant.GetAsync(DealerFacts.StockCode));

        // No incorrect version entered memory.
        Assert.Equal(1, requests);
        Assert.Null(await turn.FindAsync(wrong.Id));
        Assert.Empty(consultant.Taken);
    }

    /// <summary>M10. A version written during a deferred import takes precedence over the late result, including when the write is a withdrawal.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task A_late_catalog_response_cannot_overwrite_a_correction_or_withdrawal()
    {
        // The consultant awaits a stock check for each buyer.
        using var services = Dealership.BuildServices();
        foreach (var correction in new string?[] { "SEDAN", null })
        {
            using var run = services.CreateScope();
            var turn = Dealership.OpenTurn(run.ServiceProvider);
            var release = new TaskCompletionSource<Fact<string>?>(TaskCreationOptions.RunContinuationsAsynchronously);
            turn.Import(DealerFacts.StockCode, _ => release.Task);
            var desk = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
            var pending = desk.GetAsync(DealerFacts.StockCode);
            Assert.False(pending.IsCompleted);

            // The manager intervenes before the catalog replies.
            var current = await turn.Desk(Roles.Manager).PutAsync(DealerFacts.StockCode, correction);
            release.SetResult(Stock("HATCH"));

            // The reader and the floor agree on the manager's decision.
            Assert.Equal(current.Ref, (await pending)?.Ref);
            Assert.Equal(current.Ref, (await turn.GetAsync(DealerFacts.StockCode))?.Ref);
            Assert.Equal(current.Ref, Assert.Single(desk.Taken));
        }
    }

    /// <summary>M11. Deferred imports are shared by desks on the same floor and remain independent across clients and service scopes.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task Each_buyer_and_run_loads_its_own_stock_code_once()
    {
        // The same buyer appears in two separate runs alongside another buyer.
        using var services = Dealership.BuildServices();
        using var first = services.CreateScope();
        using var second = services.CreateScope();
        var floors = new[]
        {
            Dealership.OpenClient(first.ServiceProvider),
            Dealership.OpenCompany(first.ServiceProvider).Open(new Client("other")),
            Dealership.OpenClient(second.ServiceProvider),
        };
        var requests = 0;
        foreach (var client in floors)
        {
            client.Import(DealerFacts.StockCode, _ => Task.FromResult<Fact<string>?>(Stock($"Code-{++requests}")));
        }

        // Two desks in different turns ask each buyer's stockroom.
        foreach (var client in floors)
        {
            var consultant = client.Open(new Turn("visit")).Desk(Roles.Consultant, DealerFacts.StockCode);
            var manager = client.Open(new Turn("follow-up")).Desk(Roles.Manager, DealerFacts.StockCode);
            var found = await consultant.GetAsync(DealerFacts.StockCode);
            Assert.NotNull(found);
            Assert.Equal(found.Ref, (await manager.GetAsync(DealerFacts.StockCode))?.Ref);
        }

        // Every client has one independent version.
        Assert.Equal(3, requests);
        var versions = await Task.WhenAll(floors.Select(client => client.GetAsync(DealerFacts.StockCode)));
        Assert.Equal(new[] { "Code-1", "Code-2", "Code-3" }, versions.Select(version => version?.Value));
    }

    /// <summary>M12. Canceling the floor cancels the deferred import and its waiting `Desk.GetAsync` request.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task Canceling_the_turn_stops_the_pending_stock_check()
    {
        // A stock check waits for the turn's cancellation.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        turn.Import(DealerFacts.StockCode, async token =>
        {
            started.SetResult(token);
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return null;
        });
        var desk = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        var pending = desk.GetAsync(DealerFacts.StockCode);
        var token = await started.Task.WaitAsync(deadline.Token);

        // The application cancels the turn.
        turn.Cancel();

        // The stockroom sees the same cancellation as the waiting consultant.
        Assert.True(token.IsCancellationRequested);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(deadline.Token));
        Assert.Empty(desk.Taken);
    }

    private sealed record Notice(Scope Scope, Desk Desk, FactKey Key);

    private static Fact<string> Stock(string code) =>
        Fact<string>.Restore(new FactRef(Guid.NewGuid(), DealerFacts.StockCode.Name), code,
            Roles.Manager, DateTimeOffset.UnixEpoch, [new FactRef(Guid.NewGuid(), nameof(Message))]);
}
