using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using FieldOps.Api.Common;
using FieldOps.Domain.Entities;

namespace FieldOps.Api.Features.Products;

public record ProductDto(
    int Id,
    string Sku,
    string Name,
    string? Brand,
    string? Category,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static readonly Expression<Func<Product, ProductDto>> Projection = p => new ProductDto(
        p.Id, p.Sku, p.Name, p.Brand, p.Category, p.IsActive, p.CreatedAt, p.UpdatedAt);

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
}
