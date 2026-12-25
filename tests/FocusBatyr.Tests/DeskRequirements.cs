using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class DeskRequirements
{
    /// <summary>
    /// V1. `Scope.Desk` uses `[SeenBy]` to expose a fact to the listed specialists. A fact without a visibility setting is
    /// absent from automatically assembled desks.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Desk))]
    public async Task Automatic_desks_show_facts_to_the_listed_specialists()
    {
        // The consultant writes an answer and an undescribed preference.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var consultant = turn.Desk(Roles.Consultant);
        var answer = await consultant.PutAsync(new Answer("You can book a test drive."));
        await consultant.PutAsync(new Preference("Compact"));

        // The supervisor and calculator each take their desks.
        var supervisor = await turn.Desk(Roles.Supervisor).GetAllAsync();
        var calculator = await turn.Desk(Roles.Calculator).GetAllAsync();

        // The supervisor sees the answer. The calculator's desk is empty.
        Assert.Equal(answer.Id, Assert.Single(supervisor).Id);
        Assert.Empty(calculator);
    }

    /// <summary>V2. `Scope.Desk` exposes a fact marked `[SeenBy(SeenByAttribute.Everyone)]` to any specialist.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Desk))]
    public async Task Everyone_can_see_a_fact_on_their_automatic_desk()
    {
        // The buyer asks for an automatic transmission.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var message = await turn.Desk(Roles.Customer).PutAsync(new Message("Automatic transmission, please."));

        // Two specialists with different roles take their automatic desks.
        var supervisor = await turn.Desk(Roles.Supervisor).GetAsync<Message>();
        var calculator = await turn.Desk(Roles.Calculator).GetAsync<Message>();

        // Both can see the buyer's message.
        Assert.Equal(message.Id, supervisor?.Id);
        Assert.Equal(message.Id, calculator?.Id);
    }

    /// <summary>
    /// V3. `Scope.Desk` with an explicit fact list uses that list in place of automatic visibility. The list can include
    /// both class-based facts and named facts.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Desk))]
    public async Task An_explicit_desk_uses_only_its_listed_class_and_named_facts()
    {
        // The turn contains a buyer message, a preference, and a remark.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        await turn.Desk(Roles.Customer).PutAsync(new Message("Is there a blue one?"));
        var manager = turn.Desk(Roles.Manager);
        var preference = await manager.PutAsync(new Preference("Blue"));
        var remark = await manager.PutAsync(DealerFacts.Remark, "Check the stockroom first.");

        // The consultant is given only the preference and the remark.
        var manual = turn.Desk(Roles.Consultant, typeof(Preference), DealerFacts.Remark);
        var facts = await manual.GetAllAsync();

        // The listed facts replace the usual message on that desk.
        Assert.Equal(2, facts.Count);
        Assert.Contains(facts, fact => fact.Id == preference.Id);
        Assert.Contains(facts, fact => fact.Id == remark.Id);
    }

    /// <summary>V4. `Desk.GetAsync` throws `FocusException` for a request outside the desk's fact list.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task A_desk_rejects_an_individual_read_outside_its_list()
    {
        // The consultant has answered, and the calculator has an automatic desk.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        await turn.Desk(Roles.Consultant).PutAsync(new Answer("The sedan is ready."));
        var calculator = turn.Desk(Roles.Calculator);

        // The calculator tries to ask for the consultant's answer.
        var error = await Assert.ThrowsAsync<FocusException>(() => calculator.GetAsync<Answer>());

        // The error identifies the fact outside the calculator's desk.
        Assert.Contains(nameof(Answer), error.Message);
    }

    /// <summary>
    /// V5. `Desk.GetAllAsync` returns the available facts on the desk in one read, including all current decisions for a
    /// visible accumulating fact.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAllAsync))]
    public async Task A_bulk_read_takes_all_visible_facts_including_accumulated_messages()
    {
        // The manager has a promotion, and the buyer has sent two messages.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var promotion = await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free delivery"));
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        var buyer = turn.Desk(Roles.Customer);
        var first = await buyer.PutAsync(new Message("Do you have the hatchback?"));
        var second = await buyer.PutAsync(new Message("I'd like a test drive."));

        // The consultant takes the whole desk.
        var facts = await turn.Desk(Roles.Consultant).GetAllAsync();

        // The desk contains the promotion and both messages.
        Assert.Equal(3, facts.Count);
        Assert.Contains(facts, fact => fact.Id == promotion.Id);
        Assert.Contains(facts, fact => fact.Id == first.Id);
        Assert.Contains(facts, fact => fact.Id == second.Id);
    }

    /// <summary>
    /// V6. `Desk.GetAllAsync` leaves out facts whose value is `null`. The next `Desk.PutAsync` records those facts as
    /// taken in `Fact.BasedOn`.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAllAsync))]
    public async Task A_bulk_read_hides_an_empty_value_but_records_the_fact_as_taken()
    {
        // The consultant deliberately leaves the buyer with no answer.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var empty = await turn.Desk(Roles.Consultant).PutAsync<Answer>(null);
        var supervisor = turn.Desk(Roles.Supervisor);

        // The supervisor takes the whole desk and records a review.
        var visible = await supervisor.GetAllAsync();
        var review = await supervisor.PutAsync(new Review("There is no answer to send."));

        // The desk shows no answer, and the review records the decision it saw.
        Assert.Empty(visible);
        var input = Assert.Single(review.BasedOn, fact => fact.Name == nameof(Answer));
        Assert.Equal(empty.Id, input.Id);
        Assert.Equal(nameof(Answer), input.Name);
    }
}
