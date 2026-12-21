using ControlBatyr.Requirements;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class OutdatedRequirements
{
    /// <summary>
    /// O1. `Scope.IsOutdatedAsync` reports a decision as outdated when another author supplies a fact for a direct
    /// input recorded as an empty slot.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.IsOutdatedAsync))]
    public async Task Filling_an_empty_input_slot_makes_the_answer_outdated()
    {
        // The consultant replies before the company has a promotion.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        var consultant = turn.Desk(Roles.Consultant, typeof(CompanyPromotion));
        await consultant.GetAllAsync();
        var answer = await consultant.PutAsync(new Answer("I have no promotion to offer."));
        Assert.False(await turn.IsOutdatedAsync(answer));

        // The manager announces a promotion for all clients.
        await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free delivery"));

        // The answer was written before the promotion was on the desk.
        Assert.True(await turn.IsOutdatedAsync(answer));
    }

    /// <summary>
    /// O2. `Scope.IsOutdatedAsync` reports a decision as outdated when another author replaces a direct input with a
    /// new decision, even if its value is equal.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.IsOutdatedAsync))]
    public async Task A_new_input_decision_makes_the_review_outdated_even_if_the_value_is_equal()
    {
        // The supervisor reviews the consultant's answer.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var consultant = turn.Desk(Roles.Consultant);
        var reply = new Answer("Free delivery is available.");
        await consultant.PutAsync(reply);
        var supervisor = turn.Desk(Roles.Supervisor);
        await supervisor.GetAsync<Answer>();
        var review = await supervisor.PutAsync(new Review("Send the reply."));
        Assert.False(await turn.IsOutdatedAsync(review));

        // The consultant makes the same decision again.
        await consultant.PutAsync(reply);

        // The supervisor reviewed the earlier decision.
        Assert.True(await turn.IsOutdatedAsync(review));
    }

    /// <summary>
    /// O3. `Scope.IsOutdatedAsync` keeps a decision current when only an input of one of its direct inputs has
    /// changed. It reports the decision as outdated once that direct input is replaced.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.IsOutdatedAsync))]
    public async Task Only_a_change_to_the_direct_input_makes_the_answer_outdated()
    {
        // The manager announces a promotion. The calculator prepares a remark from it.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        var manager = company.Desk(Roles.Manager);
        await manager.PutAsync(new CompanyPromotion("Free delivery"));
        var calculator = turn.Desk(Roles.Calculator, typeof(CompanyPromotion));
        await calculator.GetAsync<CompanyPromotion>();
        var remark = await calculator.PutAsync(DealerFacts.Remark, "Offer delivery.");
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.Remark);
        await consultant.GetAsync(DealerFacts.Remark);
        var answer = await consultant.PutAsync(new Answer("We can deliver your car."));

        // The manager changes the promotion, and the calculator's remark becomes outdated.
        await manager.PutAsync(new CompanyPromotion("Free winter tires"));
        Assert.True(await turn.IsOutdatedAsync(remark));
        Assert.False(await turn.IsOutdatedAsync(answer));

        // A fresh calculator desk updates the remark, making the answer outdated.
        var refreshedCalculator = turn.Desk(Roles.Calculator, typeof(CompanyPromotion));
        await refreshedCalculator.GetAsync<CompanyPromotion>();
        await refreshedCalculator.PutAsync(DealerFacts.Remark, "Offer winter tires.");
        Assert.True(await turn.IsOutdatedAsync(answer));
    }

    /// <summary>
    /// O4. `Scope.IsOutdatedAsync` ignores a replacement of a direct input when the replacing fact's author is the
    /// decision's own author.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.IsOutdatedAsync))]
    public async Task An_author_does_not_make_its_own_answer_outdated()
    {
        // The consultant's previous answer is visible on the consultant's next desk.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var previous = await turn.Desk(Roles.Consultant).PutAsync(new Answer("I can check the delivery date."));
        var consultant = turn.Desk(Roles.Consultant);
        await consultant.GetAsync<Answer>();

        // The same consultant replaces that answer.
        var answer = await consultant.PutAsync(new Answer("Delivery is available on Friday."));

        // The new answer relies on the old one and stays current.
        Assert.Equal(previous.Id, Assert.Single(answer.BasedOn).Id);
        Assert.False(await turn.IsOutdatedAsync(answer));
    }
}
