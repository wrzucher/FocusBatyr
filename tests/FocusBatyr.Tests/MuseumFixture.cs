using Microsoft.Extensions.DependencyInjection;

namespace FocusBatyr.Tests;

internal sealed class Museum : IFloor;
internal sealed class Exhibit : IFloor<Museum>;
internal sealed class ArchiveRoom : IFloor<Museum>;
internal sealed class Turn : IFloor<Exhibit>;

[LivesOn<Museum>]
internal sealed record Label(string Text);

[LivesOn<Exhibit>, Accumulates]
internal sealed record CatalogNote(string Text);

[LivesOn<Exhibit>, StaleAfter(60), StaleBehavior(StaleBehavior.Cascade)]
internal sealed record ConservationStatus(string Text);

internal sealed class MuseumClock(DateTimeOffset now) : TimeProvider
{
    internal DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

internal static class MuseumFixture
{
    internal static ServiceProvider BuildServices(
        Action<FocusBatyrBuilder>? configure = null,
        TimeProvider? clock = null)
    {
        var collection = new ServiceCollection();
        if (clock is not null)
        {
            collection.AddSingleton(clock);
        }

        collection.AddFocusBatyr(builder =>
        {
            builder.FloorsFromAssemblyOf<Museum>().FactsFromAssemblyOf<Label>();
            configure?.Invoke(builder);
        });
        return collection.BuildServiceProvider();
    }

    internal static void ResolveStore(Action<FocusBatyrBuilder> configure)
    {
        using var services = BuildServices(configure);
        services.GetRequiredService<ScopeStore>();
    }
}
