using ControlBatyr.Requirements;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class UnseenRequirements
{
    /// <summary>O5. `Scope.UnseenAsync` returns the replacement of a single current input with its own direct inputs restored.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.UnseenAsync))]
    public async Task A_replacement_keeps_its_direct_inputs_in_the_unseen_list()
    {
        // The supervisor reviewed the consultant's original answer.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        await turn.Desk(Roles.Consultant).PutAsync(new Answer("Visit in the morning."));
        var supervisor = turn.Desk(Roles.Supervisor);
        await supervisor.GetAsync<Answer>();
        var review = await supervisor.PutAsync(new Review("Send this reply."));

        // A buyer message leads the consultant to revise the answer.
        var message = await turn.Desk(Roles.Customer).PutAsync(new Message("I can come at three."));
        var consultant = turn.Desk(Roles.Consultant, typeof(Message));
        await consultant.GetAsync<Message>();
        var replacement = await consultant.PutAsync(new Answer("Visit at three."));

        // The supervisor sees the new answer and the message it used.
        var change = Assert.Single(await turn.UnseenAsync(review));
        Assert.Equal(replacement.Id, change.Id);
        Assert.Equal(replacement.Value, change.Value);
        Assert.Equal(message.Id, Assert.Single(change.BasedOn).Id);
    }

    /// <summary>O6. `Scope.UnseenAsync` returns a fact from another author that fills a recorded empty slot.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.UnseenAsync))]
    public async Task The_unseen_list_includes_the_promotion_that_filled_an_empty_slot()
    {
        // The consultant answered before a company promotion was on the desk.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        var consultant = turn.Desk(Roles.Consultant, typeof(CompanyPromotion));
        Assert.Null(await consultant.GetAsync<CompanyPromotion>());
        var answer = await consultant.PutAsync(new Answer("There is no delivery offer."));

        // The manager posts an offer.
        var promotion = await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free delivery"));

        // The new offer filled the empty slot.
        Assert.Equal(promotion.Id, Assert.Single(await turn.UnseenAsync(answer)).Id);
    }

    /// <summary>O7. `Scope.UnseenAsync` returns the current null-valued fact when another author withdraws a direct input.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.UnseenAsync))]
    public async Task A_withdrawn_promotion_is_reported_as_a_null_valued_fact()
    {
        // The consultant relied on the current delivery offer.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var manager = company.Desk(Roles.Manager);
        await manager.PutAsync(new CompanyPromotion("Free delivery"));
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        var consultant = turn.Desk(Roles.Consultant, typeof(CompanyPromotion));
        await consultant.GetAsync<CompanyPromotion>();
        var answer = await consultant.PutAsync(new Answer("Delivery is included."));

        // The manager withdraws the offer.
        var withdrawal = await manager.PutAsync<CompanyPromotion>(null);

        // The supervisor can identify the withdrawal by its own ID.
        var change = Assert.Single(await turn.UnseenAsync(answer));
        Assert.Equal(withdrawal.Id, change.Id);
        Assert.Equal(nameof(CompanyPromotion), change.Name);
        Assert.Null(change.Value);
    }

    /// <summary>
    /// O8. `Scope.UnseenAsync` returns an empty list for a current decision, and `Scope.IsOutdatedAsync` returns
    /// false for it.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.UnseenAsync))]
    public async Task A_current_answer_has_no_unseen_inputs()
    {
        // The consultant answered using a sales note.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        await turn.Desk(Roles.Manager).PutAsync(DealerFacts.Remark, "The car is on display.");
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.Remark);
        await consultant.GetAsync(DealerFacts.Remark);
        var answer = await consultant.PutAsync(new Answer("The car is on display."));

        // The stockroom adds a code outside the consultant's inputs.
        await turn.Desk(Roles.Manager).PutAsync(DealerFacts.StockCode, "HATCH-01");

        // The answer is still current.
        Assert.Empty(await turn.UnseenAsync(answer));
        Assert.False(await turn.IsOutdatedAsync(answer));
    }

    /// <summary>
    /// O9. `Scope.IsOutdatedAsync` reports an answer as outdated when an unseen buyer message precedes a newer
    /// message written by the answer's own author.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.IsOutdatedAsync))]
    public async Task An_unseen_buyer_message_counts_even_after_the_consultants_message()
    {
        // The consultant answers after reading the buyer's first hundred messages.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var buyer = turn.Desk(Roles.Customer);
        for (var index = 1; index <= 100; index++)
        {
            await buyer.PutAsync(new Message($"Message {index}."));
        }

        var consultant = turn.Desk(Roles.Consultant, typeof(Message));
        await consultant.GetAllAsync();
        var answer = await consultant.PutAsync(new Answer("I have your questions."));

        // The buyer sends message 101, then the consultant logs message 102 from a fresh desk.
        var unseen = await buyer.PutAsync(new Message("Message 101."));
        await turn.Desk(Roles.Consultant).PutAsync(new Message("Message 102."));

        // The buyer's message still makes the recorded answer outdated.
        Assert.True(await turn.IsOutdatedAsync(answer));
        Assert.Equal(unseen.Id, Assert.Single(await turn.UnseenAsync(answer)).Id);
    }

    /// <summary>
    /// O10. `Scope.IsOutdatedAsync` reports an answer as outdated when an accumulating input gains an unseen item on
    /// a farther floor while the nearer floor's latest item stays the same.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.IsOutdatedAsync))]
    public async Task A_new_client_note_makes_the_turn_answer_outdated()
    {
        // The consultant took journal notes from both the client and the turn.
        using var services = Dealership.BuildServices();
        var client = Dealership.OpenClient(services);
        var turn = client.Open(new Turn("first"));
        await client.Desk(Roles.Manager).PutAsync(DealerFacts.Journal, "Delivery requested.");
        await turn.Desk(Roles.Manager).PutAsync(DealerFacts.Journal, "A quote is ready.");
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.Journal);
        await consultant.GetAllAsync();
        var answer = await consultant.PutAsync(new Answer("I have a delivery quote."));

        // The manager adds a note at the client floor.
        await client.Desk(Roles.Manager).PutAsync(DealerFacts.Journal, "Use the new delivery address.");

        // The turn note did not hide the new client note.
        Assert.True(await turn.IsOutdatedAsync(answer));
    }

    /// <summary>
    /// O11. `Desk.PutAsync` on a still-open desk is rejected after an unseen item is added to an observed
    /// accumulating input on a farther floor.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_new_client_note_cancels_the_waiting_consultants_desk()
    {
        // The consultant is still working after taking client and turn notes.
        using var services = Dealership.BuildServices();
        var client = Dealership.OpenClient(services);
        var turn = client.Open(new Turn("first"));
        await client.Desk(Roles.Manager).PutAsync(DealerFacts.Journal, "Delivery requested.");
        await turn.Desk(Roles.Manager).PutAsync(DealerFacts.Journal, "Use the quoted address.");
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.Journal);
        await consultant.GetAllAsync();

        // The manager adds a client note while the consultant is writing.
        await client.Desk(Roles.Manager).PutAsync(DealerFacts.Journal, "The buyer moved.");

        // The late answer cannot be saved.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            consultant.PutAsync(new Answer("I will use the quoted address.")));
        Assert.True(consultant.Token.IsCancellationRequested);
        Assert.Null(await turn.GetAsync<Answer>());
    }

    /// <summary>
    /// O12. After `Desk.GetAsync` takes only the latest item of an accumulating input, `Scope.UnseenAsync` excludes
    /// the earlier items on its floor and returns new items from other authors.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.UnseenAsync))]
    public async Task A_single_message_read_does_not_count_preceding_messages_as_unseen()
    {
        // The consultant takes only the buyer's latest message.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var buyer = turn.Desk(Roles.Customer);
        await buyer.PutAsync(new Message("I need a car."));
        var taken = await buyer.PutAsync(new Message("Show me the hatchback."));
        var consultant = turn.Desk(Roles.Consultant, typeof(Message));
        Assert.Equal(taken.Id, (await consultant.GetAsync<Message>())?.Id);
        var answer = await consultant.PutAsync(new Answer("The hatchback is in stock."));
        Assert.Empty(await turn.UnseenAsync(answer));

        // The buyer asks a new question.
        var next = await buyer.PutAsync(new Message("Can I test drive it?"));

        // Only the new message is unseen.
        Assert.Equal(next.Id, Assert.Single(await turn.UnseenAsync(answer)).Id);
    }

    /// <summary>
    /// O13. `Scope.UnseenAsync` returns the same ordered facts for a decision restored from a shared store through a
    /// fresh root.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.UnseenAsync))]
    public async Task Restoring_a_decision_preserves_slot_and_floor_order_of_unseen_facts()
    {
        // The consultant took a promotion first, then both floors' journal notes.
        var store = new CountingFactStore();
        using var first = store.BuildServices();
        var company = Dealership.OpenCompany(first);
        var client = company.Open(new Client("buyer"));
        var turn = client.Open(new Turn("first"));
        await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free delivery"));
        await client.Desk(Roles.Manager).PutAsync(DealerFacts.Journal, "Client note.");
        await turn.Desk(Roles.Manager).PutAsync(DealerFacts.Journal, "Turn note.");
        var consultant = turn.Desk(Roles.Consultant, typeof(CompanyPromotion), DealerFacts.Journal);
        await consultant.GetAllAsync();
        var answer = await consultant.PutAsync(new Answer("Delivery is included."));

        // New notes arrive and the manager changes the promotion.
        var near = await turn.Desk(Roles.Manager).PutAsync(DealerFacts.Journal, "New turn note.");
        var far = await client.Desk(Roles.Manager).PutAsync(DealerFacts.Journal, "New client note.");
        var promotion = await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free service"));
        using var second = store.BuildServices();
        var reopened = Dealership.OpenTurn(second);
        var restored = await reopened.GetAsync<Answer>();
        Assert.NotNull(restored);

        // Both decisions report the same facts in input order, then floor order.
        var expected = new[] { promotion.Id, far.Id, near.Id };
        Assert.Equal(expected, (await turn.UnseenAsync(answer)).Select(fact => fact.Id));
        Assert.Equal(expected, (await reopened.UnseenAsync(restored)).Select(fact => fact.Id));
    }

    /// <summary>
    /// O14. For an accumulating input on a floor the author did not take from, `Scope.UnseenAsync` includes all
    /// otherwise unseen items nearer than the nearest taken floor and only items created after the earliest taken
    /// item on farther floors.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.UnseenAsync))]
    public async Task Untaken_floors_use_the_taken_floor_and_its_earliest_item()
    {
        // The consultant takes two client notes while the company and turn have none.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var company = Dealership.OpenCompany(services);
        var client = company.Open(new Client("buyer"));
        var turn = client.Open(new Turn("first"));
        var far = await AddressOfAsync(company, store);
        var middle = await AddressOfAsync(client, store);
        var near = await AddressOfAsync(turn, store);
        var observedAt = DateTimeOffset.UnixEpoch.AddDays(1);
        await SaveNoteAsync(store, middle, "First client note.", observedAt);
        await SaveNoteAsync(store, middle, "Second client note.", observedAt.AddMinutes(2));
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.Journal);
        await consultant.GetAllAsync();
        var answer = await consultant.PutAsync(new Answer("I have the client notes."));

        // The company and turn receive new notes with different creation times.
        await SaveNoteAsync(store, far, "Earlier company note.", observedAt.AddMinutes(-1));
        var farNew = await SaveNoteAsync(store, far, "Later company note.", observedAt.AddMinutes(1));
        var nearNew = await SaveNoteAsync(store, near, "Backdated turn note.", observedAt.AddMinutes(-2));

        // The closer note counts despite its creation time.
        Assert.Equal(new[] { farNew, nearNew }, (await turn.UnseenAsync(answer)).Select(fact => fact.Id));
    }

    /// <summary>
    /// O15. On a floor with a taken item, `Scope.UnseenAsync` uses append order even when an unseen item was created
    /// before the taken item.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.UnseenAsync))]
    public async Task A_backdated_note_saved_after_the_taken_note_is_unseen()
    {
        // The stockroom saves a late-created note before the consultant's selected note.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var address = await AddressOfAsync(turn, store);
        var observedAt = DateTimeOffset.UnixEpoch.AddDays(1);
        await SaveNoteAsync(store, address, "Previously saved note.", observedAt.AddMinutes(1));
        await SaveNoteAsync(store, address, "Note taken by the consultant.", observedAt);
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.Journal);
        await consultant.GetAsync(DealerFacts.Journal);
        var answer = await consultant.PutAsync(new Answer("I took the latest saved note."));

        // Another backdated note is appended.
        var unseen = await SaveNoteAsync(store, address, "Backdated correction.", observedAt.AddMinutes(-1));

        // Only the note appended after the one taken counts.
        Assert.Equal(unseen, Assert.Single(await turn.UnseenAsync(answer)).Id);
    }

    /// <summary>
    /// O16. A write through `Desk.PutAsync` cancels a desk with an unseen accumulating input without reading the
    /// input's full history when the latest record proves the change.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task The_latest_note_can_cancel_a_desk_without_loading_history()
    {
        // A consultant works from an old journal note.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var address = await AddressOfAsync(turn, store);
        await SaveNoteAsync(store, address, "Original stock note.", DateTimeOffset.UnixEpoch.AddDays(1));
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.Journal);
        await consultant.GetAsync(DealerFacts.Journal);
        store.Reads.Clear();

        // The manager appends a recently created correction.
        await turn.Desk(Roles.Manager).PutAsync(DealerFacts.Journal, "Stock corrected.");

        // The latest lookup already proves that the consultant must stop.
        Assert.True(consultant.Token.IsCancellationRequested);
        var lookup = Assert.Single(store.Reads);
        Assert.Equal(DealerFacts.Journal.Name, lookup.Name);
        Assert.False(lookup.All);
    }

    private static async Task<ScopeAddress> AddressOfAsync(Scope scope, CountingFactStore store)
    {
        var marker = await scope.Desk(Roles.Manager).PutAsync(new Preference("Blue"));
        return Assert.Single(store.Saves, write => write.Fact.Id == marker.Id).Floor;
    }

    private static async Task<Guid> SaveNoteAsync(CountingFactStore store, ScopeAddress address, string text, DateTimeOffset at)
    {
        var id = Guid.NewGuid();
        await store.SaveAsync(address, new StoredFact(id, DealerFacts.Journal.Name, text, Roles.Manager, at, []), default);
        return id;
    }
}
