using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Domain;
using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Features.Stores;

public class StoreService(AppDbContext db, ILogger<StoreService> logger)
{
    public async Task<PagedResult<StoreDto>> ListAsync(StoreListQuery query, CancellationToken ct)
    {
        var stores = db.Stores.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchPattern.Contains(query.Search);
            stores = stores.Where(s =>
                EF.Functions.ILike(s.Name, pattern, SearchPattern.EscapeCharacter) ||
                EF.Functions.ILike(s.Address, pattern, SearchPattern.EscapeCharacter) ||
                EF.Functions.ILike(s.ContactName ?? "", pattern, SearchPattern.EscapeCharacter));
        }

        if (!string.IsNullOrWhiteSpace(query.City))
        {
            var city = query.City.Trim().ToLower();
            stores = stores.Where(s => s.City.ToLower() == city);
        }

        if (query.IsActive is not null)
            stores = stores.Where(s => s.IsActive == query.IsActive);

        return await stores
            .OrderBy(s => s.Name).ThenBy(s => s.City).ThenBy(s => s.Id)
            .Select(StoreDto.Projection)
            .ToPagedResultAsync(query, ct);
    }

    public async Task<StoreDto> GetAsync(int id, CancellationToken ct) =>
        await db.Stores.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(StoreDto.Projection)
            .SingleOrDefaultAsync(ct)
        ?? throw new NotFoundException($"Store {id} was not found.");

    public async Task<StoreDto> CreateAsync(SaveStoreRequest request, CancellationToken ct)
    {
        var store = new Store(request.Name, request.Address, request.City, request.ContactName, request.ContactPhone);
        await EnsureNotDuplicateAsync(store.Name, store.City, store.Address, excludeId: null, ct);

        db.Stores.Add(store);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Store {StoreId} created", store.Id);
        return StoreDto.From(store);
    }

    public async Task<StoreDto> UpdateAsync(int id, SaveStoreRequest request, CancellationToken ct)
    {
        var store = await FindAsync(id, ct);
        store.Update(request.Name, request.Address, request.City, request.ContactName, request.ContactPhone);
        await EnsureNotDuplicateAsync(store.Name, store.City, store.Address, excludeId: id, ct);

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Store {StoreId} updated", id);
        return StoreDto.From(store);
    }

    public async Task<StoreDto> ActivateAsync(int id, CancellationToken ct)
    {
        var store = await FindAsync(id, ct);
        store.Activate();
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Store {StoreId} activated", id);
        return StoreDto.From(store);
    }

    /// <summary>BR-12: deactivate, never delete. Existing visits keep their history.</summary>
    public async Task<DeactivateStoreResponse> DeactivateAsync(int id, CancellationToken ct)
    {
        var store = await FindAsync(id, ct);
        store.Deactivate();
        await db.SaveChangesAsync(ct);

        var openVisits = await db.Visits.CountAsync(v =>
            v.StoreId == id && (v.Status == VisitStatus.Assigned || v.Status == VisitStatus.InProgress), ct);

        logger.LogInformation("Store {StoreId} deactivated with {OpenVisits} open visit(s)", id, openVisits);
        return new DeactivateStoreResponse(StoreDto.From(store), openVisits);
    }

    private async Task<Store> FindAsync(int id, CancellationToken ct) =>
        await db.Stores.SingleOrDefaultAsync(s => s.Id == id, ct)
        ?? throw new NotFoundException($"Store {id} was not found.");

    /// <summary>
    /// Friendly check for the case-insensitive unique index ux_stores_name_city_address.
    /// The index still guards against two requests racing past this check at the same time.
    /// </summary>
    private async Task EnsureNotDuplicateAsync(string name, string city, string address, int? excludeId, CancellationToken ct)
    {
        var (n, c, a) = (name.ToLower(), city.ToLower(), address.ToLower());
        var existing = await db.Stores.AsNoTracking()
            .Where(s => s.Id != excludeId &&
                        s.Name.ToLower() == n && s.City.ToLower() == c && s.Address.ToLower() == a)
            .Select(s => new { s.Id, s.Name, s.City })
            .FirstOrDefaultAsync(ct);

        // Name the store that already exists (with its real spelling and id) so the manager can find it.
        if (existing is not null)
            throw new ConflictException(
                $"Store {existing.Id} '{existing.Name}' already exists at this address in {existing.City}.");
    }
}
