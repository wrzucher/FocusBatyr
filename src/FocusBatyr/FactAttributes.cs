namespace FocusBatyr;

/// <summary>Assigns the floor on which decisions for this fact are written.</summary>
/// <typeparam name="TFloor">The home floor type.</typeparam>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field, Inherited = false)]
public sealed class LivesOnAttribute<TFloor> : Attribute
    where TFloor : IFloor;

/// <summary>Keeps each decision for this fact available in floor reads.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field, Inherited = false)]
public sealed class AccumulatesAttribute : Attribute;

/// <summary>Includes this fact on the automatic desks of the specified specialists.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field, Inherited = false)]
public sealed class SeenByAttribute : Attribute
{
    /// <summary>Includes the fact on every automatic desk.</summary>
    public const string Everyone = "*";

    /// <summary>Specifies the specialists who can see this fact on their automatic desks.</summary>
    /// <param name="who">Specialist names, or <see cref="Everyone"/>.</param>
    public SeenByAttribute(params string[] who)
    {
        Specialists = who;
    }

    internal IReadOnlyList<string> Specialists { get; }
}

/// <summary>Prevents desks on or below this floor from writing to floors above it.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class IsolatedAttribute : Attribute;
