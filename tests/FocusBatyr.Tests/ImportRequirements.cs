using ControlBatyr.Requirements;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class ImportRequirements
{
    /// <summary>I1. `Scope.Import` preserves append order for accumulating facts, ignores identical versions and rejects conflicting data for the same ID.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Import))]
    public async Task The_message_history_keeps_import_order_and_rejects_conflicts()
    {
        // Two messages arrive in reverse timestamp order.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var client = Dealership.OpenClient(services);
        var first = MessageVersion("Hello.", DateTimeOffset.UnixEpoch.AddHours(1));
        var second = MessageVersion("Available?", DateTimeOffset.UnixEpoch);
        client.Import(first);
        client.Import(second);

        // The buyer's first message is supplied again, then a conflicting copy arrives.
        client.Import(Fact<Message>.Restore(first.Ref, first.Value, first.Author, first.CreatedAt, first.BasedOn));
        Assert.Throws<FocusException>(() => client.Import(Fact<Message>.Restore(
            first.Ref, new Message("Different."), first.Author, first.CreatedAt, first.BasedOn)));
        Assert.Throws<FocusException>(() => client.Import(Fact<Message>.Restore(
            first.Ref, first.Value, Roles.Manager, first.CreatedAt, first.BasedOn)));

        // The conversation includes both originals and one new message.
        var turn = client.Open(new Turn("first"));
        Assert.Equal(second.Ref, (await turn.GetAsync<Message>())?.Ref);
        var next = await turn.Desk(Roles.Customer).PutAsync(new Message("When?"));
        Assert.Equal(new[] { first.Ref, second.Ref, next.Ref }, (await turn.GetAllAsync<Message>()).Select(x => x.Ref));
        Assert.Equal(next.Ref, Assert.Single(store.Saves).Fact.Ref);
        Assert.Empty(store.Reads);
    }

    /// <summary>I2. `Scope.Import` checks the declared home floor for both supplied versions and deferred imports.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Import))]
    public async Task The_client_message_must_be_supplied_on_its_home_floor()
    {
        // Buyer messages belong to a client.
        using var services = Dealership.BuildServices();
        var client = Dealership.OpenClient(services);
        var turn = client.Open(new Turn("first"));
        var message = MessageVersion("Available?", DateTimeOffset.UtcNow);
        var key = new FactKey<Message>(nameof(Message));

        // The turn cannot host either the message or a loader for it.
        Assert.Throws<FocusException>(() => turn.Import(message));
        Assert.Throws<FocusException>(() => turn.Import(key, _ => Task.FromResult<Fact<Message>?>(message)));

        // A client import reaches the turn.
        client.Import(message);
        Assert.Equal(message.Ref, (await turn.GetAsync<Message>())?.Ref);
    }

    /// <summary>I3. Opening the first `Desk` closes both forms of `Scope.Import` across the run, including on newly opened floors. Registered loaders remain available.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Import))]
    public async Task The_first_desk_closes_registration_across_the_whole_run()
    {
        // The consultant has a registered stockroom.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var turn = Dealership.OpenTurn(services);
        var stock = Fact<string>.Restore(new FactRef(Guid.NewGuid(), DealerFacts.StockCode.Name),
            "HATCH", Roles.Manager, DateTimeOffset.UtcNow, []);
        turn.Import(DealerFacts.StockCode, _ => Task.FromResult<Fact<string>?>(stock));

        // Opening the first desk closes registration even for a new buyer.
        var desk = turn.Desk(Roles.Consultant, DealerFacts.StockCode);
        var other = company.Open(new Client("other"));
        Assert.Throws<FocusException>(() => other.Import(MessageVersion("Hello.", DateTimeOffset.UtcNow)));
        Assert.Throws<FocusException>(() => company.Import(DealerFacts.StockCode, _ => Task.FromResult<Fact<string>?>(stock)));

        // The original stockroom still supplies its version.
        Assert.Equal(stock.Ref, (await desk.GetAsync(DealerFacts.StockCode))?.Ref);
    }

    private static Fact<Message> MessageVersion(string text, DateTimeOffset createdAt) =>
        Fact<Message>.Restore(new FactRef(Guid.NewGuid(), nameof(Message)),
            new Message(text), Roles.Customer, createdAt, []);
}
