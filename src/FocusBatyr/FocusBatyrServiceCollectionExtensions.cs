using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FocusBatyr;

/// <summary>Registers FocusBatyr services in a dependency injection container.</summary>
public static class FocusBatyrServiceCollectionExtensions
{
    /// <summary>Validates the declarations and registers a singleton <see cref="ScopeStore"/>.</summary>
    public static IServiceCollection AddFocusBatyr(this IServiceCollection services, Action<FocusBatyrBuilder> configure)
    {
        var builder = new FocusBatyrBuilder();
        configure(builder);
        var configuration = builder.Build();
        foreach (var service in configuration.Providers.Values.Select(provider => provider.ServiceType).Distinct())
        {
            services.TryAddScoped(service);
        }

        services.TryAddSingleton(TimeProvider.System);
        return services.AddSingleton(provider =>
            new ScopeStore(configuration, provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<IServiceScopeFactory>()));
    }
}
