using FieldOps.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace FieldOps.Api.Features.Products;

/// <summary>
/// Product images. Managers upload and remove them; every signed-in user (employees too) can view
/// them, which is why this is not part of the manager-only ProductsController.
/// </summary>
[ApiController]
[Route("api/products/{id:int}/image")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public class ProductImagesController(ProductImageService images) : ControllerBase
{
    /// <summary>The product image (WebP). Use the product's imageUrl: with its ?v= it is cached for good.</summary>
    /// <response code="404">The product doesn't exist or has no image.</response>
    [HttpGet]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK, ProductImages.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int id, [FromQuery] string? v, CancellationToken ct)
    {
        var (content, version) = await images.OpenAsync(id, ct);

        // The versioned URL never changes content, so the browser may keep it for a year. Any other
        // request (no or old version) gets the current image but must check again next time.
        Response.Headers.CacheControl = v == version ? "private, max-age=31536000, immutable" : "private, no-cache";
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        return File(content, ProductImages.ContentType, lastModified: null, entityTag: new EntityTagHeaderValue($"\"{version}\""));
    }

    /// <summary>Sets or replaces the image: a JPG, PNG or WebP up to 5 MB, sent as form field "file".</summary>
    /// <remarks>The server shrinks it to fit 600 × 600, turns phone photos upright and stores it as WebP.</remarks>
    /// <response code="200">The product, with its new imageUrl.</response>
    /// <response code="400">No file, too big, or not a JPG/PNG/WebP image (error key "file").</response>
    [HttpPut]
    [Authorize(Policy = Policies.ManagerOnly)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ProductImages.MaxUploadBytes + 64 * 1024)] // the file plus the form's own overhead
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProductDto> Upload(int id, IFormFile? file, CancellationToken ct) => images.UploadAsync(id, file, ct);

    /// <summary>Removes the image. Removing when there is none is fine.</summary>
    [HttpDelete]
    [Authorize(Policy = Policies.ManagerOnly)]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProductDto> Remove(int id, CancellationToken ct) => images.RemoveAsync(id, ct);
}
