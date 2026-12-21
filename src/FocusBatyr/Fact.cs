namespace FocusBatyr;

/// <summary>A recorded fact and its original inputs.</summary>
public class Fact
{
    internal Fact(Guid id, string name, object? value, string? author, DateTimeOffset createdAt, IReadOnlyList<Fact> basedOn)
    {
        Id = id;
        Name = name;
        Value = value;
        Author = author;
        CreatedAt = createdAt;
        BasedOn = basedOn;
    }

    /// <summary>Gets the identity of this version, or <see cref="Guid.Empty"/> for an empty input slot.</summary>
    public Guid Id { get; }

    /// <summary>Gets the fact's name.</summary>
    public string Name { get; }

    /// <summary>Gets the value, which can be null for a recorded decision.</summary>
    public object? Value { get; }

    /// <summary>Gets the specialist who wrote the fact, if it was written at a desk.</summary>
    public string? Author { get; }

    /// <summary>Gets the time the fact was created.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>Gets the inputs recorded when the fact was written, including named empty slots.</summary>
    public IReadOnlyList<Fact> BasedOn { get; }

    internal static Fact EmptySlot(string name) => new(Guid.Empty, name, null, null, default, []);

    internal Fact WithoutInputs() => BasedOn.Count == 0 ? this : new Fact(Id, Name, Value, Author, CreatedAt, []);

    internal Fact<T> As<T>()
    {
        if (this is Fact<T> typed)
        {
            return typed;
        }

        if (Value is T value)
        {
            return new Fact<T>(Id, Name, value, Author, CreatedAt, BasedOn);
        }

        if (Value is null && default(T) is null)
        {
            return new Fact<T>(Id, Name, default, Author, CreatedAt, BasedOn);
        }

        throw new FocusException($"Fact '{Name}' does not have a value of type '{typeof(T).Name}'.");
    }
}

/// <summary>A fact with a typed value.</summary>
/// <typeparam name="T">The value type.</typeparam>
public sealed class Fact<T> : Fact
{
    internal Fact(Guid id, string name, T? value, string? author, DateTimeOffset createdAt, IReadOnlyList<Fact> basedOn)
        : base(id, name, value, author, createdAt, basedOn)
    {
    }

    /// <summary>Gets the typed value.</summary>
    public new T? Value => (T?)base.Value;
}
