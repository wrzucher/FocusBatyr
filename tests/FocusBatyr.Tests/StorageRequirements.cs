using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class StorageRequirements
{
    /// <summary>S1. Without an `IFactStore`, `Scope.GetAsync` serves facts written in the same run.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task The_current_run_serves_a_saved_answer()
    {
        // This showroom runs without a registered persistence service.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var saved = await turn.Desk(Roles.Consultant).PutAsync(new Answer("A test drive is available."));

        // The turn checks the recorded answer.
        var restored = await turn.GetAsync<Answer>();

        // The answer is already available within the running dealership.
        Assert.Equal(saved.Id, restored?.Id);
        Assert.Equal(saved.Value, restored?.Value);
    }

    /// <summary>
    /// S2. With a registered `IFactStore`, `Desk.PutAsync` sends the fact to `IFactStore.SaveAsync` with its home
    /// `ScopeAddress`. The new fact becomes visible through `Scope.GetAsync` only after the save succeeds.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_fact_becomes_visible_on_its_home_floor_only_after_saving()
    {
        // The company store can delay a website save started at a showroom desk.
        var allowSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new CountingFactStore { BeforeSave = (_, _) => allowSave.Task };
        using var services = store.BuildServices();
        var company = Dealership.OpenCompany(services);
        var showroom = company.Open(new Showroom("main"));

        // The manager posts the website while the store holds the write.
        var pending = showroom.Desk(Roles.Manager).PutAsync(DealerFacts.Website, new Uri("https://dealer.example"));
        var wasWaiting = !pending.IsCompleted;
        var before = await company.GetAsync(DealerFacts.Website);
        allowSave.SetResult();
        var saved = await pending;

        // The save used the company floor and the website became visible afterward.
        Assert.True(wasWaiting);
        Assert.Null(before);
        var write = Assert.Single(store.Saves);
        Assert.Equal("Company:showroom", write.Floor.ToString());
        Assert.Equal(saved.Id, write.Fact.Id);
        Assert.Equal(saved.Value, Assert.IsType<Fact<Uri>>(write.Fact).Value);
        Assert.Equal(saved.Id, (await company.GetAsync(DealerFacts.Website))?.Id);
    }

    /// <summary>S3. When `IFactStore.SaveAsync` fails, `Desk.PutAsync` fails and the unsaved decision does not become visible.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_failed_save_leaves_the_previous_answer_visible()
    {
        // The dealership already has an answer on file.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var desk = turn.Desk(Roles.Consultant);
        var original = await desk.PutAsync(new Answer("Visit the showroom."));
        var failure = new InvalidOperationException("The dealership store is offline.");
        store.BeforeSave = (_, _) => Task.FromException(failure);

        // The consultant attempts to replace the answer while the store is offline.
        var received = await Assert.ThrowsAsync<InvalidOperationException>(
            () => desk.PutAsync(new Answer("Visit the stockroom.")));

        // The failed decision is absent from the current floor and its history.
        Assert.Same(failure, received);
        Assert.Equal(original.Ref, Assert.Single(desk.Written).Ref);
        Assert.Equal(original.Id, (await turn.GetAsync<Answer>())?.Id);
        Assert.Null(await turn.FindAsync(store.Saves.Last().Fact.Id));
    }

    /// <summary>S4. `Scope.Open`, `Scope.GetAsync`, `Scope.GetAllAsync` and `Scope.FindAsync` perform no archive I/O, even for facts saved at the same address in a previous run.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Open))]
    public async Task Opening_and_reading_the_same_address_never_consults_the_archive()
    {
        // The buyer wrote to a previous consultant.
        var store = new CountingFactStore();
        using var previous = store.BuildServices();
        var message = await Dealership.OpenTurn(previous).Desk(Roles.Customer).PutAsync(new Message("Available?"));

        // A fresh run opens the same address.
        using var fresh = store.BuildServices();
        var reopened = Dealership.OpenTurn(fresh);

        // The previous message is outside this run.
        Assert.Null(await reopened.GetAsync<Message>());
        Assert.Empty(await reopened.GetAllAsync<Message>());
        Assert.Null(await reopened.FindAsync(message.Id));
        Assert.Empty(store.Reads);
        Assert.Single(store.Saves);
    }

    /// <summary>S5. `Fact&lt;T&gt;.Restore` and `Scope.Import` preserve the ID, name, value, author, timestamp and ordered direct references without reading or writing the archive.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Import))]
    public async Task A_fresh_scope_restores_metadata_and_original_input_references()
    {
        // The consultant answers a buyer's message using a company promotion.
        var store = new CountingFactStore();
        using var previous = store.BuildServices();
        var company = Dealership.OpenCompany(previous);
        var promotion = await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free delivery"));
        var turn = company.Open(new Client("buyer:/returning")).Open(new Turn("first"));
        var message = await turn.Desk(Roles.Customer).PutAsync(new Message("Can you deliver the car?"));
        var consultant = turn.Desk(Roles.Consultant, typeof(Message), typeof(CompanyPromotion));
        await consultant.GetAsync<Message>();
        await consultant.GetAsync<CompanyPromotion>();
        var saved = await consultant.PutAsync(new Answer("Delivery is included."));

        // A fresh dealership opens the same address and reads the answer.
        using var fresh = store.BuildServices();
        var reopened = Dealership.OpenCompany(fresh).Open(new Client("buyer:/returning")).Open(new Turn("first"));
        var priorWrites = store.Saves.Count;
        reopened.Import(Fact<Answer>.Restore(saved.Ref, saved.Value, saved.Author, saved.CreatedAt, saved.BasedOn));
        var restored = await reopened.GetAsync<Answer>();

        // The answer and the references to the original facts are preserved.
        Assert.NotNull(restored);
        Assert.Equal(saved.Id, restored.Id);
        Assert.Equal(saved.Name, restored.Name);
        Assert.Equal(saved.Value, restored.Value);
        Assert.Equal(saved.Author, restored.Author);
        Assert.Equal(saved.CreatedAt, restored.CreatedAt);
        Assert.Equal(new[] { message.Ref, promotion.Ref }, restored.BasedOn);
        Assert.Equal(priorWrites, store.Saves.Count);
        Assert.Null(await reopened.FindAsync(message.Id));
        Assert.Empty(store.Reads);
    }

    /// <summary>S6. `IFactStore.FindManyAsync` returns one result per requested reference in order, including duplicates, unavailable versions and different value types. The lookup does not import facts.</summary>
    [FactAttribute]
    [Requirement<IFactStore>(nameof(IFactStore.FindManyAsync))]
    public async Task A_single_archive_request_preserves_duplicates_misses_and_withdrawals()
    {
        // Another run recorded a note, a reply and its withdrawal.
        var store = new CountingFactStore();
        using var previous = store.BuildServices();
        var turn = Dealership.OpenTurn(previous);
        var note = await turn.Desk(Roles.Manager).PutAsync(DealerFacts.Remark, "Monday pickup");
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.Remark);
        await consultant.GetAsync(DealerFacts.Remark);
        var old = await consultant.PutAsync(new Answer("Monday pickup."));
        var withdrawal = await consultant.PutAsync<Answer>(null);
        using var fresh = store.BuildServices();
        var root = fresh.GetRequiredService<Scope>();
        var archive = fresh.GetRequiredService<IFactStore>();

        // An auditor asks for a mixed batch including an incorrect name and an empty slot.
        FactRef[] requested = [old.Ref, new(Guid.NewGuid(), old.Name), note.Ref, old.Ref,
            new(Guid.Empty, old.Name), withdrawal.Ref, new(old.Id, note.Name)];
        var results = await archive.FindManyAsync(requested, TestContext.Current.CancellationToken);

        // Every position is accounted for without adding the facts to the current run.
        Assert.Equal(requested, Assert.Single(store.Reads));
        Assert.Equal(requested, results.Select(item => item.Requested));
        var reply = Assert.IsType<Fact<Answer>>(results[0].Found);
        Assert.Equal(old.Value, reply.Value);
        Assert.Equal(note.Ref, Assert.Single(reply.BasedOn));
        Assert.Null(results[1].Found);
        Assert.Equal(note.Value, Assert.IsType<Fact<string>>(results[2].Found).Value);
        Assert.Equal(old.Ref, results[3].Found?.Ref);
        Assert.Null(results[4].Found);
        Assert.Null(Assert.IsType<Fact<Answer>>(results[5].Found).Value);
        Assert.Null(results[6].Found);
        Assert.Null(await root.FindAsync(old.Id));
        Assert.Single(store.Reads);
    }

    /// <summary>S7. `IFactStore.SaveAsync` preserves named empty slots alongside real version references after those slots are filled.</summary>
    [FactAttribute]
    [Requirement<IFactStore>(nameof(IFactStore.SaveAsync))]
    public async Task A_saved_empty_slot_stays_in_the_archive_after_a_promotion_arrives()
    {
        // The consultant answers a buyer before the company has a promotion.
        var store = new CountingFactStore();
        using var previous = store.BuildServices();
        var company = Dealership.OpenCompany(previous);
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        var message = await turn.Desk(Roles.Customer).PutAsync(new Message("Is there a delivery offer?"));
        var consultant = turn.Desk(Roles.Consultant, typeof(Message), typeof(CompanyPromotion));
        await consultant.GetAllAsync();
        var saved = await consultant.PutAsync(new Answer("There is no delivery offer yet."));
        await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free delivery"));

        // The stored input list preserves both the buyer's message and the empty promotion slot.
        var snapshot = Assert.Single(store.Saves, write => write.Fact.Id == saved.Id).Fact;
        Assert.Contains(message.Ref, snapshot.BasedOn);
        Assert.Contains(new FactRef(Guid.Empty, nameof(CompanyPromotion)), snapshot.BasedOn);
        Assert.Empty(store.Reads);
    }

    /// <summary>
    /// S8. After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Desk` creates a new desk for the same
    /// specialist with no reads inherited from the previous desk.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Desk))]
    public async Task A_reopened_desk_does_not_inherit_the_previous_specialists_reads()
    {
        // A consultant takes a message and writes an answer before restarting.
        var store = new CountingFactStore();
        using var previous = store.BuildServices();
        var turn = Dealership.OpenTurn(previous);
        await turn.Desk(Roles.Customer).PutAsync(new Message("Can I book a test drive?"));
        var desk = turn.Desk(Roles.Consultant);
        await desk.GetAsync<Message>();
        var original = await desk.PutAsync(new Answer("Yes, the car is available."));
        Assert.Single(original.BasedOn);

        // The same specialist records a new decision at a fresh desk before reading anything.
        using var fresh = store.BuildServices();
        var reopened = Dealership.OpenTurn(fresh);
        var replacement = await reopened.Desk(Roles.Consultant).PutAsync(new Answer("Please choose a time."));

        // The new answer has no inputs left over from the old desk.
        Assert.Empty(replacement.BasedOn);
    }

    /// <summary>
    /// S9. After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Token` starts active even if the previous
    /// process canceled that floor.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Token))]
    public async Task A_fresh_scope_does_not_inherit_prior_cancellation()
    {
        // The showroom saves an answer and then cancels that turn.
        var store = new CountingFactStore();
        using var previous = store.BuildServices();
        var turn = Dealership.OpenTurn(previous);
        var answer = await turn.Desk(Roles.Consultant).PutAsync(new Answer("The red car is on display."));
        turn.Cancel();
        Assert.True(turn.Token.IsCancellationRequested);

        // The restarted dealership opens and reads the same turn.
        using var fresh = store.BuildServices();
        var reopened = Dealership.OpenTurn(fresh);
        reopened.Import(answer);
        var restored = await reopened.GetAsync<Answer>();

        // The answer survives the restart and the new turn has its own active token.
        Assert.Equal(answer.Id, restored?.Id);
        Assert.False(reopened.Token.IsCancellationRequested);
    }

    /// <summary>
    /// S10. After a fresh root scope reopens a saved `ScopeAddress`, `Scope.Desk` uses the descriptions in the fresh
    /// scope chain. Overrides made with `Scope.Declare` in the previous process must be supplied again to take
    /// effect.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Desk))]
    public async Task A_reopened_scope_uses_fresh_descriptions_for_its_desks()
    {
        // In the previous turn the supervisor could see the company's promotion by override.
        var store = new CountingFactStore();
        using var previous = store.BuildServices();
        var company = Dealership.OpenCompany(previous);
        var promotion = await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free delivery"));
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        turn.Declare(nameof(CompanyPromotion), seenBy: [Roles.Supervisor]);
        var supervisor = turn.Desk(Roles.Supervisor);
        Assert.Equal(promotion.Id, (await supervisor.GetAsync<CompanyPromotion>())?.Id);
        await supervisor.PutAsync(new Review("Mention the offer if asked."));

        // The restarted dealership opens the turn with no override.
        using var fresh = store.BuildServices();
        Dealership.OpenCompany(fresh).Import(promotion);
        var reopened = Dealership.OpenTurn(fresh);
        var consultantPromotion = await reopened.Desk(Roles.Consultant).GetAsync<CompanyPromotion>();

        // The advertised audience applies until the override is supplied again.
        Assert.Equal(promotion.Id, consultantPromotion?.Id);
        await Assert.ThrowsAsync<FocusException>(() => reopened.Desk(Roles.Supervisor).GetAsync<CompanyPromotion>());
        reopened.Declare(nameof(CompanyPromotion), seenBy: [Roles.Supervisor]);
        Assert.Equal(promotion.Id, (await reopened.Desk(Roles.Supervisor).GetAsync<CompanyPromotion>())?.Id);
    }

    /// <summary>S11. `AddFocusBatyr` shares one root within a service scope. Two service scopes using the same archive and address have independent working memory.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_service_scope_owns_its_root_and_all_working_memory()
    {
        // Two runs use the same application and the same archive.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        using var first = services.CreateScope();
        using var second = services.CreateScope();
        var firstTurn = Dealership.OpenTurn(first.ServiceProvider);
        var secondTurn = Dealership.OpenTurn(second.ServiceProvider);

        // Each consultant writes to the same address.
        var initial = await firstTurn.Desk(Roles.Consultant).PutAsync(new Answer("Visit after noon."));
        Assert.Null(await secondTurn.GetAsync<Answer>());
        var revised = await secondTurn.Desk(Roles.Consultant).PutAsync(new Answer("Visit after three."));

        // Each run has exactly its own version.
        Assert.Same(firstTurn, Dealership.OpenTurn(first.ServiceProvider));
        Assert.NotSame(firstTurn, secondTurn);
        Assert.Equal(initial.Id, (await firstTurn.GetAsync<Answer>())?.Id);
        Assert.Equal(revised.Id, (await secondTurn.GetAsync<Answer>())?.Id);
        Assert.Null(await firstTurn.FindAsync(revised.Id));
        Assert.Null(await secondTurn.FindAsync(initial.Id));
        Assert.Equal(2, store.Saves.Count);
        Assert.Empty(store.Reads);
    }

    /// <summary>S12. `Desk.GetAsync` takes a summary with 10,000 references without loading its inputs. A diagnostic lookup of 20 selected references uses one archive request.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task Reading_a_large_summary_does_not_expand_its_references()
    {
        // The buyer's summary points to ten thousand previous messages.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var sources = Enumerable.Range(0, 10000).Select(_ => new FactRef(Guid.NewGuid(), nameof(Message))).ToArray();
        var summary = Fact<Answer>.Restore(new FactRef(Guid.NewGuid(), nameof(Answer)),
            new Answer("Delivery requested."), Roles.Consultant, DateTimeOffset.UnixEpoch, sources);
        turn.Import(summary);

        // The supervisor takes just the summary.
        var desk = turn.Desk(Roles.Supervisor);
        var read = await desk.GetAsync<Answer>();
        Assert.NotNull(read);
        Assert.Equal(sources, read.BasedOn);
        Assert.Equal(summary.Ref, Assert.Single(desk.Taken));
        Assert.Empty(store.Reads);

        // The auditor requests only twenty original versions in a single batch.
        var selected = read.BasedOn.Take(20).ToArray();
        var archive = services.GetRequiredService<IFactStore>();
        var results = await archive.FindManyAsync(selected, TestContext.Current.CancellationToken);
        Assert.Equal(selected, results.Select(item => item.Requested));
        Assert.Equal(selected, Assert.Single(store.Reads));
    }

    /// <summary>S13. `Desk.GetAllAsync` reads only visible facts from memory, without consulting the archive.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAllAsync))]
    public async Task The_consultant_reads_visible_facts_without_querying_the_archive()
    {
        // The buyer has 30 turns and the consultant's final desk shows messages and the company promotion.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var last = await RecordConversation(services);

        // The consultant reads its whole desk at the end of the conversation.
        var desk = last.Desk(Roles.Consultant, typeof(Message), typeof(CompanyPromotion));
        var facts = await desk.GetAllAsync();

        // All thirty messages and the promotion are present without the answers.
        Assert.Equal(31, facts.Count);
        Assert.DoesNotContain(facts, fact => fact.Name == nameof(Answer));
        Assert.Empty(store.Reads);
    }

    private static async Task<Scope> RecordConversation(IServiceProvider services)
    {
        var company = Dealership.OpenCompany(services);
        await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free delivery"));
        var client = company.Open(new Client("buyer"));
        var turn = client.Open(new Turn("visit-1"));
        for (var visit = 1; visit <= 30; visit++)
        {
            turn = client.Open(new Turn($"visit-{visit}"));
            await turn.Desk(Roles.Customer).PutAsync(new Message($"Question for turn {visit}."));
            await turn.Desk(Roles.Consultant).PutAsync(new Answer($"Reply for turn {visit}."));
        }

        return turn;
    }
}
