using System.ComponentModel.DataAnnotations;
using FieldOps.Api.Common;
using FieldOps.Domain;

namespace FieldOps.Api.Features.MyVisits;

/// <summary>
/// The employee's own list. There is deliberately no employeeId parameter: whose visits these are
/// comes only from the session (BR-14).
/// </summary>
public class MyVisitListQuery : PageQuery, IValidatableObject
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }

    /// <summary>e.g. Pending for "to do", Submitted for history.</summary>
    [EnumDataType(typeof(VisitState))]
    public VisitState? State { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From is not null && To is not null && From > To)
            yield return new ValidationResult("'From' must be on or before 'To'.", [nameof(From)]);
    }
}

/// <summary>Draft-saves one product's result. Can be changed any number of times until submit.</summary>
public record RecordCheckRequest
{
    [Required, EnumDataType(typeof(StockStatus))]
    public StockStatus? StockStatus { get; init; }

    /// <summary>Required before submit when LowStock or OutOfStock.</summary>
    [MaxLength(1000)]
    public string? Note { get; init; }
}

public record AddIssueRequest
{
    [Required, EnumDataType(typeof(IssueCategory))]
    public IssueCategory? Category { get; init; }

    /// <summary>Optional: the product on this visit the issue is about.</summary>
    public int? ProductId { get; init; }

    [Required, MaxLength(1000)]
    public string Description { get; init; } = "";
}

public record SaveNotesRequest
{
    /// <summary>General observations for the whole visit. Empty clears them.</summary>
    [MaxLength(4000)]
    public string? Notes { get; init; }
}
