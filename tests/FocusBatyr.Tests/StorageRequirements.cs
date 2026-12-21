using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class StorageRequirements
{
    /// <summary>
    /// S1. With no registered `IFactStore`, a scope resolved after `AddFocusBatyr` serves facts written in the
    /// running process through `Scope.GetAsync`.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task The_default_in_memory_store_serves_a_saved_answer()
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
        Assert.Equal(original.Id, (await turn.GetAsync<Answer>())?.Id);
        Assert.Null(await turn.FindAsync(store.Saves.Last().Fact.Id));
    }

    /// <summary>
    /// S4. `Scope.Open` performs no store I/O. `Scope.GetAsync` asks `IFactStore.LatestAsync` for the requested name
    /// at the opened `ScopeAddress`.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Open))]
    public async Task Opening_a_floor_performs_no_io_and_a_read_asks_for_one_name()
    {
        // The dealership has an answer on file.
        var store = new CountingFactStore();
        using var previous = store.BuildServices();
        var saved = await Dealership.OpenTurn(previous).Desk(Roles.Consultant).PutAsync(new Answer("Come after noon."));
        var address = Assert.Single(store.Saves).Floor;

        // The restarted dealership opens the turn and then asks for its answer.
        using var fresh = store.BuildServices();
        var reopened = Dealership.OpenTurn(fresh);
        Assert.Empty(store.Reads);
        Assert.Empty(store.Finds);
        var restored = await reopened.GetAsync<Answer>();

        // The store receives the answer name and the opened address.
        Assert.Equal(saved.Id, restored?.Id);
        Assert.Equal((address, nameof(Answer), false), Assert.Single(store.Reads));
    }

    /// <summary>
    /// S5. After a fresh root scope opens the same `ScopeAddress` in the same store, `Scope.GetAsync` restores the
    /// stored fact's ID, name, value, author, creation time, and references to its original inputs by ID and name.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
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
        var restored = await reopened.GetAsync<Answer>();

        // The answer and the references to the original facts are preserved.
        Assert.NotNull(restored);
        Assert.Equal(saved.Id, restored.Id);
        Assert.Equal(saved.Name, restored.Name);
        Assert.Equal(saved.Value, restored.Value);
        Assert.Equal(saved.Author, restored.Author);
        Assert.Equal(saved.CreatedAt, restored.CreatedAt);
        Assert.Equal(new[] { (message.Id, message.Name), (promotion.Id, promotion.Name) },
            restored.BasedOn.Select(input => (input.Id, input.Name)));
    }

    /// <summary>
    /// S6. `Scope.FindAsync` uses `IFactStore.FindAsync` to recover a historical fact by ID without opening its
    /// original floor.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.FindAsync))]
    public async Task A_fresh_root_finds_an_old_answer_without_opening_its_floor()
    {
        // The consultant first answers using a delivery note, then replaces the answer.
        var store = new CountingFactStore();
        using var previous = store.BuildServices();
        var turn = Dealership.OpenTurn(previous);
        var note = await turn.Desk(Roles.Manager).PutAsync(DealerFacts.Remark, "Monday pickup");
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.Remark);
        await consultant.GetAsync(DealerFacts.Remark);
        var old = await consultant.PutAsync(new Answer("Pick up the car on Monday."));
        await consultant.PutAsync(new Answer("Pick up the car on Tuesday."));

        // The restarted dealership looks up the old answer without opening the turn.
        using var fresh = store.BuildServices();
        var restored = await fresh.GetRequiredService<Scope>().FindAsync(old.Id);

        // The store supplied the historical answer and the original note.
        Assert.NotNull(restored);
        Assert.Equal(old.Id, restored.Id);
        Assert.Equal(old.Value, restored.Value);
        Assert.Equal(note.Id, Assert.Single(restored.BasedOn).Id);
        Assert.Contains(old.Id, store.Finds);
        Assert.Contains(note.Id, store.Finds);
    }

    /// <summary>
    /// S7. After reopening the same `ScopeAddress` from persistent storage, `Scope.IsOutdatedAsync` still reports a
    /// decision as outdated when a previously empty input now has a fact. The saved `StoredFact.BasedOn` preserves
    /// that empty slot alongside references to actual facts.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.IsOutdatedAsync))]
    public async Task A_saved_empty_slot_still_makes_the_answer_outdated_after_restart()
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

        // The restarted dealership restores the answer and checks its currency.
        using var fresh = store.BuildServices();
        var reopened = Dealership.OpenTurn(fresh);
        var restored = await reopened.GetAsync<Answer>();
        Assert.NotNull(restored);
        var outdated = await reopened.IsOutdatedAsync(restored);

        // The stored input list preserves both the buyer's message and the empty promotion slot.
        var snapshot = Assert.Single(store.Saves, write => write.Fact.Id == saved.Id).Fact;
        Assert.Contains((message.Id, message.Name), snapshot.BasedOn);
        Assert.Contains((Guid.Empty, nameof(CompanyPromotion)), snapshot.BasedOn);
        Assert.True(outdated);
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
        var reopened = Dealership.OpenTurn(fresh);
        var consultantPromotion = await reopened.Desk(Roles.Consultant).GetAsync<CompanyPromotion>();

        // The advertised audience applies until the override is supplied again.
        Assert.Equal(promotion.Id, consultantPromotion?.Id);
        await Assert.ThrowsAsync<FocusException>(() => reopened.Desk(Roles.Supervisor).GetAsync<CompanyPromotion>());
        reopened.Declare(nameof(CompanyPromotion), seenBy: [Roles.Supervisor]);
        Assert.Equal(promotion.Id, (await reopened.Desk(Roles.Supervisor).GetAsync<CompanyPromotion>())?.Id);
    }

    /// <summary>
    /// S11. Two roots sharing one store read each other's completed writes through `Scope.GetAsync` on the same
    /// `ScopeAddress`, even when both scopes are already open.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task Already_open_scopes_read_new_writes_from_another_root()
    {
        // Two dealership processes have opened the same buyer turn on one store.
        var store = new CountingFactStore();
        using var first = store.BuildServices();
        using var second = store.BuildServices();
        var firstTurn = Dealership.OpenTurn(first);
        var secondTurn = Dealership.OpenTurn(second);
        Assert.Null(await firstTurn.GetAsync<Answer>());
        Assert.Null(await secondTurn.GetAsync<Answer>());

        // Each process posts an answer and the other immediately reads it.
        var initial = await firstTurn.Desk(Roles.Consultant).PutAsync(new Answer("Visit after noon."));
        var seenBySecond = await secondTurn.GetAsync<Answer>();
        var revised = await secondTurn.Desk(Roles.Consultant).PutAsync(new Answer("Visit after three."));
        var seenByFirst = await firstTurn.GetAsync<Answer>();

        // Both readers used their already-open turns.
        Assert.Equal(initial.Id, seenBySecond?.Id);
        Assert.Equal(revised.Id, seenByFirst?.Id);
    }

    /// <summary>S12. `Desk.GetAsync` issues name queries only for the requested fact, even if the floor holds many messages.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task A_single_answer_read_does_not_query_the_thirty_messages()
    {
        // There are 30 buyer messages and answers on file.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var last = await RecordConversation(services);
        store.Reads.Clear();
        store.Finds.Clear();

        // The consultant asks for the answer even though messages are also visible.
        var desk = last.Desk(Roles.Consultant, typeof(Answer), typeof(Message));
        var answer = await desk.GetAsync<Answer>();

        // The store receives a single latest-answer query.
        Assert.Equal("Reply for turn 30.", answer?.Value?.Text);
        var query = Assert.Single(store.Reads);
        Assert.Equal(nameof(Answer), query.Name);
        Assert.False(query.All);
        Assert.Empty(store.Finds);
    }

    /// <summary>S13. `Desk.GetAllAsync` issues name queries only for the names visible on the desk.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAllAsync))]
    public async Task The_consultants_bulk_read_queries_only_its_visible_names()
    {
        // The buyer has 30 turns and the consultant's final desk shows messages and the company promotion.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var last = await RecordConversation(services);
        store.Reads.Clear();
        store.Finds.Clear();

        // The consultant reads its whole desk at the end of the conversation.
        var desk = last.Desk(Roles.Consultant, typeof(Message), typeof(CompanyPromotion));
        var facts = await desk.GetAllAsync();

        // The store gets four message lookups and three promotion lookups.
        Assert.Equal(31, facts.Count);
        Assert.Equal(4, store.Reads.Count(query => query.All && query.Name == nameof(Message)));
        Assert.Equal(3, store.Reads.Count(query => !query.All && query.Name == nameof(CompanyPromotion)));
        Assert.Equal(7, store.Reads.Count);
        Assert.Empty(store.Finds);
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
