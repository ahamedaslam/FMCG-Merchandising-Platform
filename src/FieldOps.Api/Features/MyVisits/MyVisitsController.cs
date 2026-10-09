using FieldOps.Api.Common;
using FieldOps.Api.Features.Visits;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FieldOps.Api.Features.MyVisits;

/// <summary>
/// The signed-in field employee's own visits. Every route is scoped to the caller by construction;
/// a visit belonging to anyone else returns 404. Managers can view visits via /api/visits but cannot
/// fill in reports (BR-6), so this controller is EmployeeOnly.
/// Every change returns the updated visit so the screen can refresh from one response.
/// </summary>
[ApiController]
[Route("api/my/visits")]
[Authorize(Policy = Policies.EmployeeOnly)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class MyVisitsController(MyVisitService visits) : ControllerBase
{
    /// <summary>My visits, newest planned date first. Use state=Pending for to-do, state=Submitted for history.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<VisitSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<VisitSummaryDto>> List([FromQuery] MyVisitListQuery query, CancellationToken ct) =>
        visits.ListAsync(query, ct);

    /// <summary>One of my visits: store details, instructions, products to check, my results so far.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<VisitDetailsDto> Get(int id, CancellationToken ct) => visits.GetAsync(id, ct);

    /// <summary>Starts the visit (Assigned → In Progress). Allowed on or after the planned date.</summary>
    /// <response code="400">Before the planned date.</response>
    /// <response code="409">Not Assigned (already started, submitted or cancelled).</response>
    [HttpPost("{id:int}/start")]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<VisitDetailsDto> Start(int id, CancellationToken ct) => visits.StartAsync(id, ct);

    /// <summary>Saves (or changes) the result for one product. Saved immediately as a draft.</summary>
    /// <response code="400">Invalid status, or the product is not part of this visit.</response>
    /// <response code="409">The visit is not In Progress.</response>
    [HttpPut("{id:int}/checks/{productId:int}")]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<VisitDetailsDto> RecordCheck(int id, int productId, RecordCheckRequest request, CancellationToken ct) =>
        visits.RecordCheckAsync(id, productId, request, ct);

    /// <summary>Adds a merchandising issue (shelf placement, pricing, damaged, expired, promotion, other).</summary>
    [HttpPost("{id:int}/issues")]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<VisitDetailsDto> AddIssue(int id, AddIssueRequest request, CancellationToken ct) =>
        visits.AddIssueAsync(id, request, ct);

    /// <summary>Removes an issue added by mistake. Only while In Progress.</summary>
    [HttpDelete("{id:int}/issues/{issueId:int}")]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<VisitDetailsDto> RemoveIssue(int id, int issueId, CancellationToken ct) =>
        visits.RemoveIssueAsync(id, issueId, ct);

    /// <summary>Saves my general observations for the visit.</summary>
    [HttpPut("{id:int}/notes")]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<VisitDetailsDto> SaveNotes(int id, SaveNotesRequest request, CancellationToken ct) =>
        visits.SaveNotesAsync(id, request, ct);

    /// <summary>Submits the report. After this it is locked and cannot be changed or resubmitted.</summary>
    /// <response code="400">Products without a status, or Low/Out of Stock without a note; "details" lists each one.</response>
    /// <response code="409">Not In Progress (e.g. already submitted), or changed concurrently.</response>
    [HttpPost("{id:int}/submit")]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<VisitDetailsDto> Submit(int id, CancellationToken ct) => visits.SubmitAsync(id, ct);
}
