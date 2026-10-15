using FieldOps.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FieldOps.Api.Features.Products;

/// <summary>
/// The client's product master: the SKUs field employees check on shelves. Managers only.
/// Employees see product names through the product checks on their own visits.
/// </summary>
[ApiController]
[Route("api/products")]
[Authorize(Policy = Policies.ManagerOnly)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class ProductsController(ProductService products) : ControllerBase
{
    /// <summary>Lists products with search, filters and paging, ordered by name.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<ProductDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<ProductDto>> List([FromQuery] ProductListQuery query, CancellationToken ct) =>
        products.ListAsync(query, ct);

    /// <summary>Gets one product.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProductDto> Get(int id, CancellationToken ct) => products.GetAsync(id, ct);

    /// <summary>Creates an active product. The SKU is normalised to upper case.</summary>
    /// <response code="201">Created.</response>
    /// <response code="400">Missing or invalid fields.</response>
    /// <response code="409">The SKU already exists (ignoring case).</response>
    [HttpPost]
    [ProducesResponseType<ProductDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductDto>> Create(CreateProductRequest request, CancellationToken ct)
    {
        var product = await products.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = product.Id }, product);
    }

    /// <summary>Creates many active products at once (all or nothing). Max 1000 rows.</summary>
    /// <response code="200">All rows were created.</response>
    /// <response code="400">One or more rows are invalid, duplicated in the file, or the SKU already exists.
    /// Nothing was saved. Error keys are "Rows[i].Field" (0-based).</response>
    [HttpPost("import")]
    [ProducesResponseType<ImportProductsResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<ImportProductsResult> Import(ImportProductsRequest request, CancellationToken ct) =>
        products.ImportAsync(request, ct);

    /// <summary>Lists past product imports (file name, who, when, how many rows), newest first.</summary>
    [HttpGet("imports")]
    [ProducesResponseType<PagedResult<ProductImportDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<ProductImportDto>> ListImports([FromQuery] PageQuery query, CancellationToken ct) =>
        products.ListImportsAsync(query, ct);

    /// <summary>Gets one import-history record.</summary>
    [HttpGet("imports/{id:int}")]
    [ProducesResponseType<ProductImportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProductImportDto> GetImport(int id, CancellationToken ct) => products.GetImportAsync(id, ct);

    /// <summary>Updates name, brand and category. The SKU cannot be changed.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProductDto> Update(int id, UpdateProductRequest request, CancellationToken ct) =>
        products.UpdateAsync(id, request, ct);

    /// <summary>Allows the product on new visits again.</summary>
    [HttpPost("{id:int}/activate")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProductDto> Activate(int id, CancellationToken ct) => products.ActivateAsync(id, ct);

    /// <summary>Stops the product being added to new visits. Existing visits keep it.</summary>
    [HttpPost("{id:int}/deactivate")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProductDto> Deactivate(int id, CancellationToken ct) => products.DeactivateAsync(id, ct);
}
