using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class CancellationRequirements
{
    /// <summary>C1. `Desk.Token` stays active when another author replaces a direct input. The desk can write using the version it took.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.Token))]
    public async Task Replacing_a_promotion_leaves_the_draft_active()
    {
        // A consultant has read the promotion. Another consultant desk has yet to read it.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var turn = company.Open(new Client("buyer")).Open(new Turn("first"));
        var manager = company.Desk(Roles.Manager);
        var original = await manager.PutAsync(new CompanyPromotion("Free delivery"));
        var reading = turn.Desk(Roles.Consultant);
        var unread = turn.Desk(Roles.Consultant);
        await reading.GetAsync<CompanyPromotion>();
        Assert.False(reading.Token.IsCancellationRequested);

        // The manager changes the company's promotion.
        await manager.PutAsync(new CompanyPromotion("Free winter tires"));

        // The original promotion remains the basis for this answer.
        var answer = await reading.PutAsync(new Answer("Delivery is free."));
        Assert.Equal(original.Ref, Assert.Single(answer.BasedOn));
        Assert.False(reading.Token.IsCancellationRequested);
        Assert.False(unread.Token.IsCancellationRequested);
        Assert.False(turn.Token.IsCancellationRequested);
    }

    /// <summary>C2. `Desk.Token` stays active when another author fills a recorded empty slot. The desk can still write using that empty slot.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.Token))]
    public async Task Filling_an_empty_slot_leaves_the_draft_active()
    {
        // The consultant asks for a stock code that the manager has yet to fill in.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var consultant = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        Assert.Null(await consultant.GetAsync(DealerFacts.StockCode));
        Assert.False(consultant.Token.IsCancellationRequested);

        // The manager supplies the code.
        await turn.Desk(Roles.Manager).PutAsync(DealerFacts.StockCode, "HATCH-01");

        // The consultant's desk was working without that code.
        var answer = await consultant.PutAsync(new Answer("Awaiting confirmation."));
        Assert.Equal(new FactRef(Guid.Empty, DealerFacts.StockCode.Name), Assert.Single(answer.BasedOn));
        Assert.False(consultant.Token.IsCancellationRequested);
    }

    /// <summary>
    /// C3. `Desk.Token` stays active when the desk's own specialist writes a decision that changes an input the desk
    /// took.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.Token))]
    public async Task An_input_replaced_by_the_same_specialist_leaves_the_desk_active()
    {
        // The consultant opens an automatic desk after recording an answer.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var previous = await turn.Desk(Roles.Consultant).PutAsync(new Answer("Let me check availability."));
        var working = turn.Desk(Roles.Consultant);
        Assert.Equal(previous.Id, (await working.GetAsync<Answer>())?.Id);

        // The specialist replaces the answer from another desk.
        await turn.Desk(Roles.Consultant).PutAsync(new Answer("A hatchback is available."));

        // The working desk belongs to the same specialist.
        Assert.False(working.Token.IsCancellationRequested);
    }

    /// <summary>
    /// C4. `Scope.Cancel` cancels the scope's `Token`, its descendant scope tokens, and the desk tokens on those
    /// scopes. Ancestor and sibling scope tokens stay active.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Cancel))]
    public void Canceling_a_client_cancels_its_turns_and_desks_only()
    {
        // Two clients have turns open in the same company.
        using var services = Dealership.BuildServices();
        var root = services.GetRequiredService<Scope>();
        var company = Dealership.OpenCompany(services);
        var client = company.Open(new Client("buyer"));
        var turn = client.Open(new Turn("first"));
        var clientDesk = client.Desk(Roles.Manager);
        var turnDesk = turn.Desk(Roles.Consultant);
        var otherClient = company.Open(new Client("another-buyer"));
        var otherTurn = otherClient.Open(new Turn("first"));

        // The first buyer withdraws the inquiry.
        client.Cancel();

        // The canceled inquiry's floors and desks stop. The other inquiry and company stay active.
        Assert.True(client.Token.IsCancellationRequested);
        Assert.True(turn.Token.IsCancellationRequested);
        Assert.True(clientDesk.Token.IsCancellationRequested);
        Assert.True(turnDesk.Token.IsCancellationRequested);
        Assert.False(otherClient.Token.IsCancellationRequested);
        Assert.False(otherTurn.Token.IsCancellationRequested);
        Assert.False(company.Token.IsCancellationRequested);
        Assert.False(root.Token.IsCancellationRequested);
    }

    /// <summary>C5. `Desk.Cancel` cancels only that desk's `Token`. Its scope and other desks stay active.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.Cancel))]
    public void Canceling_a_desk_leaves_the_turn_and_other_desks_active()
    {
        // The consultant and supervisor are both working on the same turn.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var consultant = turn.Desk(Roles.Consultant);
        var supervisor = turn.Desk(Roles.Supervisor);

        // The company stops the consultant's work at that desk.
        consultant.Cancel();

        // The turn stays open and the supervisor can still work.
        Assert.True(consultant.Token.IsCancellationRequested);
        Assert.False(supervisor.Token.IsCancellationRequested);
        Assert.False(turn.Token.IsCancellationRequested);
    }

    /// <summary>
    /// C6. `Desk.PutAsync` on a canceled desk fails without writing the late decision. Facts already written by that
    /// desk remain available in history.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_late_write_is_canceled_and_the_earlier_answer_stays_in_history()
    {
        // The consultant has saved an answer before work at the desk stops.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var consultant = turn.Desk(Roles.Consultant);
        var saved = await consultant.PutAsync(new Answer("Please visit the showroom."));
        turn.Cancel();

        // A late replacement reaches the canceled desk.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => consultant.PutAsync(new Answer("The showroom is closed.")));

        // The earlier answer is still current and remains findable by its ID.
        Assert.Equal(saved.Id, (await turn.GetAsync<Answer>())?.Id);
        Assert.Equal(saved.Id, (await turn.FindAsync(saved.Id))?.Id);
    }
}
