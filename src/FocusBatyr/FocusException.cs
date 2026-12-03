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
    internal FocusMissingFactException(Type kind, MissingFact missing)
        : base($"Required fact {kind} is unavailable.{Environment.NewLine}{missing.Format()}") =>
        Missing = missing;

    /// <summary>Gets the trace of why the fact was unavailable.</summary>
    public string Explain => Missing.Format();

    internal MissingFact Missing { get; }
}

internal sealed record MissingFact(string Detail, MissingFact? Cause = null)
{
    internal string Format() => Cause is null ? Detail : Detail + Environment.NewLine + "  " +
        Cause.Format().Replace(Environment.NewLine, Environment.NewLine + "  ", StringComparison.Ordinal);
}
