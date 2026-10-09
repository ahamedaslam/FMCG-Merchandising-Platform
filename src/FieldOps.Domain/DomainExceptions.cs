namespace FieldOps.Domain;

/// <summary>
/// A business rule was broken by the request itself (e.g. submitting with unchecked products).
/// Mapped to HTTP 400 by the API's exception handler.
/// </summary>
public class BusinessRuleException : Exception
{
    public BusinessRuleException(string message, IReadOnlyList<string>? details = null)
        : base(message)
    {
        Details = details ?? [];
    }

    /// <summary>Optional itemised problems, e.g. the list of products still unchecked.</summary>
    public IReadOnlyList<string> Details { get; }
}

/// <summary>
/// The action is not valid for the visit's current status (e.g. submitting a cancelled visit).
/// Mapped to HTTP 409 Conflict.
/// </summary>
public class InvalidVisitStateException : Exception
{
    public InvalidVisitStateException(VisitStatus current, string action)
        : base($"Cannot {action} a visit that is {current}.")
    {
        CurrentStatus = current;
    }

    public VisitStatus CurrentStatus { get; }
}
