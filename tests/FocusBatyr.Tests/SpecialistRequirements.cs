using ControlBatyr.Requirements;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class SpecialistRequirements
{
    /// <summary>
    /// T1. An `ISpecialist.DecideAsync` given only its desk can put several decisions. Each records `Desk.Who` as
    /// the author and the inputs the specialist took.
    /// </summary>
    [FactAttribute]
    [Requirement<ISpecialist>(nameof(ISpecialist.DecideAsync))]
    public async Task A_specialist_writes_several_decisions_with_the_same_author_and_inputs()
    {
        // The buyer asks about delivery during a company promotion.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var promotion = await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Free delivery"));
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        var message = await turn.Desk(Roles.Customer).PutAsync(new Message("Can you deliver the car?"));
        var desk = turn.Desk(Roles.Consultant);
        ISpecialist specialist = new DeliveryConsultant();

        // The dealership hands over the desk so the consultant can answer and leave a note.
        await specialist.DecideAsync(desk);
        var answer = await turn.GetAsync<Answer>();
        var note = await turn.GetAsync<Review>();

        // Both decisions carry the consultant's name and the facts they took.
        Assert.Equal("Free delivery", answer?.Value?.Text);
        Assert.Equal("Can you deliver the car?", note?.Value?.Text);
        Assert.All(new Fact?[] { answer, note }, decision =>
        {
            Assert.NotNull(decision);
            Assert.Equal(desk.Who, decision.Author);
            Assert.Equal(new[] { message.Id, promotion.Id }, decision.BasedOn.Select(input => input.Id));
        });
    }

    private sealed class DeliveryConsultant : ISpecialist
    {
        public async Task DecideAsync(Desk desk)
        {
            var message = (await desk.GetAsync<Message>())?.Value
                ?? throw new InvalidOperationException("The buyer's message is missing.");
            var promotion = (await desk.GetAsync<CompanyPromotion>())?.Value
                ?? throw new InvalidOperationException("The delivery promotion is missing.");
            await desk.PutAsync(new Answer(promotion.Text));
            await desk.PutAsync(new Review(message.Text));
        }
    }
}
