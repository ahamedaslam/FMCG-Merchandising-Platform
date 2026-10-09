using FieldOps.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FieldOps.Api.Features.Visits;

/// <summary>
/// Manager view of ALL visits: assign, monitor, reschedule, reassign, cancel.
/// Employees use /api/my/visits, which is scoped to their own visits by construction.
/// </summary>
[ApiController]
[Route("api/visits")]
[Authorize(Policy = Policies.ManagerOnly)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class VisitsController(VisitAssignmentService assignments, VisitQueries queries) : ControllerBase
{
    /// <summary>Lists visits, newest planned date first, with filters.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<VisitSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<VisitSummaryDto>> List([FromQuery] VisitListQuery query, CancellationToken ct) =>
        queries.ListAsync(query, ownerId: null, ct);

    /// <summary>The full visit, including product checks and issues.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<VisitDetailsDto> Get(int id, CancellationToken ct) => queries.GetDetailsAsync(id, ownerId: null, ct);

    /// <summary>Assigns a visit: one employee, one store, one day, with the products to check.</summary>
    /// <response code="201">Assigned. Status is Assigned and every product check is empty.</response>
    /// <response code="400">Invalid fields, past date, inactive or unknown store/employee/product.</response>
    /// <response code="409">This employee already has a visit to this store on that day.</response>
    [HttpPost]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<VisitDetailsDto>> Create(CreateVisitRequest request, CancellationToken ct)
    {
        var visit = await assignments.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = visit.Id }, visit);
    }

    /// <summary>Moves an Assigned visit to another day (today or later).</summary>
    /// <response code="409">The visit is no longer Assigned, or the new day would create a duplicate.</response>
    [HttpPost("{id:int}/reschedule")]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<VisitDetailsDto> Reschedule(int id, RescheduleVisitRequest request, CancellationToken ct) =>
        assignments.RescheduleAsync(id, request, ct);

    /// <summary>Gives an Assigned visit to another active employee.</summary>
    /// <response code="409">The visit is no longer Assigned, or the new employee already has this visit.</response>
    [HttpPost("{id:int}/reassign")]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<VisitDetailsDto> Reassign(int id, ReassignVisitRequest request, CancellationToken ct) =>
        assignments.ReassignAsync(id, request, ct);

    /// <summary>Cancels an Assigned or In Progress visit. A reason is required; the visit is kept.</summary>
    /// <response code="409">The visit is already Submitted or Cancelled.</response>
    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<VisitDetailsDto> Cancel(int id, CancelVisitRequest request, CancellationToken ct) =>
        assignments.CancelAsync(id, request, ct);
}
