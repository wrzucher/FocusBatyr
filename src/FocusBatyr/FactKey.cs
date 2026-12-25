using System.Collections;
using System.Dynamic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Runtime.CompilerServices;

namespace FocusBatyr;

/// <summary>Identifies a fact by name and value type.</summary>
public class FactKey
{
    internal FactKey(string name, Type type)
    {
        Validate(name, type);
        Name = name;
        Type = type;
    }

    internal static void Validate(string name, Type type)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new FocusException("A fact name is required.");
        }

        if (!IsValueTypeAllowed(type))
        {
            throw new FocusException($"Fact '{name}' requires a specific value type, not '{type.Name}'.");
        }
    }

    // Check the declared shape of the key. Domain members belong to the application's schema.
    private static bool IsValueTypeAllowed(Type type)
    {
        if (type == typeof(object) || type == typeof(void) || type.ContainsGenericParameters ||
            type.IsByRefLike || type.IsByRef || type.IsPointer || type.IsFunctionPointer ||
            type == typeof(JsonElement) || type == typeof(JsonDocument) || typeof(JsonNode).IsAssignableFrom(type) ||
            typeof(IDynamicMetaObjectProvider).IsAssignableFrom(type) || typeof(ITuple).IsAssignableFrom(type) ||
            typeof(Fact).IsAssignableFrom(type) || typeof(Card).IsAssignableFrom(type) ||
            typeof(IDictionary).IsAssignableFrom(type) || IsDictionary(type) || type.GetInterfaces().Any(IsDictionary))
        {
            return false;
        }

        return type.IsArray ? IsValueTypeAllowed(type.GetElementType()!) :
            !type.IsGenericType || type.GetGenericArguments().All(IsValueTypeAllowed);
    }

    private static bool IsDictionary(Type type) => type.IsGenericType &&
        (type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>) ||
         type.GetGenericTypeDefinition() == typeof(IDictionary<,>));

    /// <summary>Gets the fact's name.</summary>
    public string Name { get; }

    /// <summary>Gets the fact's value type.</summary>
    public Type Type { get; }

    /// <summary>Uses a type's name as its fact name.</summary>
    /// <param name="type">The type of the fact's value.</param>
    public static implicit operator FactKey(Type type) => type is null
        ? throw new FocusException("A fact key requires a type.")
        : new(type.Name, type);
}

/// <summary>Identifies a named fact with a typed value.</summary>
/// <typeparam name="T">The value type.</typeparam>
public sealed class FactKey<T> : FactKey
{
    /// <summary>Creates a fact key. A field initializer can supply its name implicitly.</summary>
    /// <param name="name">The fact name.</param>
    public FactKey([CallerMemberName] string name = "")
        : base(name, typeof(T))
    {
    }
}
