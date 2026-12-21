using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace FocusBatyr.Tests;

internal static class Dealership
{
    internal static ServiceProvider BuildServices(params Assembly[] extensions)
    {
        return new ServiceCollection()
            .AddFocusBatyr([typeof(Dealership).Assembly, .. extensions])
            .BuildServiceProvider();
    }

    internal static Scope OpenCompany(IServiceProvider services)
    {
        return services.GetRequiredService<Scope>().Open(new Company("showroom"));
    }

    internal static Scope OpenClient(IServiceProvider services) => OpenCompany(services).Open(new Client("buyer"));

    internal static Scope OpenTurn(IServiceProvider services) => OpenClient(services).Open(new Turn("first"));
}

internal static class Roles
{
    internal const string Customer = "customer";
    internal const string Consultant = "consultant";
    internal const string Supervisor = "supervisor";
    internal const string Calculator = "calculator";
    internal const string Manager = "manager";
}

internal sealed record Company(string Key) : IFloor;

[Isolated]
internal sealed record Client(string Key) : IFloor<Company>;

internal sealed record Turn(string Key) : IFloor<Client>;

internal sealed record Showroom(string Key) : IFloor<Company>;

internal sealed record Preference(string Description);

internal sealed record Car(string Model, int Price);

[LivesOn<Client>, SeenBy(Roles.Calculator, Roles.Consultant)]
internal sealed record WantedCar(Car Car);

[LivesOn<Client>, SeenBy(Roles.Calculator, Roles.Consultant)]
internal sealed record TradeInCar(Car Car);

[LivesOn<Client>, Accumulates, SeenBy(SeenByAttribute.Everyone)]
internal sealed record Message(string Text);

[LivesOn<Company>, SeenBy(Roles.Consultant)]
internal sealed record CompanyPromotion(string Text);

[SeenBy(Roles.Consultant, Roles.Supervisor)]
internal sealed record Answer(string Text);

internal sealed record Review(string Text);

internal static class DealerFacts
{
    [LivesOn<Company>]
    internal static readonly FactKey<Uri> Website = new();

    [Accumulates, SeenBy(Roles.Consultant)]
    internal static readonly FactKey<string> Journal = new();

    internal static readonly FactKey<string> Remark = new();

    internal static readonly FactKey<string> StockCode = new();
}
