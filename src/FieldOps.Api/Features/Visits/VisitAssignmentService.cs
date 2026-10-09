using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Domain;
using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Features.Visits;

/// <summary>
/// The manager's side of the visit lifecycle: assign, reschedule, reassign, cancel.
/// Rules that need the database live here (BR-1, BR-3, product checks); rules about the visit's own
/// state live in <see cref="Visit"/> (BR-2, BR-4, BR-5, BR-11).
/// </summary>
public class VisitAssignmentService(
    AppDbContext db,
    VisitQueries queries,
    ICurrentUser currentUser,
    IBusinessClock clock,
    ILogger<VisitAssignmentService> logger)
{
    public async Task<VisitDetailsDto> CreateAsync(CreateVisitRequest request, CancellationToken ct)
    {
        var storeId = request.StoreId!.Value;
        var employeeId = request.EmployeeId!.Value;
        var plannedDate = request.PlannedDate!.Value;
        var productIds = request.ProductIds.Distinct().ToList();

        await EnsureStoreAssignableAsync(storeId, ct);
        await EnsureEmployeeAssignableAsync(employeeId, ct);
        await EnsureProductsAssignableAsync(productIds, ct);
        await EnsureNoDuplicateAsync(employeeId, storeId, plannedDate, excludeVisitId: null, ct);

        // Visit + its product-check rows are saved by ONE SaveChanges, i.e. one transaction.
        var visit = Visit.Create(storeId, employeeId, plannedDate, request.Instructions, productIds,
            createdById: currentUser.Id, today: clock.Today);
        db.Visits.Add(visit);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Visit {VisitId} assigned to employee {EmployeeId} at store {StoreId} for {PlannedDate}",
            visit.Id, employeeId, storeId, plannedDate);
        return await queries.GetDetailsAsync(visit.Id, ownerId: null, ct);
    }

    /// <summary>BR-5: only while Assigned; the new date is re-checked for duplicates.</summary>
    public async Task<VisitDetailsDto> RescheduleAsync(int id, RescheduleVisitRequest request, CancellationToken ct)
    {
        var visit = await FindAsync(id, ct);
        var newDate = request.PlannedDate!.Value;

        visit.Reschedule(newDate, clock.Today); // throws 409 if not Assigned, 400 if in the past
        await EnsureNoDuplicateAsync(visit.EmployeeId, visit.StoreId, newDate, excludeVisitId: id, ct);
        await db.SaveChangesAsync(ct);         // xmin check: fails with 409 if the employee started it meanwhile

        logger.LogInformation("Visit {VisitId} rescheduled to {PlannedDate}", id, newDate);
        return await queries.GetDetailsAsync(id, ownerId: null, ct);
    }

    /// <summary>BR-5: only while Assigned; the new employee must be active and not double-booked.</summary>
    public async Task<VisitDetailsDto> ReassignAsync(int id, ReassignVisitRequest request, CancellationToken ct)
    {
        var visit = await FindAsync(id, ct);
        var newEmployeeId = request.EmployeeId!.Value;

        visit.Reassign(newEmployeeId);
        await EnsureEmployeeAssignableAsync(newEmployeeId, ct);
        await EnsureNoDuplicateAsync(newEmployeeId, visit.StoreId, visit.PlannedDate, excludeVisitId: id, ct);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Visit {VisitId} reassigned to employee {EmployeeId}", id, newEmployeeId);
        return await queries.GetDetailsAsync(id, ownerId: null, ct);
    }

    /// <summary>BR-11: from Assigned or In Progress, with a reason. Never deleted.</summary>
    public async Task<VisitDetailsDto> CancelAsync(int id, CancelVisitRequest request, CancellationToken ct)
    {
        var visit = await FindAsync(id, ct);
        visit.Cancel(request.Reason, currentUser.Id, clock.UtcNow);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Visit {VisitId} cancelled by {UserId}", id, currentUser.Id);
        return await queries.GetDetailsAsync(id, ownerId: null, ct);
    }

    // ── Rule checks that need the database ──

    private async Task<Visit> FindAsync(int id, CancellationToken ct) =>
        await db.Visits.SingleOrDefaultAsync(v => v.Id == id, ct)
        ?? throw new NotFoundException($"Visit {id} was not found.");

    /// <summary>BR-1. A missing store is a 400 (bad reference in the request body), not a 404.</summary>
    private async Task EnsureStoreAssignableAsync(int storeId, CancellationToken ct)
    {
        var store = await db.Stores.AsNoTracking()
            .Where(s => s.Id == storeId).Select(s => new { s.Name, s.IsActive })
            .SingleOrDefaultAsync(ct)
            ?? throw new BusinessRuleException($"Store {storeId} does not exist.");

        if (!store.IsActive)
            throw new BusinessRuleException($"Store '{store.Name}' is inactive. Visits can only be assigned to active stores.");
    }

    /// <summary>BR-1. Must be an Employee (not a manager) and active.</summary>
    private async Task EnsureEmployeeAssignableAsync(Guid employeeId, CancellationToken ct)
    {
        var employee = await db.Employees().AsNoTracking()
            .Where(u => u.Id == employeeId).Select(u => new { u.FullName, u.IsActive })
            .SingleOrDefaultAsync(ct)
            ?? throw new BusinessRuleException("The selected field employee does not exist.");

        if (!employee.IsActive)
            throw new BusinessRuleException($"{employee.FullName} is inactive. Visits can only be assigned to active employees.");
    }

    /// <summary>Every product must exist and be active (inactive products can't be added to new visits).</summary>
    private async Task EnsureProductsAssignableAsync(List<int> productIds, CancellationToken ct)
    {
        var found = await db.Products.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.IsActive })
            .ToListAsync(ct);

        var missing = productIds.Except(found.Select(p => p.Id)).ToList();
        if (missing.Count > 0)
            throw new BusinessRuleException("Some products do not exist.",
                missing.Select(id => $"Product {id} does not exist.").ToList());

        var inactive = found.Where(p => !p.IsActive).ToList();
        if (inactive.Count > 0)
            throw new BusinessRuleException("Inactive products cannot be added to a visit.",
                inactive.Select(p => $"{p.Name} is inactive.").ToList());
    }

    /// <summary>
    /// BR-3: one non-cancelled visit per employee + store + day. Friendly 409 here; the partial unique
    /// index ux_visits_employee_store_date_active still stops two simultaneous requests.
    /// </summary>
    private async Task EnsureNoDuplicateAsync(Guid employeeId, int storeId, DateOnly date, int? excludeVisitId, CancellationToken ct)
    {
        var existingId = await db.Visits.AsNoTracking()
            .Where(v => v.EmployeeId == employeeId && v.StoreId == storeId && v.PlannedDate == date
                        && v.Status != VisitStatus.Cancelled && v.Id != excludeVisitId)
            .Select(v => (int?)v.Id)
            .FirstOrDefaultAsync(ct);

        if (existingId is not null)
            throw new ConflictException(
                $"Visit {existingId} already assigns this employee to this store on {date:yyyy-MM-dd}.");
    }
}
