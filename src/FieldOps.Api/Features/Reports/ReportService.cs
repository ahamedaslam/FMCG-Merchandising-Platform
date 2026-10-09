using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Api.Features.Visits;
using FieldOps.Domain;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Features.Reports;

/// <summary>
/// Submitted visit reports. Reports are only ever read: a submitted visit is immutable, and nothing
/// is deleted, so the history stays complete (scenario step 14).
/// </summary>
public class ReportService(AppDbContext db, VisitQueries queries)
{
    public async Task<PagedResult<ReportSummaryDto>> ListAsync(ReportListQuery query, CancellationToken ct)
    {
        var visits = db.Visits.AsNoTracking().Where(v => v.Status == VisitStatus.Submitted);

        if (query.From is not null) visits = visits.Where(v => v.PlannedDate >= query.From);
        if (query.To is not null) visits = visits.Where(v => v.PlannedDate <= query.To);
        if (query.EmployeeId is not null) visits = visits.Where(v => v.EmployeeId == query.EmployeeId);
        if (query.StoreId is not null) visits = visits.Where(v => v.StoreId == query.StoreId);
        if (query.HasOutOfStock == true)
            visits = visits.Where(v => v.ProductChecks.Any(c => c.StockStatus == StockStatus.OutOfStock));
        if (query.HasIssues == true)
            visits = visits.Where(v => v.Issues.Any());

        return await (
                from v in visits
                join e in db.Users on v.EmployeeId equals e.Id
                orderby v.SubmittedAt descending, v.Id descending
                select new ReportSummaryDto(
                    v.Id,
                    v.PlannedDate,
                    v.StartedAt!.Value,
                    v.SubmittedAt!.Value,
                    v.StoreId,
                    v.Store.Name,
                    v.Store.City,
                    v.EmployeeId,
                    e.FullName,
                    v.ProductChecks.Count(),
                    v.ProductChecks.Count(c => c.StockStatus == StockStatus.LowStock),
                    v.ProductChecks.Count(c => c.StockStatus == StockStatus.OutOfStock),
                    v.Issues.Count()))
            .ToPagedResultAsync(query, ct);
    }

    /// <summary>The full report. Only submitted visits are reports; anything else is 404 here.</summary>
    public async Task<VisitDetailsDto> GetAsync(int visitId, CancellationToken ct)
    {
        var isSubmitted = await db.Visits.AnyAsync(v => v.Id == visitId && v.Status == VisitStatus.Submitted, ct);
        if (!isSubmitted)
            throw new NotFoundException($"Report for visit {visitId} was not found. Only submitted visits have reports.");

        return await queries.GetDetailsAsync(visitId, ownerId: null, ct);
    }
}
