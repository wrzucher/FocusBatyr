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
    /// S2. With a registered `IFactStore`, `Desk.PutAsync` sends the fact to `IFactStore.SaveAsync` for its home
    /// floor. The new fact becomes visible through `Scope.GetAsync` only after the save succeeds.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_fact_becomes_visible_on_its_home_floor_only_after_saving()
    {
        // The company store can delay a website save started at a showroom desk.
        var allowSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new DealershipStore { BeforeSave = (_, _) => allowSave.Task };
        using var services = BuildServices(store);
        var company = Dealership.OpenCompany(services);
        var showroom = company.Open(new Showroom("main"));
        await company.GetAsync<Company>();
        var homePath = store.Loads[^1];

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
        Assert.Equal(homePath, write.Floor);
        Assert.Equal(saved.Id, write.Fact.Id);
        Assert.Equal(saved.Id, (await company.GetAsync(DealerFacts.Website))?.Id);
    }

    /// <summary>S3. When `IFactStore.SaveAsync` fails, `Desk.PutAsync` fails and the unsaved decision does not become visible.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_failed_save_leaves_the_previous_answer_visible()
    {
        // The dealership already has an answer on file.
        var store = new DealershipStore();
        using var services = BuildServices(store);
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
        Assert.Null(await turn.FindAsync(store.Saves[^1].Fact.Id));
    }

    /// <summary>
    /// S4. `Scope.Open` does not call `IFactStore.LoadAsync`. The first `Scope.GetAsync` read loads the opened
    /// floor's saved facts.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Open))]
    public async Task A_floor_and_its_ancestors_load_at_the_first_read()
    {
        // The dealership previously saved an answer in the first turn.
        var store = new DealershipStore();
        using var previous = BuildServices(store);
        var saved = await Dealership.OpenTurn(previous).Desk(Roles.Consultant).PutAsync(new Answer("Come after noon."));
        var previousLoads = store.Loads.ToArray();
        Assert.Equal(4, previousLoads.Length);
        store.Loads.Clear();

        // Opening a fresh turn path does no I/O. Reading that turn starts the loads.
        using var fresh = BuildServices(store);
        var reopened = Dealership.OpenTurn(fresh);
        Assert.Empty(store.Loads);
        var restored = await reopened.GetAsync<Answer>();
        await reopened.GetAsync<Answer>();

        // The root and all three floors were loaded once in order.
        Assert.Equal(saved.Id, restored?.Id);
        Assert.Equal(previousLoads, store.Loads);
    }

    /// <summary>
    /// S5. After a fresh root scope opens the same floor path in the same store, `Scope.GetAsync` restores the stored
    /// fact's ID, name, value, author, creation time, and references to its original inputs by ID and name.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_fresh_scope_restores_metadata_and_original_input_references()
    {
        // The consultant bases an answer on the client's identity and a company promotion.
        var store = new DealershipStore();
        using var previous = BuildServices(store);
        var company = Dealership.OpenCompany(previous);
        var promotion = await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free delivery"));
        var turn = company.Open(new Client("buyer:/returning")).Open(new Turn("first"));
        var consultant = turn.Desk(Roles.Consultant, typeof(Client), typeof(CompanyPromotion));
        var client = await consultant.GetAsync<Client>();
        Assert.NotNull(client);
        await consultant.GetAsync<CompanyPromotion>();
        var saved = await consultant.PutAsync(new Answer("Delivery is included."));

        // A fresh dealership opens the same path and retrieves the answer.
        using var fresh = BuildServices(store);
        var reopened = Dealership.OpenCompany(fresh).Open(new Client("buyer:/returning")).Open(new Turn("first"));
        var restored = await reopened.GetAsync<Answer>();
        var restoredClient = await reopened.GetAsync<Client>();

        // The answer and its inputs have the same identities as before the restart.
        Assert.NotNull(restored);
        Assert.Equal(saved.Id, restored.Id);
        Assert.Equal(saved.Name, restored.Name);
        Assert.Equal(saved.Value, restored.Value);
        Assert.Equal(saved.Author, restored.Author);
        Assert.Equal(saved.CreatedAt, restored.CreatedAt);
        Assert.Equal(new[] { (client.Id, client.Name), (promotion.Id, promotion.Name) },
            restored.BasedOn.Select(input => (input.Id, input.Name)));
        Assert.Equal(client.Id, restoredClient?.Id);
    }

    /// <summary>
    /// S6. `Scope.FindAsync` uses `IFactStore.FindAsync` to recover a historical fact by ID when the fact has not
    /// been loaded into the current process's scopes.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.FindAsync))]
    public async Task A_fresh_root_finds_an_old_answer_and_its_unopened_floor_input()
    {
        // The consultant writes an answer based on the turn identity, then replaces it.
        var store = new DealershipStore();
        using var previous = BuildServices(store);
        var turn = Dealership.OpenTurn(previous);
        var consultant = turn.Desk(Roles.Consultant, typeof(Turn));
        var turnFact = await consultant.GetAsync<Turn>();
        Assert.NotNull(turnFact);
        var old = await consultant.PutAsync(new Answer("Pick up the car on Monday."));
        await consultant.PutAsync(new Answer("Pick up the car on Tuesday."));

        // The restarted dealership looks up the old answer without opening the turn.
        using var fresh = BuildServices(store);
        var restored = await fresh.GetRequiredService<Scope>().FindAsync(old.Id);

        // The store supplied the historical answer and its original turn input.
        Assert.NotNull(restored);
        Assert.Equal(old.Id, restored.Id);
        Assert.Equal(old.Value, restored.Value);
        Assert.Equal(turnFact.Id, Assert.Single(restored.BasedOn).Id);
        Assert.Contains(old.Id, store.Finds);
        Assert.Contains(turnFact.Id, store.Finds);
    }

    /// <summary>
    /// S7. After reopening the same floor path from persistent storage, `Scope.IsOutdatedAsync` still reports a
    /// decision as outdated when a previously empty input now has a fact. The saved `StoredFact.BasedOn` preserves
    /// that empty slot alongside references to actual facts.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.IsOutdatedAsync))]
    public async Task A_saved_empty_slot_still_makes_the_answer_outdated_after_restart()
    {
        // The consultant answers a buyer before the company has a promotion.
        var store = new DealershipStore();
        using var previous = BuildServices(store);
        var company = Dealership.OpenCompany(previous);
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        var message = await turn.Desk(Roles.Customer).PutAsync(new Message("Is there a delivery offer?"));
        var consultant = turn.Desk(Roles.Consultant, typeof(Message), typeof(CompanyPromotion));
        await consultant.GetAllAsync();
        var saved = await consultant.PutAsync(new Answer("There is no delivery offer yet."));
        await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free delivery"));

        // The restarted dealership restores the answer and checks its currency.
        using var fresh = BuildServices(store);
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
    /// S8. After a fresh root scope reopens a saved floor path, `Scope.Desk` creates a new desk for the same
    /// specialist with no reads inherited from the previous desk.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Desk))]
    public async Task A_reopened_desk_does_not_inherit_the_previous_specialists_reads()
    {
        // A consultant takes a message and writes an answer before restarting.
        var store = new DealershipStore();
        using var previous = BuildServices(store);
        var turn = Dealership.OpenTurn(previous);
        await turn.Desk(Roles.Customer).PutAsync(new Message("Can I book a test drive?"));
        var desk = turn.Desk(Roles.Consultant);
        await desk.GetAsync<Message>();
        var original = await desk.PutAsync(new Answer("Yes, the car is available."));
        Assert.Single(original.BasedOn);

        // The same specialist records a new decision at a fresh desk before reading anything.
        using var fresh = BuildServices(store);
        var reopened = Dealership.OpenTurn(fresh);
        var replacement = await reopened.Desk(Roles.Consultant).PutAsync(new Answer("Please choose a time."));

        // The new answer has no inputs left over from the old desk.
        Assert.Empty(replacement.BasedOn);
    }

    /// <summary>
    /// S9. After a fresh root scope reopens a saved floor path, `Scope.Token` starts active even if the previous
    /// process canceled that floor.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Token))]
    public async Task A_fresh_scope_does_not_inherit_prior_cancellation()
    {
        // The showroom saves an answer and then cancels that turn.
        var store = new DealershipStore();
        using var previous = BuildServices(store);
        var turn = Dealership.OpenTurn(previous);
        var answer = await turn.Desk(Roles.Consultant).PutAsync(new Answer("The red car is on display."));
        turn.Cancel();
        Assert.True(turn.Token.IsCancellationRequested);

        // The restarted dealership opens and reads the same turn.
        using var fresh = BuildServices(store);
        var reopened = Dealership.OpenTurn(fresh);
        var restored = await reopened.GetAsync<Answer>();

        // The answer survives the restart and the new turn has its own active token.
        Assert.Equal(answer.Id, restored?.Id);
        Assert.False(reopened.Token.IsCancellationRequested);
    }

    /// <summary>
    /// S10. After a fresh root scope reopens a saved floor path, `Scope.Desk` uses the descriptions in the fresh
    /// scope chain. Overrides made with `Scope.Declare` in the previous process must be supplied again to take
    /// effect.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Desk))]
    public async Task A_reopened_scope_uses_fresh_descriptions_for_its_desks()
    {
        // In the previous turn the supervisor could see the company's promotion by override.
        var store = new DealershipStore();
        using var previous = BuildServices(store);
        var company = Dealership.OpenCompany(previous);
        var promotion = await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free delivery"));
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        turn.Declare(nameof(CompanyPromotion), seenBy: [Roles.Supervisor]);
        var supervisor = turn.Desk(Roles.Supervisor);
        Assert.Equal(promotion.Id, (await supervisor.GetAsync<CompanyPromotion>())?.Id);
        await supervisor.PutAsync(new Review("Mention the offer if asked."));

        // The restarted dealership opens the turn with no override.
        using var fresh = BuildServices(store);
        var reopened = Dealership.OpenTurn(fresh);
        var consultantPromotion = await reopened.Desk(Roles.Consultant).GetAsync<CompanyPromotion>();

        // The advertised audience applies until the override is supplied again.
        Assert.Equal(promotion.Id, consultantPromotion?.Id);
        await Assert.ThrowsAsync<FocusException>(() => reopened.Desk(Roles.Supervisor).GetAsync<CompanyPromotion>());
        reopened.Declare(nameof(CompanyPromotion), seenBy: [Roles.Supervisor]);
        Assert.Equal(promotion.Id, (await reopened.Desk(Roles.Supervisor).GetAsync<CompanyPromotion>())?.Id);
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
        private readonly Dictionary<string, List<StoredFact>> floors = new(StringComparer.Ordinal);
        private readonly Dictionary<Guid, StoredFact> facts = [];

        internal List<(string Floor, StoredFact Fact)> Saves { get; } = [];

        internal List<string> Loads { get; } = [];

        internal List<Guid> Finds { get; } = [];

        internal Func<StoredFact, CancellationToken, Task>? BeforeSave { get; set; }

        public async Task SaveAsync(string floor, StoredFact fact, CancellationToken ct)
        {
            Saves.Add((floor, fact));
            if (BeforeSave is { } beforeSave)
            {
                await beforeSave(fact, ct);
            }

            if (!floors.TryGetValue(floor, out var versions))
            {
                versions = [];
                floors.Add(floor, versions);
            }

            facts.Add(fact.Id, fact);
            versions.Add(fact);
        }

        public Task<IReadOnlyList<StoredFact>> LoadAsync(string floor, CancellationToken ct)
        {
            Loads.Add(floor);
            IReadOnlyList<StoredFact> versions = floors.GetValueOrDefault(floor)?.ToArray() ?? [];
            return Task.FromResult(versions);
        }

        public Task<StoredFact?> FindAsync(Guid id, CancellationToken ct)
        {
            Finds.Add(id);
            return Task.FromResult(facts.GetValueOrDefault(id));
        }
    }
}
