using FieldOps.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace FieldOps.Api.Features.Auth;

/// <summary>
/// Login, logout and "who am I". Session state is an HttpOnly cookie set by ASP.NET Core Identity;
/// no token is ever returned in a response body.
/// </summary>
[ApiController]
[Route("api/auth")]
public class AuthController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    ILogger<AuthController> logger) : ControllerBase
{
    /// <summary>Signs in with email and password and sets the session cookie.</summary>
    /// <response code="200">Signed in. Returns the current user.</response>
    /// <response code="400">Email or password missing or malformed.</response>
    /// <response code="401">Wrong credentials, inactive account, or account locked.</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CurrentUserDto>> Login(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);

        // Unknown and deactivated accounts get the same answer as a wrong password,
        // so the response doesn't reveal which emails exist (BR-13).
        if (user is null || !user.IsActive)
        {
            logger.LogInformation("Login rejected: unknown or inactive account");
            return InvalidCredentials();
        }

        var result = await signInManager.PasswordSignInAsync(
            user, request.Password, isPersistent: true, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            logger.LogWarning("Login rejected: user {UserId} is locked out", user.Id);
            return Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Account temporarily locked.",
                detail: "Too many failed login attempts. Try again in 15 minutes.");
        }

        if (!result.Succeeded)
        {
            logger.LogInformation("Login rejected: wrong password for user {UserId}", user.Id);
            return InvalidCredentials();
        }

        logger.LogInformation("User {UserId} signed in", user.Id);
        return Ok(await ToDtoAsync(user));
    }

    /// <summary>Ends the session. Safe to call when already signed out.</summary>
    /// <response code="204">Signed out.</response>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return NoContent();
    }

    /// <summary>Returns the signed-in user. The frontend calls this on load to restore the session.</summary>
    /// <response code="200">The current user.</response>
    /// <response code="401">Not signed in, or the session is no longer valid.</response>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CurrentUserDto>> Me()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null || !user.IsActive)
        {
            await signInManager.SignOutAsync();
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Session is no longer valid.");
        }

        return Ok(await ToDtoAsync(user));
    }

    private ObjectResult InvalidCredentials() => Problem(
        statusCode: StatusCodes.Status401Unauthorized,
        title: "Invalid email or password.");

    private async Task<CurrentUserDto> ToDtoAsync(ApplicationUser user)
    {
        var role = (await userManager.GetRolesAsync(user)).FirstOrDefault() ?? "";
        return new CurrentUserDto(user.Id, user.Email!, user.FullName, role);
    }
}
