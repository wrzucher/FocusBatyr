using ControlBatyr.Requirements;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class BasedOnRequirements
{
    /// <summary>
    /// B1. `Desk.PutAsync` records in `Fact.BasedOn` the exact versions taken through individual `Desk.GetAsync`
    /// calls. An eligible fact the author did not take is absent from this record.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task An_answer_records_the_versions_the_consultant_asked_for()
    {
        // A buyer supplies two cars and a preference.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var buyer = turn.Desk(Roles.Customer);
        var wanted = await buyer.PutAsync(new WantedCar(new Car("Cedar", 26000)));
        var tradeIn = await buyer.PutAsync(new TradeInCar(new Car("Harbor", 9500)));
        await buyer.PutAsync(new Preference("Blue"));
        var consultant = turn.Desk(Roles.Consultant, typeof(WantedCar), typeof(TradeInCar), typeof(Preference));

        // The consultant asks for the two cars and records a quote.
        await consultant.GetAsync<WantedCar>();
        await consultant.GetAsync<TradeInCar>();
        var answer = await consultant.PutAsync(new Answer("The difference is 16,500."));

        // The quote names the two exact car facts the consultant took.
        Assert.Equal(2, answer.BasedOn.Count);
        Assert.Contains(answer.BasedOn, input => input.Id == wanted.Id);
        Assert.Contains(answer.BasedOn, input => input.Id == tradeIn.Id);
    }

    /// <summary>
    /// B2. `Desk.PutAsync` records the facts taken through `Desk.GetAllAsync` and the named empty slots for facts
    /// missing from that read in `Fact.BasedOn`.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_bulk_read_records_taken_facts_and_names_of_empty_slots()
    {
        // The buyer wrote a message, and there is no promotion or journal entry.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var message = await turn.Desk(Roles.Customer).PutAsync(new Message("Can I try the hatchback?"));
        var consultant = turn.Desk(Roles.Consultant, typeof(Message), typeof(CompanyPromotion), DealerFacts.Journal);

        // The consultant takes the whole desk and replies.
        var visible = await consultant.GetAllAsync();
        var answer = await consultant.PutAsync(new Answer("You can book a test drive."));

        // The answer records the message and the two empty slots it had at the time.
        Assert.Equal(message.Id, Assert.Single(visible).Id);
        Assert.Equal(3, answer.BasedOn.Count);
        Assert.Contains(answer.BasedOn, input => input.Id == message.Id);
        var emptySlots = answer.BasedOn.Where(input => input.Id == Guid.Empty).ToArray();
        Assert.Equal(2, emptySlots.Length);
        Assert.Contains(emptySlots, input => input.Name == nameof(CompanyPromotion));
        Assert.Contains(emptySlots, input => input.Name == DealerFacts.Journal.Name);
    }

    /// <summary>
    /// B3. When `Desk.GetAsync` asks for a fact on the desk that remains absent, the next `Desk.PutAsync` records its
    /// named empty slot in `Fact.BasedOn`.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task An_individual_request_records_the_empty_named_slot()
    {
        // The consultant can ask for a stock code before the manager has supplied one.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.StockCode);

        // The consultant checks stock and answers with the information available.
        var stock = await consultant.GetAsync(DealerFacts.StockCode);
        var answer = await consultant.PutAsync(new Answer("I'll check availability."));

        // The answer records the empty stock-code slot.
        Assert.Null(stock);
        var input = Assert.Single(answer.BasedOn);
        Assert.Equal(DealerFacts.StockCode.Name, input.Name);
        Assert.Equal(Guid.Empty, input.Id);
        Assert.Equal(input, Assert.Single(consultant.Taken));
    }

    /// <summary>
    /// B4. When an author reads a fact written with a `null` value, `Desk.PutAsync` records that fact's ID in
    /// `Fact.BasedOn`.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_recorded_null_is_taken_under_its_fact_id()
    {
        // The consultant records a decision to send no answer.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var answer = await turn.Desk(Roles.Consultant).PutAsync<Answer>(null);
        var supervisor = turn.Desk(Roles.Supervisor);

        // The supervisor takes the answer and reviews it.
        var observed = await supervisor.GetAsync<Answer>();
        var review = await supervisor.PutAsync(new Review("There is no reply to send."));

        // The review points to the consultant's actual decision.
        Assert.Equal(answer.Id, observed?.Id);
        var input = Assert.Single(review.BasedOn);
        Assert.Equal(answer.Id, input.Id);
        Assert.Equal(answer.Ref, Assert.Single(supervisor.Taken));
    }

    /// <summary>B5. `Fact.BasedOn` retains only the original ID and name of each direct input after replacement. Earlier inputs remain on the original fact.</summary>
    [FactAttribute]
    [Requirement<Fact>(nameof(Fact.BasedOn))]
    public async Task History_keeps_the_original_answer_one_step_deep_after_replacement()
    {
        // The consultant answers a buyer's message, and the supervisor reviews that answer.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var turn = Dealership.OpenTurn(services);
        await turn.Desk(Roles.Customer).PutAsync(new Message("Can I collect it tomorrow?"));
        var consultant = turn.Desk(Roles.Consultant);
        await consultant.GetAsync<Message>();
        var original = await consultant.PutAsync(new Answer("Collect it after noon."));
        Assert.Single(original.BasedOn);
        var supervisor = turn.Desk(Roles.Supervisor);
        await supervisor.GetAsync<Answer>();
        var review = await supervisor.PutAsync(new Review("Confirm the pickup time."));

        // The consultant revises the answer, and the supervisor looks up the recorded review.
        var revised = await turn.Desk(Roles.Consultant).PutAsync(new Answer("Collect it after three."));
        var historicalReview = await turn.FindAsync(review.Id);
        Assert.Empty(store.Reads);

        // The review still points to the original answer.
        Assert.NotNull(historicalReview);
        Assert.Equal(revised.Id, (await turn.GetAsync<Answer>())?.Id);
        var input = Assert.Single(historicalReview.BasedOn);
        Assert.Equal(original.Id, input.Id);
        Assert.Equal(original.Name, input.Name);
        var source = Assert.IsType<Fact<Answer>>(await turn.FindAsync(input.Id));
        Assert.Equal(new Answer("Collect it after noon."), source.Value);
        Assert.Equal(Roles.Consultant, source.Author);
        Assert.Single(source.BasedOn);
    }

    /// <summary>B6. `Desk.Taken` lists the versions taken by this desk in order. Repeated reads of one version do not duplicate it, and later reads leave earlier decisions unchanged.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.Taken))]
    public async Task Later_reads_do_not_change_an_earlier_answer()
    {
        // A consultant takes the same note twice.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var stock = turn.Desk(Roles.Manager);
        var first = await stock.PutAsync(DealerFacts.Remark, "Visit at noon.");
        var desk = turn.Desk(Roles.Consultant, DealerFacts.Remark);
        await desk.GetAsync(DealerFacts.Remark);
        await desk.GetAsync(DealerFacts.Remark);
        var answer = await desk.PutAsync(new Answer("Noon is available."));

        // The consultant reads a correction before adding a follow-up.
        var second = await stock.PutAsync(DealerFacts.Remark, "Visit at three.");
        await desk.GetAsync(DealerFacts.Remark);
        var followUp = await desk.PutAsync(new Answer("Three is available instead."));

        // Each answer retains exactly the versions taken by that point.
        Assert.Equal(first.Ref, Assert.Single(answer.BasedOn));
        Assert.Equal(new[] { first.Ref, second.Ref }, desk.Taken);
        Assert.Equal(desk.Taken, followUp.BasedOn);
    }

    /// <summary>B7. `Desk.Written` retains each successful decision in order even if the specialist subsequently throws. Another desk for the same specialist starts empty.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.Written))]
    public async Task A_failed_specialist_leaves_its_saved_decisions_in_order()
    {
        // The consultant writes two answers before losing the connection.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var desk = turn.Desk(Roles.Consultant);

        // The caller catches the outage.
        await Assert.ThrowsAsync<IOException>(() => new InterruptedConsultant().DecideAsync(desk));

        // The caller can account for both decisions from this attempt alone.
        Assert.Collection(desk.Written,
            first => Assert.Equal("Checking.", Assert.IsType<Fact<Answer>>(first).Value?.Text),
            last => Assert.Equal("Confirmed.", Assert.IsType<Fact<Answer>>(last).Value?.Text));
        Assert.Empty(turn.Desk(Roles.Consultant).Written);
    }

    private sealed class InterruptedConsultant : ISpecialist
    {
        public async Task DecideAsync(Desk desk)
        {
            await desk.PutAsync(new Answer("Checking."));
            await desk.PutAsync(new Answer("Confirmed."));
            throw new IOException("Connection lost.");
        }
    }
}
