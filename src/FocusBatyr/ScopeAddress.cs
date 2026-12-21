using System.Collections.Immutable;

namespace FocusBatyr;

/// <summary>Identifies a floor by the names and keys from the top floor to that floor.</summary>
public sealed class ScopeAddress : IEquatable<ScopeAddress>
{
    private readonly ImmutableArray<(string Name, string Key)> floors;
    private readonly string text;

    private ScopeAddress(ImmutableArray<(string Name, string Key)> floors, string text)
    {
        this.floors = floors;
        this.text = text;
    }

    /// <summary>Gets the floor names and keys in order from the top floor.</summary>
    public IReadOnlyList<(string Name, string Key)> Floors => floors;

    internal static ScopeAddress Root { get; } = new([], string.Empty);

    internal ScopeAddress Child(string name, string key)
    {
        var step = $"{Uri.EscapeDataString(name)}:{Uri.EscapeDataString(key)}";
        return new ScopeAddress(floors.Add((name, key)), text.Length == 0 ? step : $"{text}/{step}");
    }

    /// <summary>Returns the canonical address with escaped names and keys.</summary>
    public override string ToString() => text;

    /// <inheritdoc/>
    public bool Equals(ScopeAddress? other) => other is not null && StringComparer.Ordinal.Equals(text, other.text);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ScopeAddress address && Equals(address);

    /// <inheritdoc/>
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(text);
}
