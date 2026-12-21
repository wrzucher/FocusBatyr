using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace FocusBatyr;

/// <summary>Registers FocusBatyr in a dependency injection container.</summary>
public static class FocusBatyrServiceCollectionExtensions
{
    /// <summary>Registers the root scope and discovers fact descriptions when it is resolved.</summary>
    /// <param name="services">The application's service collection.</param>
    /// <param name="assemblies">Assemblies containing floor types and attributed fact types and key fields.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddFocusBatyr(this IServiceCollection services, params Assembly[] assemblies)
    {
        var types = assemblies.Distinct().SelectMany(assembly => assembly.GetTypes()).ToArray();
        var floorNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in types.Where(type => !type.IsAbstract && typeof(IFloor).IsAssignableFrom(type)))
        {
            if (!floorNames.Add(type.Name))
            {
                throw new FocusException($"Floor name '{type.Name}' is used by more than one type.");
            }
        }

        return services.AddSingleton(provider =>
        {
            var root = new Scope(provider.GetService<IFactStore>() ?? new MemoryFactStore(), provider.GetService<IFactResolver>());
            foreach (var type in types.Where(type => !type.ContainsGenericParameters))
            {
                Declare(root, type);
                const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
                foreach (var field in type.GetFields(flags).Where(field => typeof(FactKey).IsAssignableFrom(field.FieldType)))
                {
                    Declare(root, field);
                }
            }

            return root;
        });
    }

    private static void Declare(Scope root, MemberInfo member)
    {
        var home = member.CustomAttributes
            .Select(attribute => attribute.AttributeType)
            .FirstOrDefault(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(LivesOnAttribute<>))
            ?.GetGenericArguments()[0];
        var accumulates = member.IsDefined(typeof(AccumulatesAttribute), inherit: false);
        var seenBy = member.GetCustomAttribute<SeenByAttribute>(inherit: false)?.Specialists;
        if (home is null && !accumulates && seenBy is null)
        {
            return;
        }

        var name = member is FieldInfo field ? ((FactKey)field.GetValue(null)!).Name : member.Name;
        root.Declare(name, home, accumulates ? true : null, seenBy);
    }
}
