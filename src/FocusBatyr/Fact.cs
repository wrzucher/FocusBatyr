using System.Collections.Immutable;
using System.Reflection;

namespace FocusBatyr;

/// <summary>Identifies one version, or a named empty slot when the ID is empty.</summary>
public readonly record struct FactRef(Guid Id, string Name);

/// <summary>Describes a recorded version without exposing an untyped value.</summary>
public abstract class Fact
{
    private protected Fact(FactRef version, string? author, DateTimeOffset createdAt, IReadOnlyList<FactRef> basedOn)
    {
        Ref = version;
        Author = author;
        CreatedAt = createdAt;
        if (basedOn is null)
        {
            throw new FocusException($"Fact '{version.Name}' requires a list of direct inputs.");
        }

        BasedOn = basedOn.ToImmutableArray();
        foreach (var input in BasedOn)
        {
            if (string.IsNullOrWhiteSpace(input.Name) || input.Id == version.Id)
            {
                throw new FocusException($"Fact '{version.Name}' has an unnamed or self-referencing input.");
            }
        }
    }

    /// <summary>Gets the identity of this version.</summary>
    public Guid Id => Ref.Id;

    /// <summary>Gets the fact's name.</summary>
    public string Name => Ref.Name;

    /// <summary>Gets a reference to the exact version.</summary>
    public FactRef Ref { get; }

    /// <summary>Gets the specialist who wrote the fact, if it was written at a desk.</summary>
    public string? Author { get; }

    /// <summary>Gets the creation time of this version.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>Gets direct inputs, including named empty slots. Reading them never loads their values.</summary>
    public IReadOnlyList<FactRef> BasedOn { get; }

    internal abstract Type ValueType { get; }
    internal abstract bool HasValue { get; }
    internal abstract bool SameValue(Fact other);
    internal abstract object? ReadProperty(PropertyInfo property);
    internal abstract Card AsCard(Desk owner);

    internal static Fact EmptySlot(string name) => new Missing(name);

    internal Fact<T> As<T>() => this as Fact<T>
        ?? throw new FocusException($"Fact '{Name}' does not have a value of type '{typeof(T).Name}'.");

    private sealed class Missing(string name) : Fact(new FactRef(Guid.Empty, name), null, default, [])
    {
        internal override Type ValueType => typeof(void);
        internal override bool HasValue => false;
        internal override bool SameValue(Fact other) => other is Missing;
        internal override object? ReadProperty(PropertyInfo property) => null;
        internal override Card AsCard(Desk owner) => throw new FocusException($"Empty slot '{Name}' has no card.");
    }
}

/// <summary>A fact with a typed value.</summary>
/// <typeparam name="T">The value type.</typeparam>
public sealed class Fact<T> : Fact
{
    internal Fact(Guid id, string name, T? value, string? author, DateTimeOffset createdAt, IReadOnlyList<FactRef> basedOn)
        : base(new FactRef(id, name), author, createdAt, basedOn)
    {
        FactKey.Validate(name, typeof(T));
        if (id == Guid.Empty)
        {
            throw new FocusException($"Fact '{name}' must have a non-empty version ID.");
        }

        Value = value;
    }

    /// <summary>Gets the typed value, which can be null for a recorded decision.</summary>
    public T? Value { get; }

    /// <summary>Restores an existing version and its direct inputs without creating a new decision.</summary>
    public static Fact<T> Restore(
        FactRef version, T? value, string? author, DateTimeOffset createdAt, IReadOnlyList<FactRef> basedOn) =>
        new(version.Id, version.Name, value, author, createdAt, basedOn);

    internal override Type ValueType => typeof(T);
    internal override bool HasValue => Value is not null;
    internal override bool SameValue(Fact other) =>
        other is Fact<T> typed && EqualityComparer<T>.Default.Equals(Value, typed.Value);
    internal override object? ReadProperty(PropertyInfo property) => Value is null ? null : property.GetValue(Value);
    internal override Card AsCard(Desk owner) => Value is null
        ? throw new FocusException($"Fact '{Name}' has no value to display.")
        : new Card<T>(owner, Name, Value, null, [this], [Ref]);
}
