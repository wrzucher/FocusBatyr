namespace FocusBatyr;

/// <summary>Reports a violation of a FocusBatyr rule.</summary>
public sealed class FocusException : Exception
{
    /// <summary>Creates a FocusBatyr exception with the reason for the failure.</summary>
    /// <param name="message">The reason for the failure.</param>
    public FocusException(string message)
        : base(message)
    {
    }
}
