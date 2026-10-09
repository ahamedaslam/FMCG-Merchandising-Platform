using FieldOps.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FieldOps.Api.Features.Employees;

/// <summary>Field employee accounts, managed by managers. Employees' own data comes from /api/auth/me and /api/my/visits.</summary>
[ApiController]
[Route("api/employees")]
[Authorize(Policy = Policies.ManagerOnly)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class EmployeesController(EmployeeService employees) : ControllerBase
{
    /// <summary>Lists field employees (never managers), ordered by name.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<EmployeeDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<EmployeeDto>> List([FromQuery] EmployeeListQuery query, CancellationToken ct) =>
        employees.ListAsync(query, ct);

    /// <summary>One employee with open and submitted visit counts.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EmployeeDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<EmployeeDetailsDto> Get(Guid id, CancellationToken ct) => employees.GetAsync(id, ct);

    /// <summary>Registers a field employee with an initial password. They can log in immediately.</summary>
    /// <response code="201">Created.</response>
    /// <response code="400">Invalid fields, or the password doesn't meet the policy.</response>
    /// <response code="409">An account with this email already exists.</response>
    [HttpPost]
    [ProducesResponseType<EmployeeDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeDto>> Create(CreateEmployeeRequest request, CancellationToken ct)
    {
        var employee = await employees.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = employee.Id }, employee);
    }

    /// <summary>Updates name, email (also the login name) and phone.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<EmployeeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<EmployeeDto> Update(Guid id, UpdateEmployeeRequest request, CancellationToken ct) =>
        employees.UpdateAsync(id, request, ct);

    /// <summary>Allows the employee to log in and receive new visits again.</summary>
    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType<EmployeeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<EmployeeDto> Activate(Guid id, CancellationToken ct) => employees.ActivateAsync(id, ct);

    /// <summary>Blocks login, ends open sessions, and reports open visits that need reassignment.</summary>
    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType<DeactivateEmployeeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<DeactivateEmployeeResponse> Deactivate(Guid id, CancellationToken ct) => employees.DeactivateAsync(id, ct);

    /// <summary>Sets a new password chosen by the manager and clears any lockout.</summary>
    /// <response code="204">Password changed.</response>
    /// <response code="400">The password doesn't meet the policy.</response>
    [HttpPost("{id:guid}/reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(Guid id, ResetPasswordRequest request, CancellationToken ct)
    {
        await employees.ResetPasswordAsync(id, request, ct);
        return NoContent();
    }
}
