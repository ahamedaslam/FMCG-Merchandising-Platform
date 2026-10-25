using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using FieldOps.Api.Common;
using FieldOps.Domain.Entities;

namespace FieldOps.Api.Features.Products;

/// <param name="ImportId">The Excel import that created the product; null when it was created on its own.</param>
/// <param name="ImportFileName">That import's file name, if one was given.</param>
/// <param name="ImageUrl">The product image (any signed-in user may load it), or null when there is none.
/// The URL changes whenever the image does, so it can be cached.</param>
public record ProductDto(
    int Id,
    string Sku,
    string Name,
    string? Brand,
    string? Category,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int? ImportId,
    string? ImportFileName,
    string? ImageUrl)
{
    // ProductImageUrls.For runs in .NET on the loaded columns (EF evaluates it after the SQL).
    public static readonly Expression<Func<Product, ProductDto>> Projection = p => new ProductDto(
        p.Id, p.Sku, p.Name, p.Brand, p.Category, p.IsActive, p.CreatedAt, p.UpdatedAt,
        p.ImportId, p.Import != null ? p.Import.FileName : null, ProductImageUrls.For(p.Id, p.ImageKey));

    private static readonly Func<Product, ProductDto> Map = Projection.Compile();

    public static ProductDto From(Product product) => Map(product);
}

public record CreateProductRequest
{
    /// <summary>Letters, digits, dot, dash, underscore. Stored in upper case. Cannot be changed later.</summary>
    [Required, MaxLength(50)]
    [RegularExpression(@"^[A-Za-z0-9][A-Za-z0-9._\-]*$", ErrorMessage = "SKU may contain letters, digits, '.', '-' and '_' only.")]
    public string Sku { get; init; } = "";

    [Required, MaxLength(150)]
    public string Name { get; init; } = "";

    [MaxLength(100)]
    public string? Brand { get; init; }

    [MaxLength(100)]
    public string? Category { get; init; }
}

/// <summary>
/// Many products to create at once. Each row follows the same rules as a single create.
/// In validation error keys ("Rows[3].Sku") the number is the 0-based index into <see cref="Rows"/>.
/// </summary>
public record ImportProductsRequest
{
    /// <summary>1 to 1000 rows. All rows are saved, or none are.</summary>
    [Required, MinLength(1), MaxLength(1000)]
    public IReadOnlyList<CreateProductRequest> Rows { get; init; } = [];

    /// <summary>The name of the Excel file the rows came from. Optional; shown in the import history.</summary>
    [MaxLength(255)]
    public string? FileName { get; init; }
}

/// <summary>How many products an import created, and the id of its import-history record.</summary>
public record ImportProductsResult(int Created, int ImportId);

/// <summary>One line of import history. Who and when come from the server, never from the request.</summary>
public record ProductImportDto(
    int Id,
    string? FileName,
    int RowCount,
    DateTimeOffset ImportedAt,
    Guid ImportedById,
    string ImportedByName);

/// <summary>No SKU here on purpose: past reports refer to it.</summary>
public record UpdateProductRequest
{
    [Required, MaxLength(150)]
    public string Name { get; init; } = "";

    [MaxLength(100)]
    public string? Brand { get; init; }

    [MaxLength(100)]
    public string? Category { get; init; }
}

public class ProductListQuery : PageQuery
{
    /// <summary>Matches SKU, name or brand (case-insensitive, partial).</summary>
    [MaxLength(100)]
    public string? Search { get; init; }

    /// <summary>Exact category, case-insensitive.</summary>
    [MaxLength(100)]
    public string? Category { get; init; }

    public bool? IsActive { get; init; }

    /// <summary>Only the products created by this import (an id from the import history).</summary>
    [Range(1, int.MaxValue)]
    public int? ImportId { get; init; }
}
