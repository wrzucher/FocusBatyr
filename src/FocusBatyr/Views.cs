namespace FocusBatyr;

/// <summary>Marks a view whose projections define what its consumers can read.</summary>
public interface IView { }

/// <summary>Marks a service method as a fact provider that reads through <typeparamref name="TView"/>.</summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class ProvidesAttribute<TView> : Attribute where TView : IView
{
    /// <summary>Marks a method as a provider for the specified view.</summary>
    public ProvidesAttribute() { }
}

/// <summary>Marks a service method as a projection for <typeparamref name="TView"/>.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
public sealed class ProjectsAttribute<TView> : Attribute where TView : IView
{
    /// <summary>Marks a method as a projection for the specified view.</summary>
    public ProjectsAttribute() { }

    /// <summary>Gets or sets the projection's order among texts with the same home floor.</summary>
    public int Order { get; set; }
}

/// <summary>Text shown for a fact in a view.</summary>
public abstract class Text
{
    internal Text(string value, Type factType) => (Value, FactType) = (value, factType);

    /// <summary>Gets the text shown in the view.</summary>
    public string Value { get; }

    /// <summary>Gets the kind of the source fact.</summary>
    public Type FactType { get; }
}

/// <summary>Text shown for a fact of kind <typeparamref name="TFact"/>.</summary>
public sealed class Text<TFact> : Text where TFact : class
{
    /// <summary>Creates the text shown for a fact of the specified kind.</summary>
    public Text(string value) : base(value, typeof(TFact)) { }
}

/// <summary>Reads facts through the projections declared for <typeparamref name="TView"/>.</summary>
public interface IFacts<TView> where TView : IView
{
    /// <summary>Projects a stored single value, or returns <see langword="null"/> when absent.</summary>
    Task<T?> ReadAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Projects a stored single entry, including a stale entry.</summary>
    Task<Entry<T>?> ReadEntryAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Projects stored accumulating entries in floor and append order.</summary>
    Task<IReadOnlyList<Entry<T>>> ReadAllAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Projects a single value, computing the source when needed, or returns <see langword="null"/> when absent.</summary>
    Task<T?> ResolveAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Projects a single value, computing the source when needed, or throws if it is unavailable.</summary>
    Task<T> ResolveRequiredAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Projects a single entry, computing the source when needed, or throws if it is unavailable.</summary>
    Task<Entry<T>> ResolveRequiredEntryAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Projects stored accumulating entries and records a view episode without running a fact provider.</summary>
    Task<IReadOnlyList<Entry<T>>> GetAllAsync<T>(CancellationToken ct = default) where T : class;

    /// <summary>Projects text from stored facts, including stale facts.</summary>
    Task<IReadOnlyList<Text>> ReadTextsAsync(CancellationToken ct = default);

    /// <summary>Computes missing or stale facts as needed and projects their text.</summary>
    Task<IReadOnlyList<Text>> ResolveTextsAsync(CancellationToken ct = default);
}
