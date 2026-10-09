using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Api.Features.Visits;
using FieldOps.Domain;
using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Features.MyVisits;

/// <summary>
/// The field employee's side of a visit (BR-6 to BR-10).
///
/// Ownership: every query includes <c>EmployeeId == currentUser.Id</c>, and that id comes from the
/// session cookie. Another employee's visit is therefore indistinguishable from one that doesn't
/// exist (404), and there is no request field an employee could tamper with to reach it.
///
/// Every change goes through a method on <see cref="Visit"/>, which enforces the state machine,
/// and updates the visit row itself, so PostgreSQL's xmin check turns races (e.g. a late draft
/// save against a submit from another tab) into a 409 instead of a modified submitted report.
/// </summary>
public class MyVisitService(
    AppDbContext db,
    VisitQueries queries,
    ICurrentUser currentUser,
    IBusinessClock clock,
    ILogger<MyVisitService> logger)
{
    public Task<PagedResult<VisitSummaryDto>> ListAsync(MyVisitListQuery query, CancellationToken ct) =>
        queries.ListAsync(new VisitListQuery
        {
            Page = query.Page,
            PageSize = query.PageSize,
            From = query.From,
            To = query.To,
            State = query.State
        }, ownerId: currentUser.Id, ct);

    public Task<VisitDetailsDto> GetAsync(int id, CancellationToken ct) =>
        queries.GetDetailsAsync(id, ownerId: currentUser.Id, ct);

    public Task<VisitDetailsDto> StartAsync(int id, CancellationToken ct) =>
        ChangeAsync(id, visit => visit.Start(clock.Today, clock.UtcNow), "started", ct);

    public Task<VisitDetailsDto> RecordCheckAsync(int id, int productId, RecordCheckRequest request, CancellationToken ct) =>
        ChangeAsync(id, visit => visit.RecordCheck(productId, request.StockStatus!.Value, request.Note, clock.UtcNow),
            $"check recorded for product {productId}", ct);

    public Task<VisitDetailsDto> AddIssueAsync(int id, AddIssueRequest request, CancellationToken ct) =>
        ChangeAsync(id, visit => visit.AddIssue(request.Category!.Value, request.ProductId, request.Description, clock.UtcNow),
            "issue added", ct);

    public Task<VisitDetailsDto> RemoveIssueAsync(int id, int issueId, CancellationToken ct) =>
        ChangeAsync(id, visit => visit.RemoveIssue(issueId, clock.UtcNow), $"issue {issueId} removed", ct);

    public Task<VisitDetailsDto> SaveNotesAsync(int id, SaveNotesRequest request, CancellationToken ct) =>
        ChangeAsync(id, visit => visit.SetEmployeeNotes(request.Notes, clock.UtcNow), "notes saved", ct);

    /// <summary>
    /// BR-9/BR-10. All checks were already saved as drafts, so submit is validation plus one status
    /// change, written by a single SaveChanges (one transaction). After this the visit is locked.
    /// </summary>
    public Task<VisitDetailsDto> SubmitAsync(int id, CancellationToken ct) =>
        ChangeAsync(id, visit => visit.Submit(clock.UtcNow), "submitted", ct);

    /// <summary>Load own visit (tracked) → apply one domain change → save → return the fresh read model.</summary>
    private async Task<VisitDetailsDto> ChangeAsync(int id, Action<Visit> change, string what, CancellationToken ct)
    {
        var visit = await db.Visits
            .Include(v => v.ProductChecks).ThenInclude(c => c.Product) // product names for submit messages
            .Include(v => v.Issues)
            .AsSplitQuery()
            .SingleOrDefaultAsync(v => v.Id == id && v.EmployeeId == currentUser.Id, ct)
            ?? throw new NotFoundException($"Visit {id} was not found.");

        change(visit);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Visit {VisitId}: {Change} by employee {EmployeeId}", id, what, currentUser.Id);
        return await queries.GetDetailsAsync(id, ownerId: currentUser.Id, ct);
    }
}
