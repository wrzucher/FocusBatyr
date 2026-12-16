namespace FocusBatyr;

/// <summary>Declares that a fact kind lives in the calling provider's local area instead of on a floor.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
public sealed class LocalAttribute : Attribute
{
    /// <summary>Declares the fact kind as call-local: it has no home floor.</summary>
    public LocalAttribute() { }
}

/// <summary>Declares the home floor for a fact kind.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
public sealed class LivesOnAttribute<TFloor> : Attribute where TFloor : IFloor
{
    /// <summary>Declares <typeparamref name="TFloor"/> as the fact kind's home floor.</summary>
    public LivesOnAttribute() { }
}

/// <summary>Declares that a kind keeps all entries active when new facts are appended.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
public sealed class AccumulatesAttribute : Attribute
{
    /// <summary>Declares that appending a fact keeps earlier entries of the kind active.</summary>
    public AccumulatesAttribute() { }
}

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

internal sealed record FactKind(Type? HomeFloor, bool Accumulates, TimeSpan? StaleAfter, StaleBehavior StaleBehavior)
{
    internal bool Local => HomeFloor is null;
}
