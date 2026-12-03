namespace FocusBatyr;

/// <summary>Identifies a fact entry, including a replaced version.</summary>
public readonly record struct EntryId
{
    /// <summary>Creates an entry ID from its stored value.</summary>
    public EntryId(Guid value) => Value = value;

    /// <summary>Gets the unique value assigned by the store.</summary>
    public Guid Value { get; }
}

/// <summary>A stored version of a fact and its write metadata.</summary>
public sealed class Entry<T> where T : class
{
    internal Entry(T value, string author, DateTimeOffset createdAt)
    {
        Id = new(Guid.NewGuid());
        Value = value;
        Author = author;
        CreatedAt = createdAt;
    }

    /// <summary>Gets the ID used to retrieve this version from the store.</summary>
    public EntryId Id { get; }

    /// <summary>Gets the recorded fact value.</summary>
    public T Value { get; }

    /// <summary>Gets the author recorded for the write.</summary>
    public string Author { get; }

    /// <summary>Gets the UTC timestamp assigned by the store's clock.</summary>
    public DateTimeOffset CreatedAt { get; }
}
