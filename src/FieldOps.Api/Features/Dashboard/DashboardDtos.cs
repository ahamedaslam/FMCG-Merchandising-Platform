using System.ComponentModel.DataAnnotations;
using FieldOps.Domain;

namespace FieldOps.Api.Features.Dashboard;

/// <summary>
/// Dashboard filters. All apply to the visit's PLANNED date, so a visit is always counted in the
/// period it was planned for, whichever screen shows it.
/// </summary>
public class DashboardQuery : IValidatableObject
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public Guid? EmployeeId { get; init; }
    public int? StoreId { get; init; }

    [EnumDataType(typeof(VisitState))]
    public VisitState? State { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From is not null && To is not null && From > To)
            yield return new ValidationResult("'From' must be on or before 'To'.", [nameof(From)]);
    }
}

/// <summary>Metric definitions: Phase 1, section 6. Pending + InProgress + Overdue + Submitted = Total.</summary>
public record DashboardDto(
    DateOnly Today,
    VisitCountsDto Visits,
    StockCountsDto Stock,
    int IssueCount,
    IReadOnlyList<IssueCategoryCountDto> IssuesByCategory,
    IReadOnlyList<ProductOutOfStockDto> TopOutOfStockProducts,
    IReadOnlyList<EmployeeCompletionDto> EmployeeCompletion);

/// <param name="Total">All visits except Cancelled.</param>
/// <param name="Cancelled">Shown separately; never part of Total.</param>
public record VisitCountsDto(int Total, int Pending, int InProgress, int Overdue, int Submitted, int Cancelled);

/// <summary>Product checks on SUBMITTED visits only (drafts aren't findings yet).</summary>
public record StockCountsDto(int Available, int LowStock, int OutOfStock);

public record IssueCategoryCountDto(IssueCategory Category, int Count);

public record ProductOutOfStockDto(int ProductId, string Sku, string Name, int OutOfStockCount);

/// <param name="DueVisits">Non-cancelled visits planned for today or earlier.</param>
/// <param name="CompletionRate">Submitted ÷ DueVisits (0–1), or null when nothing is due yet.</param>
public record EmployeeCompletionDto(
    Guid EmployeeId, string EmployeeName, int DueVisits, int Submitted, int Overdue, decimal? CompletionRate);
