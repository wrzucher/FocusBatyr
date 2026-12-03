namespace FocusBatyr;

/// <summary>Reports an invalid FocusBatyr declaration.</summary>
public sealed class FocusConfigurationException : InvalidOperationException
{
    internal FocusConfigurationException(string message) : base(message) { }
}
