namespace FocusBatyr;

/// <summary>Limits a string property to values in a source fact on the writer's desk.</summary>
/// <typeparam name="TSource">The source fact's value type.</typeparam>
/// <param name="collection">The collection property to read when the source has several collections.</param>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class OneOfAttribute<TSource>(string? collection = null) : Attribute
{
    /// <summary>Gets the source collection property's name, if specified.</summary>
    public string? Collection { get; } = collection;
}
