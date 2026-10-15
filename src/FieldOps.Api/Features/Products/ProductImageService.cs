using FieldOps.Api.Common;
using FieldOps.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Features.Products;

/// <summary>
/// Upload, replace, remove and read product images. The database only stores the storage key;
/// the file lives in <see cref="IFileStorage"/>. Every upload gets a new key, so an image URL
/// never changes its content and browsers can cache it for good.
/// </summary>
public class ProductImageService(AppDbContext db, IFileStorage storage, ILogger<ProductImageService> logger)
{
    public async Task<ProductDto> UploadAsync(int productId, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw Invalid("Choose an image file.");
        if (file.Length > ProductImages.MaxUploadBytes)
            throw Invalid("The image must be at most 5 MB.");

        var product = await FindAsync(productId, ct);

        await using var upload = file.OpenReadStream();
        var (webp, error) = ProductImages.Process(upload);
        if (webp is null)
            throw Invalid(error!);

        // File first, then the database row. If saving the row fails, the new file is removed again;
        // the old file is removed only after the row points at the new one.
        var key = $"products/{product.Id}/{Guid.NewGuid():N}.webp";
        await storage.SaveAsync(key, new MemoryStream(webp), ProductImages.ContentType, ct);
        string? previous;
        try
        {
            previous = product.SetImage(key);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await DeleteQuietlyAsync(key);
            throw;
        }
        if (previous is not null)
            await DeleteQuietlyAsync(previous);

        logger.LogInformation("Product {ProductId} image set ({Bytes} bytes)", product.Id, webp.Length);
        return ProductDto.From(product);
    }

    public async Task<ProductDto> RemoveAsync(int productId, CancellationToken ct)
    {
        var product = await FindAsync(productId, ct);
        var previous = product.RemoveImage();
        if (previous is not null)
        {
            await db.SaveChangesAsync(ct);
            await DeleteQuietlyAsync(previous);
            logger.LogInformation("Product {ProductId} image removed", product.Id);
        }
        return ProductDto.From(product);
    }

    /// <summary>The current image and its version (for caching), or 404.</summary>
    public async Task<(Stream Content, string Version)> OpenAsync(int productId, CancellationToken ct)
    {
        var key = await db.Products.AsNoTracking()
            .Where(p => p.Id == productId)
            .Select(p => p.ImageKey)
            .SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException($"Product {productId} has no image.");
        var content = await storage.OpenReadAsync(key, ct)
            ?? throw new NotFoundException($"Product {productId} has no image.");
        return (content, ProductImageUrls.VersionOf(key));
    }

    private async Task<Domain.Entities.Product> FindAsync(int id, CancellationToken ct) =>
        await db.Products.Include(p => p.Import).SingleOrDefaultAsync(p => p.Id == id, ct)
        ?? throw new NotFoundException($"Product {id} was not found.");

    /// <summary>A leftover file wastes a little space; failing the request over it would be worse.</summary>
    private async Task DeleteQuietlyAsync(string key)
    {
        try { await storage.DeleteAsync(key, CancellationToken.None); }
        catch (Exception e) { logger.LogWarning(e, "Could not delete stored file {Key}", key); }
    }

    private static RequestValidationException Invalid(string message) =>
        new(new Dictionary<string, string[]> { ["file"] = [message] });
}

/// <summary>Builds the image URL the frontend uses: it carries the version, so a new image means a new URL.</summary>
public static class ProductImageUrls
{
    public static string? For(int productId, string? imageKey) =>
        imageKey is null ? null : $"/api/products/{productId}/image?v={VersionOf(imageKey)}";

    /// <summary>"products/12/3f2a….webp" → "3f2a…".</summary>
    public static string VersionOf(string imageKey) => Path.GetFileNameWithoutExtension(imageKey);
}
