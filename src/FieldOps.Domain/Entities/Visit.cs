namespace FieldOps.Domain.Entities;

/// <summary>
/// One planned trip by one employee to one store on one date. This is the aggregate root:
/// product checks and issues are only changed through methods on Visit, so the lifecycle
/// rules (BR-5 to BR-11) live in one place.
///
/// Rules that need the database (store/employee active, duplicates, ownership) are checked
/// by the service before calling these methods.
/// </summary>
public class Visit : ITimestamped
{
    private readonly List<VisitProductCheck> _productChecks = [];
    private readonly List<VisitIssue> _issues = [];

    public int Id { get; private set; }

    public int StoreId { get; private set; }
    public Store Store { get; private set; } = null!;

    /// <summary>ApplicationUser.Id of the assigned field employee.</summary>
    public Guid EmployeeId { get; private set; }

    /// <summary>A business day in Saudi time, not an instant.</summary>
    public DateOnly PlannedDate { get; private set; }

    public string? Instructions { get; private set; }
    public VisitStatus Status { get; private set; }

    /// <summary>The employee's general observations for the whole visit.</summary>
    public string? EmployeeNotes { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public string? CancellationReason { get; private set; }
    public Guid? CancelledById { get; private set; }

    public Guid CreatedById { get; private set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Maps to PostgreSQL's xmin system column. Used for optimistic concurrency.</summary>
    public uint Version { get; private set; }

    public IReadOnlyCollection<VisitProductCheck> ProductChecks => _productChecks.AsReadOnly();
    public IReadOnlyCollection<VisitIssue> Issues => _issues.AsReadOnly();

    private Visit() { } // for EF Core

    // ───────────────────────────── Manager actions ─────────────────────────────

    public static Visit Create(
        int storeId,
        Guid employeeId,
        DateOnly plannedDate,
        string? instructions,
        IEnumerable<int> productIds,
        Guid createdById,
        DateOnly today)
    {
        var products = productIds.Distinct().ToList();
        if (products.Count == 0)
            throw new BusinessRuleException("A visit must include at least one product to check."); // BR-4

        EnsureNotInPast(plannedDate, today); // BR-2

        var visit = new Visit
        {
            StoreId = storeId,
            EmployeeId = employeeId,
            PlannedDate = plannedDate,
            Instructions = string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim(),
            Status = VisitStatus.Assigned,
            CreatedById = createdById
        };
        visit._productChecks.AddRange(products.Select(id => new VisitProductCheck(id)));
        return visit;
    }

    /// <summary>BR-5: only while Assigned.</summary>
    public void Reschedule(DateOnly newDate, DateOnly today)
    {
        EnsureStatus(VisitStatus.Assigned, "reschedule");
        EnsureNotInPast(newDate, today);
        PlannedDate = newDate;
    }

    /// <summary>BR-5: only while Assigned. The service checks the new employee is active and not double-booked.</summary>
    public void Reassign(Guid newEmployeeId)
    {
        EnsureStatus(VisitStatus.Assigned, "reassign");
        EmployeeId = newEmployeeId;
    }

    /// <summary>BR-11: from Assigned or In Progress, with a reason.</summary>
    public void Cancel(string reason, Guid cancelledById, DateTimeOffset now)
    {
        if (Status is not (VisitStatus.Assigned or VisitStatus.InProgress))
            throw new InvalidVisitStateException(Status, "cancel");
        if (string.IsNullOrWhiteSpace(reason))
            throw new BusinessRuleException("A cancellation reason is required.");

        Status = VisitStatus.Cancelled;
        CancelledAt = now;
        CancellationReason = reason.Trim();
        CancelledById = cancelledById;
    }

    // ───────────────────────────── Employee actions ─────────────────────────────

    /// <summary>BR-7: from Assigned, and not before the planned date.</summary>
    public void Start(DateOnly today, DateTimeOffset now)
    {
        EnsureStatus(VisitStatus.Assigned, "start");
        if (today < PlannedDate)
            throw new BusinessRuleException($"This visit cannot be started before {PlannedDate:yyyy-MM-dd}.");

        Status = VisitStatus.InProgress;
        StartedAt = now;
    }

    /// <summary>BR-8: draft-save one product result while In Progress.</summary>
    public void RecordCheck(int productId, StockStatus status, string? note, DateTimeOffset now)
    {
        EnsureStatus(VisitStatus.InProgress, "record a product check on");

        var check = _productChecks.SingleOrDefault(c => c.ProductId == productId)
            ?? throw new BusinessRuleException("This product is not part of the visit.");

        check.Record(status, note, now);
        Touch(now);
    }

    public VisitIssue AddIssue(IssueCategory category, int? productId, string description, DateTimeOffset now)
    {
        EnsureStatus(VisitStatus.InProgress, "add an issue to");

        if (string.IsNullOrWhiteSpace(description))
            throw new BusinessRuleException("An issue description is required.");
        if (productId is not null && _productChecks.All(c => c.ProductId != productId))
            throw new BusinessRuleException("The issue's product is not part of this visit.");

        var issue = new VisitIssue(category, productId, description, now);
        _issues.Add(issue);
        Touch(now);
        return issue;
    }

    public void RemoveIssue(int issueId, DateTimeOffset now)
    {
        EnsureStatus(VisitStatus.InProgress, "remove an issue from");

        var issue = _issues.SingleOrDefault(i => i.Id == issueId)
            ?? throw new BusinessRuleException("Issue not found on this visit.");
        _issues.Remove(issue);
        Touch(now);
    }

    public void SetEmployeeNotes(string? notes, DateTimeOffset now)
    {
        EnsureStatus(VisitStatus.InProgress, "edit notes on");
        EmployeeNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        Touch(now);
    }

    /// <summary>BR-9, BR-10: every product checked, problems explained, then locked for good.</summary>
    public void Submit(DateTimeOffset now)
    {
        EnsureStatus(VisitStatus.InProgress, "submit");

        var problems = new List<string>();
        foreach (var check in _productChecks)
        {
            var label = check.Product?.Name ?? $"Product {check.ProductId}";
            if (!check.IsChecked)
                problems.Add($"{label}: stock status not recorded.");
            else if (check.NeedsNote)
                problems.Add($"{label}: a note is required for {check.StockStatus}.");
        }

        if (problems.Count > 0)
            throw new BusinessRuleException("The visit cannot be submitted yet.", problems);

        Status = VisitStatus.Submitted;
        SubmittedAt = now;
    }

    // ───────────────────────────── Queries ─────────────────────────────

    /// <summary>Derived, never stored: still open and the planned day has passed (in Saudi time).</summary>
    public bool IsOverdue(DateOnly today) =>
        Status is VisitStatus.Assigned or VisitStatus.InProgress && PlannedDate < today;

    // ───────────────────────────── Helpers ─────────────────────────────

    private void EnsureStatus(VisitStatus required, string action)
    {
        if (Status != required)
            throw new InvalidVisitStateException(Status, action);
    }

    private static void EnsureNotInPast(DateOnly date, DateOnly today)
    {
        if (date < today)
            throw new BusinessRuleException("The planned date cannot be in the past.");
    }

    /// <summary>
    /// Editing a child (check, issue) must also modify the visit row. That changes xmin, so a
    /// late edit racing with Submit fails with a concurrency conflict instead of altering a
    /// submitted report.
    /// </summary>
    private void Touch(DateTimeOffset now) => UpdatedAt = now;
}
