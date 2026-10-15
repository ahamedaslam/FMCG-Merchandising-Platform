using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Features.Products;

public class ProductService(
    AppDbContext db,
    ICurrentUser currentUser,
    IBusinessClock clock,
    ILogger<ProductService> logger)
{
    public async Task<PagedResult<ProductDto>> ListAsync(ProductListQuery query, CancellationToken ct)
    {
        var products = db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchPattern.Contains(query.Search);
            products = products.Where(p =>
                EF.Functions.ILike(p.Sku, pattern, SearchPattern.EscapeCharacter) ||
                EF.Functions.ILike(p.Name, pattern, SearchPattern.EscapeCharacter) ||
                EF.Functions.ILike(p.Brand ?? "", pattern, SearchPattern.EscapeCharacter));
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category.Trim().ToLower();
            products = products.Where(p => p.Category != null && p.Category.ToLower() == category);
        }

        if (query.IsActive is not null)
            products = products.Where(p => p.IsActive == query.IsActive);

        if (query.ImportId is not null)
            products = products.Where(p => p.ImportId == query.ImportId);

        return await products
            .OrderBy(p => p.Name).ThenBy(p => p.Sku)
            .Select(ProductDto.Projection)
            .ToPagedResultAsync(query, ct);
    }

    public async Task<ProductDto> GetAsync(int id, CancellationToken ct) =>
        await db.Products.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(ProductDto.Projection)
            .SingleOrDefaultAsync(ct)
        ?? throw new NotFoundException($"Product {id} was not found.");

    public async Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken ct)
    {
        var product = new Product(request.Sku, request.Name, request.Brand, request.Category);

        // SKU is stored upper-case, so a plain comparison is case-insensitive.
        if (await db.Products.AnyAsync(p => p.Sku == product.Sku, ct))
            throw new ConflictException($"A product with SKU '{product.Sku}' already exists.");

        db.Products.Add(product);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Product {ProductId} ({Sku}) created", product.Id, product.Sku);
        return ProductDto.From(product);
    }

    /// <summary>
    /// All or nothing: every row is checked first (duplicates inside the file, SKUs already in the
    /// database) and every problem is reported together. Error keys use the 0-based row index.
    /// </summary>
    public async Task<ImportProductsResult> ImportAsync(ImportProductsRequest request, CancellationToken ct)
    {
        var products = request.Rows
            .Select(row => new Product(row.Sku, row.Name, row.Brand, row.Category))
            .ToList();
        var errors = new Dictionary<string, List<string>>();

        void AddError(int index, string message)
        {
            var key = $"Rows[{index}].Sku";
            if (!errors.TryGetValue(key, out var messages))
                errors[key] = messages = [];
            messages.Add(message);
        }

        // SKU is stored upper-case, so a plain comparison is case-insensitive.
        var firstRowOfSku = new Dictionary<string, int>();
        for (var i = 0; i < products.Count; i++)
        {
            if (firstRowOfSku.TryGetValue(products[i].Sku, out var first))
                AddError(i, $"SKU '{products[i].Sku}' appears more than once in the file (first at row {first}).");
            else
                firstRowOfSku[products[i].Sku] = i;
        }

        var skus = products.Select(p => p.Sku).Distinct().ToList();
        var existing = await db.Products.Where(p => skus.Contains(p.Sku)).Select(p => p.Sku).ToListAsync(ct);
        for (var i = 0; i < products.Count; i++)
        {
            if (existing.Contains(products[i].Sku))
                AddError(i, $"A product with SKU '{products[i].Sku}' already exists.");
        }

        if (errors.Count > 0)
            throw new RequestValidationException(errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));

        // The history record is saved WITH the products: no record without products, no products without a record.
        // Each product also remembers its import, so the history can list "the products from this file".
        var import = new ProductImport(request.FileName, products.Count, currentUser.Id, clock.UtcNow);
        products.ForEach(p => p.CreatedBy(import));
        db.Products.AddRange(products);
        db.ProductImports.Add(import);
        await db.SaveChangesAsync(ct); // one SaveChanges = one transaction

        logger.LogInformation("{Count} products imported by {UserId} (import {ImportId})",
            products.Count, currentUser.Id, import.Id);
        return new ImportProductsResult(products.Count, import.Id);
    }

    /// <summary>Import history, newest first.</summary>
    public async Task<PagedResult<ProductImportDto>> ListImportsAsync(PageQuery query, CancellationToken ct) =>
        await (from i in db.ProductImports.AsNoTracking()
               join u in db.Users on i.ImportedById equals u.Id
               orderby i.ImportedAt descending, i.Id descending
               select new ProductImportDto(i.Id, i.FileName, i.RowCount, i.ImportedAt, u.Id, u.FullName))
            .ToPagedResultAsync(query, ct);

    public async Task<ProductImportDto> GetImportAsync(int id, CancellationToken ct) =>
        await (from i in db.ProductImports.AsNoTracking()
               join u in db.Users on i.ImportedById equals u.Id
               where i.Id == id
               select new ProductImportDto(i.Id, i.FileName, i.RowCount, i.ImportedAt, u.Id, u.FullName))
            .SingleOrDefaultAsync(ct)
        ?? throw new NotFoundException($"Product import {id} was not found.");

    public async Task<ProductDto> UpdateAsync(int id, UpdateProductRequest request, CancellationToken ct)
    {
        var product = await FindAsync(id, ct);
        product.Update(request.Name, request.Brand, request.Category);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Product {ProductId} updated", id);
        return ProductDto.From(product);
    }

    public async Task<ProductDto> ActivateAsync(int id, CancellationToken ct)
    {
        var product = await FindAsync(id, ct);
        product.Activate();
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Product {ProductId} activated", id);
        return ProductDto.From(product);
    }

    /// <summary>
    /// Inactive products can't be added to new visits. Visits already holding the product keep it,
    /// so in-flight work and past reports are unaffected.
    /// </summary>
    public async Task<ProductDto> DeactivateAsync(int id, CancellationToken ct)
    {
        var product = await FindAsync(id, ct);
        product.Deactivate();
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Product {ProductId} deactivated", id);
        return ProductDto.From(product);
    }

    private async Task<Product> FindAsync(int id, CancellationToken ct) =>
        await db.Products.Include(p => p.Import).SingleOrDefaultAsync(p => p.Id == id, ct) // Import: for ImportFileName

        ?? throw new NotFoundException($"Product {id} was not found.");
}
