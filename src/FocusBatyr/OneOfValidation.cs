using System.Collections;
using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace FocusBatyr;

internal static class OneOfValidation
{
    private static ImmutableDictionary<Type, Shape> shapes = ImmutableDictionary<Type, Shape>.Empty;
    private static ImmutableDictionary<Type, bool> plans = ImmutableDictionary<Type, bool>.Empty;

    internal static bool NeedsValidation(Type type) =>
        ImmutableInterlocked.GetOrAdd(ref plans, type, current => ContainsLimits(current, []));

    internal static async Task<IReadOnlyList<Fact>> ValidateAsync(object value, Func<Type, Task<Fact>> takeSource)
    {
        var check = new Check(takeSource);
        await check.VisitAsync(value).ConfigureAwait(false);
        return check.Sources.Values.ToArray();
    }

    private static bool ContainsLimits(Type type, HashSet<Type> path)
    {
        var shape = GetShape(type);
        if (shape.Limits.Length != 0)
        {
            return true;
        }

        // A recursive generic can construct a different closed type at each step.
        var identity = type.IsConstructedGenericType && !IsFrameworkType(type) ? type.GetGenericTypeDefinition() : type;
        if (!path.Add(identity))
        {
            return false;
        }

        try
        {
            return shape.Elements is { Length: 0 }
                || shape.Elements?.Any(element => MayContainLimits(element, path)) == true
                || shape.Nested.Any(property => MayContainLimits(property.PropertyType, path));
        }
        finally
        {
            path.Remove(identity);
        }
    }

    private static bool MayContainLimits(Type type, HashSet<Type> path)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return IsPolymorphic(type) || ContainsLimits(type, path);
    }

    private static bool MayContainLimits(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return IsPolymorphic(type) || NeedsValidation(type);
    }

    private static bool IsPolymorphic(Type type) =>
        type == typeof(object) || (!type.IsSealed && !type.IsValueType && !IsFrameworkType(type));

    private static Shape GetShape(Type type) => ImmutableInterlocked.GetOrAdd(ref shapes, type, Describe);

    private static Shape Describe(Type type)
    {
        Type[]? elements = null;
        if (type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type))
        {
            elements = type.GetInterfaces().Append(type)
                .Where(candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                .Select(candidate => candidate.GetGenericArguments()[0])
                .Distinct()
                .ToArray();
        }

        if (IsFrameworkType(type))
        {
            return new Shape([], [], elements);
        }

        var properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(property => !IsFrameworkType(property.DeclaringType!))
            .ToArray();
        var limits = new List<Limit>();
        var nested = new List<PropertyInfo>();
        foreach (var property in properties)
        {
            var attribute = property.CustomAttributes.FirstOrDefault(candidate =>
                candidate.AttributeType.IsGenericType
                && candidate.AttributeType.GetGenericTypeDefinition() == typeof(OneOfAttribute<>));
            if (attribute is not null)
            {
                limits.Add(new Limit(property, attribute.AttributeType.GetGenericArguments()[0],
                    (string?)attribute.ConstructorArguments[0].Value));
            }
            else if (property.GetMethod?.IsPublic == true && Readable(property))
            {
                nested.Add(property);
            }
        }

        return new Shape(limits.ToArray(), nested.ToArray(), elements);
    }

    private static bool IsFrameworkType(Type type)
    {
        var assembly = type.Assembly.GetName().Name!;
        return type.Assembly == typeof(object).Assembly
            || assembly.StartsWith("System.", StringComparison.Ordinal)
            || assembly.StartsWith("Microsoft.", StringComparison.Ordinal);
    }

    private static bool Readable(PropertyInfo property) => property.CanRead && property.GetIndexParameters().Length == 0;

    private static string Location(Limit limit) => $"{limit.Property.DeclaringType!.Name}.{limit.Property.Name}";

    private static FocusException Invalid(Limit limit, string reason) => new($"{Location(limit)} has an invalid [OneOf] limit: {reason}.");

    private sealed record Shape(Limit[] Limits, PropertyInfo[] Nested, Type[]? Elements);

    private sealed record Limit(PropertyInfo Property, Type Source, string? Collection);

    private sealed class Check(Func<Type, Task<Fact>> takeSource)
    {
        private readonly HashSet<object> visited = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<(Type Source, string? Collection), IReadOnlyList<string>> lists = [];

        internal Dictionary<Type, Fact> Sources { get; } = [];

        internal async Task VisitAsync(object value)
        {
            var type = value.GetType();
            if (!NeedsValidation(type) || !visited.Add(value))
            {
                return;
            }

            var shape = GetShape(type);
            foreach (var limit in shape.Limits)
            {
                if (limit.Property.PropertyType != typeof(string) || !Readable(limit.Property))
                {
                    throw Invalid(limit, "the property must be a readable string");
                }

                if (limit.Property.GetValue(value) is string selected)
                {
                    var allowed = await GetAllowedAsync(limit).ConfigureAwait(false);
                    if (!allowed.Contains(selected, StringComparer.Ordinal))
                    {
                        throw new FocusException($"{Location(limit)} is '{selected}', allowed: {string.Join(", ", allowed)}.");
                    }
                }
            }

            foreach (var property in shape.Nested)
            {
                if (MayContainLimits(property.PropertyType) && property.GetValue(value) is { } child)
                {
                    await VisitAsync(child).ConfigureAwait(false);
                }
            }

            if (shape.Elements is { } elements && (elements.Length == 0 || elements.Any(MayContainLimits)))
            {
                foreach (var item in (IEnumerable)value)
                {
                    if (item is not null)
                    {
                        await VisitAsync(item).ConfigureAwait(false);
                    }
                }
            }
        }

        private async Task<IReadOnlyList<string>> GetAllowedAsync(Limit limit)
        {
            var key = (limit.Source, limit.Collection);
            if (lists.TryGetValue(key, out var allowed))
            {
                return allowed;
            }

            if (!Sources.TryGetValue(limit.Source, out var fact))
            {
                fact = await takeSource(limit.Source).ConfigureAwait(false);
                Sources.Add(limit.Source, fact);
            }

            var candidates = limit.Source.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(property => Readable(property) && property.PropertyType != typeof(string)
                    && typeof(IEnumerable).IsAssignableFrom(property.PropertyType));
            if (limit.Collection is { } name)
            {
                candidates = candidates.Where(property => property.Name == name);
            }

            var collections = candidates.Take(2).ToArray();
            if (collections.Length != 1 || collections[0].GetValue(fact.Value) is not IEnumerable items)
            {
                throw Invalid(limit, $"'{limit.Source.Name}' must supply one readable collection for the limit");
            }

            var values = new List<string>();
            foreach (var item in items)
            {
                values.Add(ReadKey(item, limit));
            }

            if (values.Count == 0)
            {
                throw Invalid(limit, $"the collection on '{limit.Source.Name}' is empty");
            }

            lists.Add(key, values);
            return values;
        }

        private static string ReadKey(object? item, Limit limit)
        {
            if (item is string text)
            {
                return text;
            }

            var keys = item?.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(property => property.IsDefined(typeof(KeyAttribute), inherit: false)).Take(2).ToArray();
            if (keys is [var property] && property.PropertyType == typeof(string) && Readable(property)
                && property.GetValue(item) is string key)
            {
                return key;
            }

            throw Invalid(limit, $"items on '{limit.Source.Name}' must be strings or have exactly one string [Key] property with a value");
        }
    }
}
