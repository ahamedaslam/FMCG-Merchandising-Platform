using System.ComponentModel.DataAnnotations;
using FieldOps.Api.Common;

namespace FieldOps.Api.Features.Reports;

/// <summary>One submitted visit report in the list.</summary>
public record ReportSummaryDto(
    int VisitId,
    DateOnly PlannedDate,
    DateTimeOffset StartedAt,
    DateTimeOffset SubmittedAt,
    int StoreId,
    string StoreName,
    string StoreCity,
    Guid EmployeeId,
    string EmployeeName,
    int ProductCount,
    int LowStockCount,
    int OutOfStockCount,
    int IssueCount);

public class ReportListQuery : PageQuery, IValidatableObject
{
    /// <summary>Planned date from (inclusive).</summary>
    public DateOnly? From { get; init; }

    /// <summary>Planned date to (inclusive).</summary>
    public DateOnly? To { get; init; }

    public Guid? EmployeeId { get; init; }
    public int? StoreId { get; init; }

    /// <summary>true → only reports with at least one Out of Stock product.</summary>
    public bool? HasOutOfStock { get; init; }

    /// <summary>true → only reports with at least one merchandising issue.</summary>
    public bool? HasIssues { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From is not null && To is not null && From > To)
            yield return new ValidationResult("'From' must be on or before 'To'.", [nameof(From)]);
    }
}
