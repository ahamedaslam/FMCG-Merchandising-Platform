using FieldOps.Api.Common;
using FieldOps.Api.Features.Visits;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FieldOps.Api.Features.Reports;

[ApiController]
[Route("api/reports")]
[Authorize(Policy = Policies.ManagerOnly)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class ReportsController(ReportService reports) : ControllerBase
{
    /// <summary>Submitted visit reports, most recently submitted first, with per-report finding counts.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<ReportSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<ReportSummaryDto>> List([FromQuery] ReportListQuery query, CancellationToken ct) =>
        reports.ListAsync(query, ct);

    /// <summary>
    /// One report: store, employee, planned date, actual start and submission times, every product
    /// result, issues and the employee's observations.
    /// </summary>
    [HttpGet("{visitId:int}")]
    [ProducesResponseType<VisitDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<VisitDetailsDto> Get(int visitId, CancellationToken ct) => reports.GetAsync(visitId, ct);
}
