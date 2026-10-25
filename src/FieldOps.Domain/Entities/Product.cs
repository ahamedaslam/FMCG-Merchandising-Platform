namespace FieldOps.Domain.Entities;

/// <summary>The client's product master. Reused by every visit, never deleted (deactivate instead).</summary>
public class Product : ITimestamped
{
    public int Id { get; private set; }
    public string Sku { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Brand { get; private set; }
    public string? Category { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>The Excel import that created this product; null when it was created on its own.</summary>
    public int? ImportId { get; private set; }
    public ProductImport? Import { get; private set; }

    /// <summary>Where the product's image is stored (a storage key, not a URL); null when it has none.</summary>
    public string? ImageKey { get; private set; }

    private Product() { } // for EF Core

    public Product(string sku, string name, string? brand, string? category)
    {
        if (string.IsNullOrWhiteSpace(sku))
            throw new BusinessRuleException("Product SKU is required.");

        // SKU is the business identifier; normalise it so "sku-1" and "SKU-1" can't both exist.
        Sku = sku.Trim().ToUpperInvariant();
        Update(name, brand, category);
    }

    /// <summary>SKU is deliberately not editable: past reports refer to it.</summary>
    public void Update(string name, string? brand, string? category)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new BusinessRuleException("Product name is required.");

        Name = name.Trim();
        Brand = string.IsNullOrWhiteSpace(brand) ? null : brand.Trim();
        Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim();
    }

    /// <summary>Only while the product is being created: where a product came from never changes.</summary>
    public void CreatedBy(ProductImport import)
    {
        if (Id != 0 || Import is not null)
            throw new BusinessRuleException("Only a new product can be linked to its import.");
        Import = import;
    }

    /// <summary>Sets or replaces the image. Returns the previous key, whose file the caller removes.</summary>
    public string? SetImage(string imageKey)
    {
        if (string.IsNullOrWhiteSpace(imageKey))
            throw new BusinessRuleException("Image key is required.");
        var previous = ImageKey;
        ImageKey = imageKey;
        return previous;
    }

    /// <summary>Removes the image. Returns the removed key (null if there was none).</summary>
    public string? RemoveImage()
    {
        var previous = ImageKey;
        ImageKey = null;
        return previous;
    }

    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;
}
