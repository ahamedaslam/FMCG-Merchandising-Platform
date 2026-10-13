namespace FieldOps.Domain.Entities;

/// <summary>
/// One line of import history: a bulk product import that succeeded. It is saved in the same
/// transaction as the products, so a record exists exactly when its products were created.
/// Never edited or deleted. Failed imports save nothing, so they leave no record.
/// </summary>
public class ProductImport
{
    public int Id { get; private set; }

    /// <summary>The name of the file the manager picked (as reported by the browser). Optional.</summary>
    public string? FileName { get; private set; }

    /// <summary>How many products the import created.</summary>
    public int RowCount { get; private set; }

    public Guid ImportedById { get; private set; }
    public DateTimeOffset ImportedAt { get; private set; }

    private ProductImport() { } // for EF Core

    public ProductImport(string? fileName, int rowCount, Guid importedById, DateTimeOffset importedAt)
    {
        if (rowCount < 1)
            throw new BusinessRuleException("An import must contain at least one row.");

        FileName = string.IsNullOrWhiteSpace(fileName) ? null : fileName.Trim();
        RowCount = rowCount;
        ImportedById = importedById;
        ImportedAt = importedAt;
    }
}
