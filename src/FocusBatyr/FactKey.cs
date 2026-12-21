using System.Runtime.CompilerServices;

namespace FocusBatyr;

/// <summary>Identifies a fact by name and value type.</summary>
public class FactKey
{
    internal FactKey(string name, Type type)
    {
        Name = name;
        Type = type;
    }

    /// <summary>Gets the fact's name.</summary>
    public string Name { get; }

    /// <summary>Gets the fact's value type.</summary>
    public Type Type { get; }

    /// <summary>Uses a type's name as its fact name.</summary>
    /// <param name="type">The type of the fact's value.</param>
    public static implicit operator FactKey(Type type) => new(type.Name, type);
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
