namespace FocusBatyr;

/// <summary>Reports an error while resolving a fact.</summary>
public class FocusException : InvalidOperationException
{
    internal FocusException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>Reports a cycle in fact computation.</summary>
public sealed class FocusCycleException : FocusException
{
    internal FocusCycleException(string cycle) : base($"Fact dependency cycle: {cycle}.") { }
}

/// <summary>Reports that a required fact could not be obtained.</summary>
public sealed class FocusMissingFactException : FocusException
{
    internal FocusMissingFactException(Type kind, MissingFact missing, string explain)
        : base($"Required fact {kind} is unavailable.{Environment.NewLine}{explain}")
    {
        Missing = missing;
        Explain = explain;
    }

    /// <summary>Gets the trace of why the fact was unavailable.</summary>
    public string Explain { get; }

    internal MissingFact Missing { get; }
}

internal sealed record MissingFact(string Detail, MissingFact? Cause = null,
    Episode? Episode = null, IReadOnlyList<StoredEntry>? Inputs = null);
