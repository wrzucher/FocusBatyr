using System.Reflection;

namespace FocusBatyr;

/// <summary>Collects floor and fact-kind declarations for a FocusBatyr store.</summary>
public sealed class FocusBatyrBuilder
{
    private readonly HashSet<Type> _floors = [];
    private readonly HashSet<Type> _attributedKinds = [];
    private readonly Dictionary<Type, FactKind> _fluentKinds = [];

    internal FocusBatyrBuilder() { }

    /// <summary>Registers closed floor types declared in the assembly containing <typeparamref name="T"/>.</summary>
    public FocusBatyrBuilder FloorsFromAssemblyOf<T>()
    {
        _floors.UnionWith(typeof(T).Assembly.GetTypes()
            .Where(type => !type.ContainsGenericParameters && typeof(IFloor).IsAssignableFrom(type) && type != typeof(IFloor)));
        return this;
    }

    /// <summary>Registers closed fact kinds declared by attributes in the assembly containing <typeparamref name="T"/>.</summary>
    public FocusBatyrBuilder FactsFromAssemblyOf<T>()
    {
        _attributedKinds.UnionWith(typeof(T).Assembly.GetTypes()
            .Where(type => !type.ContainsGenericParameters && type.GetCustomAttributesData()
                .Any(attribute => IsKindAttribute(attribute.AttributeType))));
        return this;
    }

    /// <summary>Declares the home floor and options for <typeparamref name="T"/>.</summary>
    public FocusBatyrBuilder Kind<T>(Action<KindBuilder<T>> declare) where T : class
    {
        var builder = new KindBuilder<T>();
        declare(builder);
        var type = typeof(T);
        var kind = builder.Build();
        if (_fluentKinds.TryGetValue(type, out var previous) && previous != kind)
        {
            throw new FocusConfigurationException($"Fact kind {type} has conflicting fluent declarations.");
        }

        _fluentKinds[type] = kind;
        return this;
    }

    internal FocusConfiguration Build()
    {
        var parents = _floors.ToDictionary(floor => floor, ParentOf);
        foreach (var (floor, parent) in parents)
        {
            if (parent is not null && !parents.ContainsKey(parent))
            {
                throw new FocusConfigurationException($"Floor {floor} declares unregistered parent {parent}.");
            }
        }

        foreach (var floor in parents.Keys)
        {
            var path = new List<Type>();
            for (Type? step = floor; step is not null; step = parents[step])
            {
                if (path.Contains(step))
                {
                    throw new FocusConfigurationException($"Floor cycle {string.Join(" -> ", path.Append(step))}.");
                }

                path.Add(step);
            }
        }

        var kinds = new Dictionary<Type, FactKind>();
        foreach (var type in _attributedKinds.Union(_fluentKinds.Keys))
        {
            var attributed = ReadKind(type);
            var fluent = _fluentKinds.GetValueOrDefault(type);
            if (attributed is not null && fluent is not null && attributed != fluent)
            {
                throw new FocusConfigurationException(
                    $"Fact kind {type} has conflicting attribute and fluent declarations for {attributed.HomeFloor} and {fluent.HomeFloor}.");
            }

            var kind = (fluent ?? attributed)!;
            if (!parents.ContainsKey(kind.HomeFloor))
            {
                throw new FocusConfigurationException($"Fact kind {type} declares unregistered home floor {kind.HomeFloor}.");
            }

            kinds.Add(type, kind);
        }

        foreach (var group in kinds.Keys.GroupBy(type => type.Name, StringComparer.Ordinal))
        {
            var first = group.First();
            var other = group.FirstOrDefault(type => type.Namespace != first.Namespace);
            if (other is not null)
            {
                throw new FocusConfigurationException($"Fact kinds {first} and {other} share the simple name {group.Key}.");
            }
        }

        return new(parents, kinds);
    }

    private static Type? ParentOf(Type floor)
    {
        var parents = floor.GetInterfaces().Where(type => IsGeneric(type, typeof(IFloor<>)))
            .Select(type => type.GetGenericArguments()[0]).ToArray();
        return parents.Length switch
        {
            0 => null,
            1 => parents[0],
            _ => throw new FocusConfigurationException($"Floor {floor} declares multiple parents {string.Join(", ", parents.AsEnumerable())}.")
        };
    }

    private static FactKind? ReadKind(Type type)
    {
        var attributes = type.GetCustomAttributesData().Where(attribute => IsKindAttribute(attribute.AttributeType)).ToArray();
        if (attributes.Length == 0)
        {
            return null;
        }

        var homes = attributes.Where(attribute => IsGeneric(attribute.AttributeType, typeof(LivesOnAttribute<>)))
            .Select(attribute => attribute.AttributeType.GetGenericArguments()[0]).ToArray();
        if (homes.Length == 0)
        {
            throw new FocusConfigurationException($"Fact kind {type} needs a home floor.");
        }

        if (homes.Length > 1)
        {
            throw new FocusConfigurationException($"Fact kind {type} declares multiple home floors {string.Join(", ", homes.AsEnumerable())}.");
        }

        var staleAfter = type.GetCustomAttribute<StaleAfterAttribute>();
        return new(homes[0], type.IsDefined(typeof(AccumulatesAttribute)),
            staleAfter is null ? null : TimeSpan.FromSeconds(staleAfter.Seconds),
            type.GetCustomAttribute<StaleBehaviorAttribute>()?.Behavior ?? StaleBehavior.NoAction);
    }

    private static bool IsKindAttribute(Type type) =>
        IsGeneric(type, typeof(LivesOnAttribute<>)) || type == typeof(AccumulatesAttribute) ||
        type == typeof(StaleAfterAttribute) || type == typeof(StaleBehaviorAttribute);

    private static bool IsGeneric(Type type, Type definition) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == definition;
}

internal sealed record FocusConfiguration(
    IReadOnlyDictionary<Type, Type?> Parents,
    IReadOnlyDictionary<Type, FactKind> Kinds);
