using System.ComponentModel.DataAnnotations;
using FieldOps.Api.Common;
using FieldOps.Domain;

namespace FieldOps.Api.Features.Visits;

// ───────────────────────────── Read models ─────────────────────────────

/// <summary>One row in a visit list.</summary>
public record VisitSummaryDto(
    int Id,
    DateOnly PlannedDate,
    VisitStatus Status,
    VisitState State,
    int StoreId,
    string StoreName,
    string StoreCity,
    bool StoreIsActive,
    Guid EmployeeId,
    string EmployeeName,
    bool EmployeeIsActive,
    int ProductCount,
    int CheckedProductCount,
    DateTimeOffset? StartedAt,
    DateTimeOffset? SubmittedAt);

/// <summary>
/// The full visit. Used by the manager's visit screen, the employee's execution screen
/// and the report details, so all three always agree.
/// </summary>
public record VisitDetailsDto(
    int Id,
    DateOnly PlannedDate,
    VisitStatus Status,
    VisitState State,
    string? Instructions,
    string? EmployeeNotes,
    VisitStoreDto Store,
    VisitPersonDto Employee,
    DateTimeOffset? StartedAt,
    DateTimeOffset? SubmittedAt,
    VisitCancellationDto? Cancellation,
    VisitPersonDto CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<ProductCheckDto> ProductChecks,
    IReadOnlyList<VisitIssueDto> Issues);

public record VisitStoreDto(int Id, string Name, string Address, string City, string? ContactName, string? ContactPhone, bool IsActive);

public record VisitPersonDto(Guid Id, string FullName, string? Email, string? PhoneNumber);

public record VisitCancellationDto(DateTimeOffset CancelledAt, string Reason, VisitPersonDto CancelledBy);

public record ProductCheckDto(
    int ProductId, string Sku, string ProductName, StockStatus? StockStatus, string? Note, DateTimeOffset? CheckedAt);

public record VisitIssueDto(
    int Id, IssueCategory Category, int? ProductId, string? ProductName, string Description, DateTimeOffset CreatedAt);

// ───────────────────────────── Requests ─────────────────────────────

public record CreateVisitRequest
{
    // Nullable + [Required] so a missing value is a 400, not a silent 0 / empty Guid / 0001-01-01.
    [Required]
    public int? StoreId { get; init; }

    [Required]
    public Guid? EmployeeId { get; init; }

    /// <summary>A business day in Saudi time, e.g. "2026-10-12". Today or later.</summary>
    [Required]
    public DateOnly? PlannedDate { get; init; }

    [MaxLength(2000)]
    public string? Instructions { get; init; }

    /// <summary>Products the employee must check. At least one; duplicates are ignored.</summary>
    [Required, MinLength(1, ErrorMessage = "Select at least one product."), MaxLength(100)]
    public List<int> ProductIds { get; init; } = [];
}

public record RescheduleVisitRequest
{
    [Required]
    public DateOnly? PlannedDate { get; init; }
}

public record ReassignVisitRequest
{
    [Required]
    public Guid? EmployeeId { get; init; }
}

public record CancelVisitRequest
{
    [Required, MaxLength(500)]
    public string Reason { get; init; } = "";
}

public class VisitListQuery : PageQuery, IValidatableObject
{
    public Guid? EmployeeId { get; init; }
    public int? StoreId { get; init; }

    /// <summary>Planned date from (inclusive).</summary>
    public DateOnly? From { get; init; }

    /// <summary>Planned date to (inclusive).</summary>
    public DateOnly? To { get; init; }

    /// <summary>Derived state: Pending, InProgress, Overdue, Submitted or Cancelled.</summary>
    [EnumDataType(typeof(VisitState))]
    public VisitState? State { get; init; }

    /// <summary>
    /// true → only open visits whose employee or store has been deactivated (BR-13):
    /// the manager's "needs reassignment" list.
    /// </summary>
    public bool? NeedsReassignment { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From is not null && To is not null && From > To)
            yield return new ValidationResult("'From' must be on or before 'To'.", [nameof(From)]);
    }
}
