namespace FieldOps.Domain;

/// <summary>
/// The business view of a visit, derived from the stored status plus the planned date.
/// Exactly one state applies to every visit, so Pending + InProgress + Overdue + Submitted
/// always equals the total of non-cancelled visits (Phase 1, dashboard metric definitions).
/// Every screen and the dashboard classify visits with this one rule.
/// </summary>
public enum VisitState
{
    /// <summary>Assigned, and the planned day is today or later.</summary>
    Pending,

    /// <summary>Started, and the planned day is today or later.</summary>
    InProgress,

    /// <summary>Assigned or started, and the planned day has passed (never stored).</summary>
    Overdue,

    Submitted,

    Cancelled
}

public static class VisitStates
{
    public static VisitState Classify(VisitStatus status, DateOnly plannedDate, DateOnly today) => status switch
    {
        VisitStatus.Submitted => VisitState.Submitted,
        VisitStatus.Cancelled => VisitState.Cancelled,
        _ when plannedDate < today => VisitState.Overdue,
        VisitStatus.InProgress => VisitState.InProgress,
        _ => VisitState.Pending
    };
}
