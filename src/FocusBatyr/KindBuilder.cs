namespace FocusBatyr;

/// <summary>Declares the home floor and options for fact kind <typeparamref name="T"/>.</summary>
public sealed class KindBuilder<T> where T : class
{
    private Type? _homeFloor;
    private bool _accumulates;
    private TimeSpan? _staleAfter;
    private StaleBehavior _staleBehavior = StaleBehavior.NoAction;

    internal KindBuilder() { }

    /// <summary>Sets the home floor for the fact kind.</summary>
    public KindBuilder<T> LivesOn<TFloor>() where TFloor : IFloor
    {
        _homeFloor = typeof(TFloor);
        return this;
    }

    /// <summary>Keeps all entries active when new facts are appended.</summary>
    public KindBuilder<T> Accumulates()
    {
        _accumulates = true;
        return this;
    }

    /// <summary>Sets the period after which an entry is stale.</summary>
    public KindBuilder<T> StaleAfter(TimeSpan period)
    {
        _staleAfter = period;
        return this;
    }

    /// <summary>Treats derived entries as stale when their inputs change.</summary>
    public KindBuilder<T> Cascade()
    {
        _staleBehavior = StaleBehavior.Cascade;
        return this;
    }

    internal FactKind Build() => new(
        _homeFloor ?? throw new FocusConfigurationException($"Fact kind {typeof(T)} needs a home floor."),
        _accumulates,
        _staleAfter,
        _staleBehavior);
}
