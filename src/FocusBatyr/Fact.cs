namespace FocusBatyr;

/// <summary>Identifies a runtime-named fact with a specific value type.</summary>
/// <typeparam name="T">The fact's value type.</typeparam>
public readonly struct Fact<T> where T : class
{
    private readonly string? _name;

    /// <summary>Creates a named fact handle with a case-sensitive ordinal name.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or contains only whitespace.</exception>
    public Fact(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _name = name;
    }

    /// <summary>Gets the runtime name of the fact.</summary>
    /// <exception cref="InvalidOperationException">The handle is the default value.</exception>
    public string Name => _name ?? throw new InvalidOperationException("Construct the fact with a name before use.");
}
