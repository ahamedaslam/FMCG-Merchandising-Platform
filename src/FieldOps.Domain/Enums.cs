namespace FieldOps.Domain;

/// <summary>Stored as text. Overdue is NOT a status; see <see cref="Entities.Visit.IsOverdue"/>.</summary>
public enum VisitStatus
{
    Assigned,
    InProgress,
    Submitted,
    Cancelled
}

public enum StockStatus
{
    Available,
    LowStock,
    OutOfStock
}

public enum IssueCategory
{
    ShelfPlacement,
    PricingLabel,
    DamagedProduct,
    ExpiredProduct,
    PromotionNotExecuted,
    Other
}
