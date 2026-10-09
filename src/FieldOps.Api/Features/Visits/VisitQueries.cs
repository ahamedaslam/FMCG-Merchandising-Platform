using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Domain;
using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Features.Visits;

/// <summary>
/// Read-only visit queries shared by the manager screens, the employee screens and reports.
/// Ownership is applied by the caller passing <c>ownerId</c>; for an employee it always comes
/// from the session, so another employee's visit simply isn't found (404).
/// </summary>
public class VisitQueries(AppDbContext db, IBusinessClock clock)
{
    public async Task<PagedResult<VisitSummaryDto>> ListAsync(VisitListQuery query, Guid? ownerId, CancellationToken ct)
    {
        var today = clock.Today;
        var visits = db.Visits.AsNoTracking();

        if (ownerId is not null)
            visits = visits.Where(v => v.EmployeeId == ownerId);
        if (query.EmployeeId is not null)
            visits = visits.Where(v => v.EmployeeId == query.EmployeeId);
        if (query.StoreId is not null)
            visits = visits.Where(v => v.StoreId == query.StoreId);
        if (query.From is not null)
            visits = visits.Where(v => v.PlannedDate >= query.From);
        if (query.To is not null)
            visits = visits.Where(v => v.PlannedDate <= query.To);
        if (query.State is not null)
            visits = visits.WhereState(query.State.Value, today);

        var rows =
            from v in visits
            join e in db.Users on v.EmployeeId equals e.Id
            select new { Visit = v, v.Store, Employee = e };

        if (query.NeedsReassignment == true)
            rows = rows.Where(r =>
                (r.Visit.Status == VisitStatus.Assigned || r.Visit.Status == VisitStatus.InProgress) &&
                (!r.Employee.IsActive || !r.Store.IsActive));

        var page = await rows
            .OrderByDescending(r => r.Visit.PlannedDate).ThenByDescending(r => r.Visit.Id)
            .Select(r => new
            {
                r.Visit.Id,
                r.Visit.PlannedDate,
                r.Visit.Status,
                r.Visit.StoreId,
                StoreName = r.Store.Name,
                StoreCity = r.Store.City,
                StoreIsActive = r.Store.IsActive,
                r.Visit.EmployeeId,
                EmployeeName = r.Employee.FullName,
                EmployeeIsActive = r.Employee.IsActive,
                ProductCount = r.Visit.ProductChecks.Count(),
                CheckedProductCount = r.Visit.ProductChecks.Count(c => c.StockStatus != null),
                r.Visit.StartedAt,
                r.Visit.SubmittedAt
            })
            .ToPagedResultAsync(query, ct);

        // State is computed in C# with the same rule the SQL filter used.
        return page.Map(r => new VisitSummaryDto(
            r.Id, r.PlannedDate, r.Status, VisitStates.Classify(r.Status, r.PlannedDate, today),
            r.StoreId, r.StoreName, r.StoreCity, r.StoreIsActive,
            r.EmployeeId, r.EmployeeName, r.EmployeeIsActive,
            r.ProductCount, r.CheckedProductCount, r.StartedAt, r.SubmittedAt));
    }

    public async Task<VisitDetailsDto> GetDetailsAsync(int id, Guid? ownerId, CancellationToken ct)
    {
        var visit = await db.Visits.AsNoTracking()
            .AsSplitQuery() // one query per collection instead of a row explosion
            .Include(v => v.Store)
            .Include(v => v.ProductChecks).ThenInclude(c => c.Product)
            .Include(v => v.Issues).ThenInclude(i => i.Product)
            .Where(v => v.Id == id && (ownerId == null || v.EmployeeId == ownerId))
            .SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException($"Visit {id} was not found.");

        var personIds = new[] { visit.EmployeeId, visit.CreatedById, visit.CancelledById ?? Guid.Empty }.Distinct();
        var people = await db.Users.AsNoTracking()
            .Where(u => personIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new VisitPersonDto(u.Id, u.FullName, u.Email, u.PhoneNumber), ct);

        var s = visit.Store;
        return new VisitDetailsDto(
            visit.Id,
            visit.PlannedDate,
            visit.Status,
            VisitStates.Classify(visit.Status, visit.PlannedDate, clock.Today),
            visit.Instructions,
            visit.EmployeeNotes,
            new VisitStoreDto(s.Id, s.Name, s.Address, s.City, s.ContactName, s.ContactPhone, s.IsActive),
            people[visit.EmployeeId],
            visit.StartedAt,
            visit.SubmittedAt,
            visit.CancelledAt is { } cancelledAt
                ? new VisitCancellationDto(cancelledAt, visit.CancellationReason!, people[visit.CancelledById!.Value])
                : null,
            people[visit.CreatedById],
            visit.CreatedAt,
            visit.UpdatedAt,
            visit.ProductChecks
                .OrderBy(c => c.Product.Name)
                .Select(c => new ProductCheckDto(c.ProductId, c.Product.Sku, c.Product.Name, c.StockStatus, c.Note, c.CheckedAt))
                .ToList(),
            visit.Issues
                .OrderBy(i => i.CreatedAt).ThenBy(i => i.Id)
                .Select(i => new VisitIssueDto(i.Id, i.Category, i.ProductId, i.Product?.Name, i.Description, i.CreatedAt))
                .ToList());
    }
}

public static class VisitQueryExtensions
{
    /// <summary>
    /// SQL version of <see cref="VisitStates.Classify"/>. Keep the two in step: the unit tests pin
    /// Classify, and the integration tests check this filter returns the same buckets.
    /// </summary>
    public static IQueryable<Visit> WhereState(this IQueryable<Visit> visits, VisitState state, DateOnly today) => state switch
    {
        VisitState.Pending => visits.Where(v => v.Status == VisitStatus.Assigned && v.PlannedDate >= today),
        VisitState.InProgress => visits.Where(v => v.Status == VisitStatus.InProgress && v.PlannedDate >= today),
        VisitState.Overdue => visits.Where(v =>
            (v.Status == VisitStatus.Assigned || v.Status == VisitStatus.InProgress) && v.PlannedDate < today),
        VisitState.Submitted => visits.Where(v => v.Status == VisitStatus.Submitted),
        VisitState.Cancelled => visits.Where(v => v.Status == VisitStatus.Cancelled),
        _ => throw new ArgumentOutOfRangeException(nameof(state))
    };
}
