namespace FocusBatyr;

/// <summary>Declares the home floor for a fact kind.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
public sealed class LivesOnAttribute<TFloor> : Attribute where TFloor : IFloor;

/// <summary>Declares that a kind keeps all entries active when new facts are appended.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
public sealed class AccumulatesAttribute : Attribute;

/// <summary>Declares the period after which an entry of the kind is stale.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
public sealed class StaleAfterAttribute : Attribute
{
    /// <summary>Declares a staleness period in seconds.</summary>
    public StaleAfterAttribute(int seconds) => Seconds = seconds;

    internal int Seconds { get; }
}

/// <summary>Specifies how changes to input facts affect a derived fact.</summary>
public enum StaleBehavior
{
    /// <summary>Leaves the derived fact unchanged.</summary>
    NoAction,

    /// <summary>Treats the derived fact as stale.</summary>
    Cascade
}

/// <summary>Declares the kind's response to changes in its input facts.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
public sealed class StaleBehaviorAttribute : Attribute
{
    /// <summary>Declares the specified behavior for input changes.</summary>
    public StaleBehaviorAttribute(StaleBehavior behavior) => Behavior = behavior;

    internal StaleBehavior Behavior { get; }
}

internal sealed record FactKind(Type HomeFloor, bool Accumulates, TimeSpan? StaleAfter, StaleBehavior StaleBehavior);
