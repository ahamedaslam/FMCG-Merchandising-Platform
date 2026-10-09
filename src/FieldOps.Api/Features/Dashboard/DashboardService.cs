using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Api.Features.Visits;
using FieldOps.Domain;
using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Features.Dashboard;

/// <summary>
/// All numbers are aggregated by PostgreSQL (COUNT ... GROUP BY), never by loading rows into memory
/// or the browser. State buckets use the same <see cref="VisitQueryExtensions.WhereState"/> rule
/// as the visit lists, so a filter on any screen gives the same count.
/// </summary>
public class DashboardService(AppDbContext db, IBusinessClock clock)
{
    private const int TopProducts = 5;

    public async Task<DashboardDto> GetAsync(DashboardQuery query, CancellationToken ct)
    {
        var today = clock.Today;
        var visits = Filter(db.Visits.AsNoTracking(), query, today);

        // ── Visits by state: one query, one row ──
        var c = await visits
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Pending = g.Count(v => v.Status == VisitStatus.Assigned && v.PlannedDate >= today),
                InProgress = g.Count(v => v.Status == VisitStatus.InProgress && v.PlannedDate >= today),
                Overdue = g.Count(v => (v.Status == VisitStatus.Assigned || v.Status == VisitStatus.InProgress) && v.PlannedDate < today),
                Submitted = g.Count(v => v.Status == VisitStatus.Submitted),
                Cancelled = g.Count(v => v.Status == VisitStatus.Cancelled)
            })
            .SingleOrDefaultAsync(ct);

        var counts = c is null
            ? new VisitCountsDto(0, 0, 0, 0, 0, 0)
            : new VisitCountsDto(c.Pending + c.InProgress + c.Overdue + c.Submitted,
                c.Pending, c.InProgress, c.Overdue, c.Submitted, c.Cancelled);

        // ── Findings: only from submitted reports ──
        var submitted = visits.Where(v => v.Status == VisitStatus.Submitted);
        var submittedChecks = db.VisitProductChecks.AsNoTracking().Where(pc => submitted.Any(v => v.Id == pc.VisitId));
        var submittedIssues = db.VisitIssues.AsNoTracking().Where(i => submitted.Any(v => v.Id == i.VisitId));

        var stockRows = await submittedChecks
            .GroupBy(pc => pc.StockStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        int Stock(StockStatus s) => stockRows.SingleOrDefault(r => r.Status == s)?.Count ?? 0;

        var issuesByCategory = await submittedIssues
            .GroupBy(i => i.Category)
            .Select(g => new IssueCategoryCountDto(g.Key, g.Count()))
            .ToListAsync(ct);

        var topOutOfStock = await submittedChecks
            .Where(pc => pc.StockStatus == StockStatus.OutOfStock)
            .GroupBy(pc => new { pc.ProductId, pc.Product.Sku, pc.Product.Name })
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key.Name) // sort the groups in SQL, then project
            .Take(TopProducts)
            .Select(g => new ProductOutOfStockDto(g.Key.ProductId, g.Key.Sku, g.Key.Name, g.Count()))
            .ToListAsync(ct);

        // ── Completion per employee: Submitted ÷ non-cancelled visits due by today ──
        var completionRows = await (
                from v in visits.Where(v => v.Status != VisitStatus.Cancelled)
                join e in db.Users on v.EmployeeId equals e.Id
                group v by new { v.EmployeeId, e.FullName } into g
                select new
                {
                    g.Key.EmployeeId,
                    g.Key.FullName,
                    Due = g.Count(v => v.PlannedDate <= today),
                    Submitted = g.Count(v => v.Status == VisitStatus.Submitted),
                    Overdue = g.Count(v => v.Status != VisitStatus.Submitted && v.PlannedDate < today)
                })
            .ToListAsync(ct);

        var completion = completionRows
            .Select(r => new EmployeeCompletionDto(r.EmployeeId, r.FullName, r.Due, r.Submitted, r.Overdue,
                r.Due == 0 ? null : Math.Round((decimal)r.Submitted / r.Due, 4)))
            .OrderBy(r => r.CompletionRate ?? 2m) // lowest completion first: who needs attention; "nothing due" last
            .ThenBy(r => r.EmployeeName)
            .ToList();

        return new DashboardDto(
            today,
            counts,
            new StockCountsDto(Stock(StockStatus.Available), Stock(StockStatus.LowStock), Stock(StockStatus.OutOfStock)),
            issuesByCategory.Sum(i => i.Count),
            issuesByCategory.OrderByDescending(i => i.Count).ThenBy(i => i.Category).ToList(),
            topOutOfStock,
            completion);
    }

    private static IQueryable<Visit> Filter(IQueryable<Visit> visits, DashboardQuery q, DateOnly today)
    {
        if (q.From is not null) visits = visits.Where(v => v.PlannedDate >= q.From);
        if (q.To is not null) visits = visits.Where(v => v.PlannedDate <= q.To);
        if (q.EmployeeId is not null) visits = visits.Where(v => v.EmployeeId == q.EmployeeId);
        if (q.StoreId is not null) visits = visits.Where(v => v.StoreId == q.StoreId);
        if (q.State is not null) visits = visits.WhereState(q.State.Value, today);
        return visits;
    }
}
