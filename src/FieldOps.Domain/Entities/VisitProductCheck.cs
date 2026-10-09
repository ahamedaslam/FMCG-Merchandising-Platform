namespace FieldOps.Domain.Entities;

/// <summary>
/// One product the employee must check on a visit. Created empty when the visit is assigned
/// (this is the "required products" list) and filled in during the visit (the result).
/// Only <see cref="Visit"/> changes it, so the visit's rules always apply.
/// </summary>
public class VisitProductCheck
{
    public int Id { get; private set; }
    public int VisitId { get; private set; }
    public int ProductId { get; private set; }
    public Product Product { get; private set; } = null!;

    public StockStatus? StockStatus { get; private set; }
    public string? Note { get; private set; }

    /// <summary>The inspection timestamp. Set together with StockStatus (DB check constraint).</summary>
    public DateTimeOffset? CheckedAt { get; private set; }

    public bool IsChecked => StockStatus is not null;

    /// <summary>Low and Out of Stock need an explanation before the visit can be submitted.</summary>
    public bool NeedsNote =>
        StockStatus is Domain.StockStatus.LowStock or Domain.StockStatus.OutOfStock
        && string.IsNullOrWhiteSpace(Note);

    private VisitProductCheck() { } // for EF Core

    internal VisitProductCheck(int productId)
    {
        ProductId = productId;
    }

    internal void Record(StockStatus status, string? note, DateTimeOffset now)
    {
        StockStatus = status;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        CheckedAt = now;
    }
}
