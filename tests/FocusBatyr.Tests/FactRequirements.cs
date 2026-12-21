using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class FactRequirements
{
    /// <summary>
    /// K1. A `FactKey&lt;T&gt;` field initialized without an explicit name exposes the field name through `FactKey.Name`
    /// and the value type `T` through `FactKey.Type`.
    /// </summary>
    [FactAttribute]
    [Requirement<FactKey>(nameof(FactKey.Name))]
    public void A_fact_key_field_supplies_its_name_and_value_type()
    {
        // The showroom's fact keys are registered with the dealer.
        using var services = Dealership.BuildServices();
        services.GetRequiredService<Scope>();

        // The manager uses the key declared on the website field.
        var website = DealerFacts.Website;

        // The field name and value type identify the website.
        Assert.Equal(nameof(DealerFacts.Website), website.Name);
        Assert.Equal(typeof(Uri), website.Type);
    }

    /// <summary>
    /// K2. `Desk.GetAsync` reads two class-based facts independently when their distinct types wrap values of the same
    /// type.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task A_calculator_reads_wanted_and_trade_in_cars_independently()
    {
        // The buyer names one car to buy and another to trade in.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var wanted = new Car("Cedar", 26000);
        var tradeIn = new Car("Harbor", 9500);
        var buyer = turn.Desk(Roles.Customer);
        await buyer.PutAsync(new WantedCar(wanted));
        await buyer.PutAsync(new TradeInCar(tradeIn));

        // The calculator takes both cars from its desk.
        var calculator = turn.Desk(Roles.Calculator);
        var requested = await calculator.GetAsync<WantedCar>();
        var offered = await calculator.GetAsync<TradeInCar>();

        // Each role for a car still has its original value.
        Assert.Equal(wanted, requested?.Value?.Car);
        Assert.Equal(tradeIn, offered?.Value?.Car);
    }

    /// <summary>
    /// K3. `Desk.GetAsync` reads named facts by their `FactKey&lt;T&gt;`. Two keys with different names can identify
    /// separate facts of the same value type.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task Different_keys_keep_text_facts_separate_on_a_desk()
    {
        // The manager adds two textual facts to a turn.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var manager = turn.Desk(Roles.Manager);
        await manager.PutAsync(DealerFacts.Remark, "Offer a test drive.");
        await manager.PutAsync(DealerFacts.StockCode, "HATCH-01");

        // The consultant takes both entries by their keys.
        var desk = turn.Desk(Roles.Consultant, DealerFacts.Remark, DealerFacts.StockCode);
        var remark = await desk.GetAsync(DealerFacts.Remark);
        var stock = await desk.GetAsync(DealerFacts.StockCode);

        // The two keys still identify different text facts.
        Assert.Equal("Offer a test drive.", remark?.Value);
        Assert.Equal("HATCH-01", stock?.Value);
    }

    /// <summary>K4. `Desk.PutAsync` records `Desk.Who` as `Fact.Author` and records the time of the decision as `Fact.CreatedAt`.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_decision_records_its_specialist_and_creation_time()
    {
        // The consultant is ready to answer the buyer.
        using var services = Dealership.BuildServices();
        var desk = Dealership.OpenTurn(services).Desk(Roles.Consultant);
        var before = DateTimeOffset.UtcNow;

        // The consultant records an answer.
        var answer = await desk.PutAsync(new Answer("A test drive is available."));
        var after = DateTimeOffset.UtcNow;

        // The answer records who decided and when.
        Assert.Equal(desk.Who, answer.Author);
        Assert.Equal(Roles.Consultant, answer.Author);
        Assert.InRange(answer.CreatedAt, before, after);
    }

    /// <summary>
    /// K5. `Scope.GetAllAsync` returns every decision written for an `[Accumulates]` fact in the current scope's floor
    /// chain.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAllAsync))]
    public async Task An_accumulating_fact_keeps_all_decisions_in_the_floor_chain()
    {
        // A buyer has sent a message during each of two turns.
        using var services = Dealership.BuildServices();
        var client = Dealership.OpenClient(services);
        var firstTurn = client.Open(new Turn("first"));
        var nextTurn = client.Open(new Turn("second"));
        var first = await firstTurn.Desk(Roles.Customer).PutAsync(new Message("Is it automatic?"));
        var next = await nextTurn.Desk(Roles.Customer).PutAsync(new Message("Can I book a drive?"));

        // The next turn retrieves the buyer's messages.
        var messages = await nextTurn.GetAllAsync<Message>();

        // Both messages are current because messages accumulate.
        Assert.Equal(2, messages.Count);
        Assert.Contains(messages, message => message.Id == first.Id);
        Assert.Contains(messages, message => message.Id == next.Id);
    }

    /// <summary>
    /// K6. `Scope.FindAsync` returns a superseded fact by its original `Fact.Id` after `Desk.PutAsync` replaces the
    /// current fact.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.FindAsync))]
    public async Task A_superseded_answer_is_findable_by_its_original_id()
    {
        // The consultant answers a buyer.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var desk = turn.Desk(Roles.Consultant);
        var original = await desk.PutAsync(new Answer("The hatchback might be available."));

        // The consultant updates the answer, and the supervisor looks up the original.
        var revised = await desk.PutAsync(new Answer("The hatchback is available."));
        var historical = await turn.FindAsync(original.Id);

        // The supervisor can distinguish the original and current answers.
        Assert.NotNull(historical);
        Assert.Equal(original.Id, historical.Id);
        Assert.Equal(original.Value, historical.Value);
        Assert.Equal(revised.Id, (await turn.GetAsync<Answer>())?.Id);
    }

    /// <summary>
    /// K7. `Desk.PutAsync` gives a new decision a different `Fact.Id` even when its value equals the previous decision's
    /// value.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task The_same_answer_written_again_has_a_new_id()
    {
        // The consultant already gave an answer to the buyer.
        using var services = Dealership.BuildServices();
        var desk = Dealership.OpenTurn(services).Desk(Roles.Consultant);
        var value = new Answer("A test drive is available.");
        var first = await desk.PutAsync(value);

        // The consultant decides on the same answer again.
        var second = await desk.PutAsync(value);

        // The records identify two decisions.
        Assert.Equal(first.Value, second.Value);
        Assert.NotEqual(first.Id, second.Id);
    }

    /// <summary>
    /// K8. `Scope.GetAsync` returns `null` for an absent fact and returns a fact with a `null` value after `Desk.PutAsync`
    /// explicitly writes that value.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task An_explicitly_empty_answer_is_a_fact_and_an_unwritten_answer_is_absent()
    {
        // The consultant has not answered yet.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var before = await turn.GetAsync<Answer>();

        // The consultant records a decision to give no answer.
        var written = await turn.Desk(Roles.Consultant).PutAsync<Answer>(null);
        var after = await turn.GetAsync<Answer>();

        // A deliberate empty answer has an identity.
        Assert.Null(before);
        Assert.NotNull(after);
        Assert.Equal(written.Id, after.Id);
        Assert.Null(after.Value);
    }

    /// <summary>
    /// K9. `Scope.Declare` can change the home floor for a subsequent write. A previously written fact stays on its
    /// original floor.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Declare))]
    public async Task Changing_the_home_routes_future_writes_without_moving_the_existing_fact()
    {
        // The company has a general answer for visitors.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var original = await company.Desk(Roles.Consultant).PutAsync(new Answer("Choose a model for a quote."));
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));

        // The consultant makes the next answer specific to the turn.
        turn.Declare(nameof(Answer), livesOn: typeof(Turn));
        var revised = await turn.Desk(Roles.Consultant).PutAsync(new Answer("The hatchback is your best match."));

        // Each answer remains on its own floor.
        Assert.Equal(original.Id, (await company.GetAsync<Answer>())?.Id);
        Assert.Equal(revised.Id, (await turn.GetAsync<Answer>())?.Id);
    }

    /// <summary>
    /// K10. `Desk.PutAsync` throws `FocusException` when `[LivesOn&lt;TFloor&gt;]` assigns a fact's home above an
    /// `[Isolated]` floor that contains the desk.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task An_isolated_client_desk_cannot_write_a_company_fact_from_an_attribute()
    {
        // The company attributes promotions to its own floor.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));

        // A specialist inside a client tries to set a company promotion.
        await Assert.ThrowsAsync<FocusException>(
            () => turn.Desk(Roles.Consultant).PutAsync(new CompanyPromotion("Free delivery")));

        // The company has no promotion from that client.
        Assert.Null(await company.GetAsync<CompanyPromotion>());
    }

    /// <summary>
    /// K11. `Desk.PutAsync` throws `FocusException` when a description supplied through `Scope.Declare` assigns a fact's
    /// home above an `[Isolated]` floor that contains the desk.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_declaration_cannot_route_a_client_fact_above_the_isolated_floor()
    {
        // A turn's page tries to send a preference to the company floor.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        turn.Declare(nameof(Preference), livesOn: typeof(Company));

        // The consultant tries to record the preference.
        await Assert.ThrowsAsync<FocusException>(
            () => turn.Desk(Roles.Consultant).PutAsync(new Preference("Electric")));

        // The company has no preference from that client.
        Assert.Null(await company.GetAsync<Preference>());
    }

    /// <summary>K12. `Scope.GetAsync` and `Desk.GetAsync` return the latest decision for an accumulating fact.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task Single_reads_return_the_latest_accumulating_decision()
    {
        // The buyer sends one message and follows it with another.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var buyer = turn.Desk(Roles.Customer);
        await buyer.PutAsync(new Message("I want to look at the sedan."));
        var latest = await buyer.PutAsync(new Message("Actually, show me the hatchback."));

        // The turn and the consultant each ask for one message.
        var fromScope = await turn.GetAsync<Message>();
        var fromDesk = await turn.Desk(Roles.Consultant).GetAsync<Message>();

        // Both single reads see the latest message.
        Assert.Equal(latest.Id, fromScope?.Id);
        Assert.Equal(latest.Id, fromDesk?.Id);
    }

    /// <summary>
    /// K13. `Scope.GetAllAsync` and `Desk.GetAllAsync` return the decisions for an accumulating fact in write order on
    /// each floor, starting with the farthest floor.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAllAsync))]
    public async Task Accumulated_decisions_are_in_write_order_on_each_floor_farthest_first()
    {
        // The dealer keeps notes on the client and the current turn.
        using var services = Dealership.BuildServices();
        var client = Dealership.OpenClient(services);
        var turn = client.Open(new Turn("first"));
        var clientNotes = client.Desk(Roles.Manager);
        var turnNotes = turn.Desk(Roles.Consultant);
        var firstTurn = await turnNotes.PutAsync(DealerFacts.Journal, "The buyer arrived.");
        var firstClient = await clientNotes.PutAsync(DealerFacts.Journal, "The buyer wants a hatchback.");
        var secondTurn = await turnNotes.PutAsync(DealerFacts.Journal, "A test drive was booked.");
        var secondClient = await clientNotes.PutAsync(DealerFacts.Journal, "The buyer prefers a manual transmission.");

        // The turn and the consultant each read the whole journal.
        var fromScope = await turn.GetAllAsync(DealerFacts.Journal);
        var fromDesk = await turn.Desk(Roles.Consultant).GetAllAsync();

        // The client notes come before the turn notes, and each floor keeps its own write order.
        Guid[] expected = [firstClient.Id, secondClient.Id, firstTurn.Id, secondTurn.Id];
        Assert.Equal(expected, fromScope.Select(fact => fact.Id));
        Assert.Equal(expected, fromDesk.Select(fact => fact.Id));
    }
}
