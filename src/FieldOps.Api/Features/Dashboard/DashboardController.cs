using FieldOps.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FieldOps.Api.Features.Dashboard;

[ApiController]
[Route("api/dashboard")]
[Authorize(Policy = Policies.ManagerOnly)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class DashboardController(DashboardService dashboard) : ControllerBase
{
    /// <summary>
    /// Execution and shelf metrics, computed in the database. Filters apply to the planned date.
    /// Pending + InProgress + Overdue + Submitted always equals Total; Cancelled is reported separately.
    /// Stock and issue counts come from submitted reports only.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<DashboardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<DashboardDto> Get([FromQuery] DashboardQuery query, CancellationToken ct) => dashboard.GetAsync(query, ct);
}
