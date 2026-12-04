using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FocusBatyr;

internal sealed record AttributedServiceMethod(MethodInfo Method, CustomAttributeData Attribute)
{
    internal bool IsProjection => Attribute.AttributeType.IsGenericType &&
        Attribute.AttributeType.GetGenericTypeDefinition() == typeof(ProjectsAttribute<>);

    internal Type? View => Attribute.AttributeType.IsGenericType ? Attribute.AttributeType.GenericTypeArguments[0] : null;

    internal static IEnumerable<AttributedServiceMethod> On(Type type)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var method in type.GetMethods(flags))
        {
            foreach (var attribute in method.GetCustomAttributesData())
            {
                var attributeType = attribute.AttributeType;
                var definition = attributeType.IsGenericType ? attributeType.GetGenericTypeDefinition() : attributeType;
                if (definition == typeof(ProvidesAttribute) || definition == typeof(ProvidesAttribute<>) ||
                    definition == typeof(ProjectsAttribute<>))
                {
                    yield return new(method, attribute);
                }
            }
        }
    }
}

internal sealed record RegisteredServiceMethod(AttributedServiceMethod Declaration, Func<IServiceProvider, object> Resolve);

internal sealed class ServiceDiscovery
{
    private readonly IServiceCollection _services;
    private readonly AttributedServiceMethod[] _assemblyMethods;
    private readonly HashSet<ServiceDescriptor> _assemblyRegistrations = [];

    internal ServiceDiscovery(IServiceCollection services, IEnumerable<AttributedServiceMethod> assemblyMethods)
    {
        _services = services;
        _assemblyMethods = assemblyMethods.ToArray();
        foreach (var type in _assemblyMethods.Where(item => ServiceMethod.IsInstanceMethod(item.Method))
            .Select(item => item.Method.DeclaringType!).Distinct())
        {
            var count = services.Count;
            services.TryAddScoped(type);
            if (services.Count != count)
            {
                _assemblyRegistrations.Add(services[count]);
            }
        }
    }

    internal IEnumerable<RegisteredServiceMethod> Find()
    {
        var lastByService = _services.Where(descriptor => !descriptor.IsKeyedService)
            .GroupBy(descriptor => descriptor.ServiceType)
            .ToDictionary(group => group.Key, group => group.Last());
        var registrations = _services
            .Select(descriptor => (Descriptor: descriptor, Implementation: ImplementationOf(descriptor)))
            .Where(item => item.Implementation is not null)
            .GroupBy(item => item.Implementation!, item => item.Descriptor);
        var discovered = new HashSet<Type>();
        foreach (var group in registrations)
        {
            var implementation = group.Key;
            var methods = group.All(_assemblyRegistrations.Contains)
                ? _assemblyMethods.Where(method => method.Method.DeclaringType == implementation).ToArray()
                : AttributedServiceMethod.On(implementation).ToArray();
            if (methods.Length == 0)
            {
                continue;
            }

            var unsupported = group.FirstOrDefault(descriptor => descriptor.IsKeyedService ||
                descriptor.ServiceType.ContainsGenericParameters || implementation.ContainsGenericParameters);
            if (unsupported is not null)
            {
                throw new FocusConfigurationException($"FocusBatyr cannot use the open generic or keyed registration {unsupported}.");
            }

            var available = group.Where(descriptor => lastByService[descriptor.ServiceType] == descriptor);
            var registration = available.LastOrDefault(descriptor => !_assemblyRegistrations.Contains(descriptor))
                ?? available.LastOrDefault();
            if (registration is null)
            {
                var shadowed = group.Last();
                var later = lastByService[shadowed.ServiceType];
                throw new FocusConfigurationException(
                    $"FocusBatyr cannot resolve implementation {implementation}: registration {shadowed} is shadowed by {later}.");
            }

            discovered.Add(implementation);
            var service = registration.ServiceType;
            foreach (var method in methods)
            {
                yield return new(method, provider => provider.GetRequiredService(service));
            }
        }

        foreach (var method in _assemblyMethods)
        {
            var type = method.Method.DeclaringType!;
            if (!discovered.Contains(type))
            {
                yield return new(method, provider => provider.GetRequiredService(type));
            }
        }
    }

    private static Type? ImplementationOf(ServiceDescriptor descriptor)
    {
        var implementation = descriptor.IsKeyedService
            ? descriptor.KeyedImplementationType ?? descriptor.KeyedImplementationInstance?.GetType()
            : descriptor.ImplementationType ?? descriptor.ImplementationInstance?.GetType();
        return implementation ?? (descriptor.ServiceType.IsClass ? descriptor.ServiceType : null);
    }
}
