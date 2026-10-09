namespace FieldOps.Domain.Entities;

/// <summary>A merchandising problem found during a visit. Structured so the dashboard can count it.</summary>
public class VisitIssue
{
    public int Id { get; private set; }
    public int VisitId { get; private set; }
    public IssueCategory Category { get; private set; }

    /// <summary>Optional: the issue may concern one of the visit's products, or the store in general.</summary>
    public int? ProductId { get; private set; }
    public Product? Product { get; private set; }

    public string Description { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    private VisitIssue() { } // for EF Core

    internal VisitIssue(IssueCategory category, int? productId, string description, DateTimeOffset now)
    {
        Category = category;
        ProductId = productId;
        Description = description.Trim();
        CreatedAt = now;
    }
}
