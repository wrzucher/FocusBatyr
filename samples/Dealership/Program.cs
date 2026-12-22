using System.Globalization;
using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;

Listing[] inventory = [new("Cedar hatchback", 18500), new("Harbor wagon", 22000)];

var services = new ServiceCollection();
services.AddSingleton<IFactResolver>(new CatalogResolver(inventory));
services.AddFocusBatyr(typeof(Turn).Assembly);
using var provider = services.BuildServiceProvider();

var company = provider.GetRequiredService<Scope>().Open(new Company("showroom"));
await company.Desk(Roles.Stockroom).PutAsync(inventory[0]);

var client = company.Open(new Client("buyer"));
var first = client.Open(new Turn("first"));
var inquiry = new Inquiry("Cedar hatchback");
Console.WriteLine("Turn 1");
await first.Desk(Roles.Customer).PutAsync(inquiry);
Console.WriteLine($"Customer: Is the {inquiry.Model} available?");

// FlowBatyr would choose the next specialist and repeat outdated decisions.
ISpecialist consultant = new Consultant();
ISpecialist supervisor = new Supervisor();
await consultant.DecideAsync(first.Desk(Roles.Consultant));
await supervisor.DecideAsync(first.Desk(Roles.Supervisor));

while (await first.GetAsync<Answer>() is { } answer && await first.IsOutdatedAsync(answer))
{
    Console.WriteLine("The answer is outdated.");
    await consultant.DecideAsync(first.Desk(Roles.Consultant));
}

var next = client.Open(new Turn("second"));
next.Declare(nameof(Catalog), seenBy: [Roles.Consultant]);
var request = new CatalogRequest("Can I see the current catalog?");
Console.WriteLine();
Console.WriteLine("Turn 2");
await next.Desk(Roles.Customer).PutAsync(request);
Console.WriteLine($"Customer: {request.Text}");

var nextConsultant = next.Desk(Roles.Consultant);
if ((await nextConsultant.GetAsync<CatalogRequest>())?.Value is not null)
{
    Console.WriteLine("Consultant: requesting the catalog.");
    var catalog = (await nextConsultant.GetAsync<Catalog>())?.Value
        ?? throw new InvalidOperationException("The local stockroom did not supply a catalog.");
    Console.WriteLine($"Consultant: the catalog contains {string.Join(", ", catalog.Listings.Select(listing => listing.Model))}.");
}

internal static class Roles
{
    internal const string Customer = "customer";
    internal const string Consultant = "consultant";
    internal const string Supervisor = "supervisor";
    internal const string Stockroom = "stockroom";
}

internal sealed record Company(string Key) : IFloor;

[Isolated]
internal sealed record Client(string Key) : IFloor<Company>;

internal sealed record Turn(string Key) : IFloor<Client>;

[LivesOn<Company>, SeenBy(Roles.Consultant)]
internal sealed record Listing(string Model, int Price);

[SeenBy(Roles.Consultant)]
internal sealed record Inquiry(string Model);

[SeenBy(Roles.Consultant, Roles.Supervisor)]
internal sealed record Answer(string Text);

[SeenBy(Roles.Consultant)]
internal sealed record Remark(string Text);

[SeenBy(Roles.Consultant)]
internal sealed record CatalogRequest(string Text);

internal sealed record Catalog(IReadOnlyList<Listing> Listings);

internal sealed class Consultant : ISpecialist
{
    public async Task DecideAsync(Desk desk)
    {
        var facts = await desk.GetAllAsync();
        var inquiry = facts.Select(fact => fact.Value).OfType<Inquiry>().Single();
        var listing = facts.Select(fact => fact.Value).OfType<Listing>().Single();
        var text = "I'll check availability.";
        if (inquiry.Model == listing.Model)
        {
            var includePrice = facts.Any(fact => fact.Value is Remark);
            var price = includePrice ? $" for ${listing.Price.ToString("N0", CultureInfo.InvariantCulture)}" : string.Empty;
            text = $"The {listing.Model} is available{price}.";
        }

        await desk.PutAsync(new Answer(text));
        Console.WriteLine($"Consultant: {text}");
    }
}

internal sealed class Supervisor : ISpecialist
{
    public async Task DecideAsync(Desk desk)
    {
        var answer = (await desk.GetAsync<Answer>())?.Value
            ?? throw new InvalidOperationException("The consultant's answer is missing.");
        if (!answer.Text.Contains('$'))
        {
            var remark = new Remark("Please include the price.");
            await desk.PutAsync(remark);
            Console.WriteLine($"Supervisor: {remark.Text}");
        }
    }
}

internal sealed class CatalogResolver(IReadOnlyList<Listing> inventory) : IFactResolver
{
    public async Task ResolveAsync(Scope scope, FactKey key, CancellationToken ct)
    {
        if (key.Type == typeof(Catalog) && key.Name == nameof(Catalog))
        {
            ct.ThrowIfCancellationRequested();
            await scope.Desk(Roles.Stockroom).PutAsync(new Catalog(inventory));
            Console.WriteLine("Stockroom: wrote the local catalog.");
        }
    }
}
