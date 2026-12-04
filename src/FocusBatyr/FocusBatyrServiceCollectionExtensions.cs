using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FocusBatyr;

/// <summary>Registers FocusBatyr services in a dependency injection container.</summary>
public static class FocusBatyrServiceCollectionExtensions
{
    /// <summary>Registers a singleton <see cref="ScopeStore"/> that discovers services and validates declarations when first resolved.</summary>
    public static IServiceCollection AddFocusBatyr(this IServiceCollection services, Action<FocusBatyrBuilder> configure)
    {
        var builder = new FocusBatyrBuilder();
        configure(builder);
        var methods = new ServiceDiscovery(services, builder.GetAssemblyMethods());

        services.TryAddSingleton(TimeProvider.System);
        return services.AddSingleton(provider =>
            new ScopeStore(builder.Build(methods), provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<IServiceScopeFactory>()));
    }
}
