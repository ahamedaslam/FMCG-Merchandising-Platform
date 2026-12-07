using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Api.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace FieldOps.Api.Features.Demo;

/// <summary>
/// One-click demo sign-in for visitors (only when Demo:Enabled is true). The visitor gets the same
/// HttpOnly session cookie as a normal login, and every role and ownership rule still applies.
/// </summary>
[ApiController]
[Route("api/demo")]
public class DemoController(
    DemoService demo,
    SignInManager<ApplicationUser> signInManager,
    ILogger<DemoController> logger) : ControllerBase
{
    /// <summary>Tells the login page whether to show the demo buttons.</summary>
    /// <response code="200">Whether the demo is enabled on this server.</response>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<DemoInfoDto>(StatusCodes.Status200OK)]
    public DemoInfoDto Get() => new(demo.Enabled);

    /// <summary>
    /// Signs in to the shared demo manager or demo field employee account, without a password.
    /// The first demo sign-in of each day (Riyadh time) first replaces all business data with fresh sample data.
    /// </summary>
    /// <response code="200">Signed in. Returns the current user, like a normal login.</response>
    /// <response code="400">Role missing or not "Manager" / "Employee".</response>
    /// <response code="404">The demo is not enabled on this server.</response>
    [HttpPost("sign-in")]
    [AllowAnonymous]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CurrentUserDto>> SignIn(DemoSignInRequest request, CancellationToken ct)
    {
        var role = request.Role!.Value; // [Required] guarantees a value
        var user = await demo.GetAccountAsync(role, ct);

        await signInManager.SignInAsync(user, isPersistent: true);
        logger.LogInformation("Demo sign-in as {Role} ({UserId})", role, user.Id);

        return Ok(new CurrentUserDto(user.Id, user.Email!, user.FullName,
            role == DemoRole.Manager ? Roles.Manager : Roles.Employee));
    }
}
