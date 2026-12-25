using System.Globalization;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddFocusBatyr(typeof(Turn).Assembly);
using var provider = services.BuildServiceProvider(validateScopes: true);
using var session = provider.CreateScope();
var company = session.ServiceProvider.GetRequiredService<Scope>().Open(new Company("showroom"));
var turn = company.Open(new Client("buyer")).Open(new Turn("first"));

// The application supplies existing versions, including the presentation rule.
var listing = Stored(Keys.Inventory, new Listing("Cedar hatchback", 18500));
company.Import(Keys.Inventory, ct =>
{
    ct.ThrowIfCancellationRequested();
    Console.WriteLine("Loading the inventory entry.");
    return Task.FromResult<Fact<Listing>?>(listing);
});
turn.Import(Stored(Keys.Currency, "$"));
turn.Project(Roles.Consultant, Keys.Offer, Keys.Currency, async (currency, view) =>
{
    if ((await view.ReadAsync(Keys.Inventory))?.Value is { } item)
    {
        view.Show(new Offer(item.Model, currency + item.Price.ToString("N0", CultureInfo.InvariantCulture)));
    }
});

var question = new Inquiry("Cedar hatchback");
await turn.Desk(Roles.Customer).PutAsync(question);
Console.WriteLine($"Customer: Is the {question.Model} available?");

var first = turn.Desk(Roles.Consultant);
Console.WriteLine($"Ready offers before loading: {(await first.PeekCardsAsync(Keys.Offer)).Count}");
ISpecialist consultant = new Consultant();
await consultant.DecideAsync(first);

// The host chooses whether to ask for another draft.
var review = turn.Desk(Roles.Supervisor);
await new Supervisor().DecideAsync(review);
if (review.Written.OfType<Fact<Remark>>().Any())
{
    await consultant.DecideAsync(turn.Desk(Roles.Consultant));
}

var original = first.Written.OfType<Fact<Answer>>().Single();
Console.WriteLine($"First draft still has {original.BasedOn.Count} direct inputs.");

static Fact<T> Stored<T>(FactKey<T> key, T value) =>
    Fact<T>.Restore(new FactRef(Guid.NewGuid(), key.Name), value, "inventory", DateTimeOffset.UtcNow, []);

internal static class Roles
{
    internal const string Customer = "customer";
    internal const string Consultant = "consultant";
    internal const string Supervisor = "supervisor";
}

internal static class Keys
{
    [LivesOn<Company>, SeenBy(Roles.Consultant)]
    internal static readonly FactKey<Listing> Inventory = new();

    [SeenBy(Roles.Consultant)]
    internal static readonly FactKey<string> Currency = new();

    internal static readonly FactKey<Offer> Offer = new();
}

internal sealed record Company(string Key) : IFloor;

[Isolated]
internal sealed record Client(string Key) : IFloor<Company>;

internal sealed record Turn(string Key) : IFloor<Client>;

internal sealed record Listing(string Model, int Price);
internal sealed record Offer(string Model, string Price);

[SeenBy(Roles.Consultant)]
internal sealed record Inquiry(string Model);

[SeenBy(Roles.Supervisor)]
internal sealed record Answer(string Text);

[SeenBy(Roles.Consultant)]
internal sealed record Remark(string Text);

internal sealed class Consultant : ISpecialist
{
    public async Task DecideAsync(Desk desk)
    {
        var question = (await desk.GetAsync<Inquiry>())?.Value;
        var offer = (await desk.GetCardAsync(Keys.Offer))?.Value;
        var remark = (await desk.GetAsync<Remark>())?.Value;
        var text = "I'll check availability.";
        if (offer is not null && question?.Model == offer.Model)
        {
            var price = remark is null ? string.Empty : $" for {offer.Price}";
            text = $"The {offer.Model} is available{price}.";
        }

        await desk.PutAsync(new Answer(text));
        Console.WriteLine($"Consultant: {text}");
    }
}

internal sealed class Supervisor : ISpecialist
{
    public async Task DecideAsync(Desk desk)
    {
        if ((await desk.GetAsync<Answer>())?.Value is { } answer && !answer.Text.Contains('$'))
        {
            var remark = new Remark("Please include the price.");
            await desk.PutAsync(remark);
            Console.WriteLine($"Supervisor: {remark.Text}");
        }
    }
}
