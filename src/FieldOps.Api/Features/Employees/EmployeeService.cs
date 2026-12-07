using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Api.Features.Demo;
using FieldOps.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FieldOps.Api.Features.Employees;

/// <summary>
/// Field employee accounts. Identity owns credentials (hashing, lockout, security stamp);
/// this service adds the business rules around them. Only users in the Employee role are
/// visible here, so a manager account can never be edited or deactivated through these endpoints.
/// While the demo is on, the shared demo employee account can't be changed either (see <see cref="EnsureNotDemoAccount"/>).
/// </summary>
public class EmployeeService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    IOptions<DemoOptions> demo,
    ILogger<EmployeeService> logger)
{
    public async Task<PagedResult<EmployeeDto>> ListAsync(EmployeeListQuery query, CancellationToken ct)
    {
        var employees = db.Employees().AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchPattern.Contains(query.Search);
            employees = employees.Where(u =>
                EF.Functions.ILike(u.FullName, pattern, SearchPattern.EscapeCharacter) ||
                EF.Functions.ILike(u.Email ?? "", pattern, SearchPattern.EscapeCharacter) ||
                EF.Functions.ILike(u.PhoneNumber ?? "", pattern, SearchPattern.EscapeCharacter));
        }

        if (query.IsActive is not null)
            employees = employees.Where(u => u.IsActive == query.IsActive);

        return await employees
            .OrderBy(u => u.FullName).ThenBy(u => u.Email)
            .Select(EmployeeDto.Projection)
            .ToPagedResultAsync(query, ct);
    }

    public async Task<EmployeeDetailsDto> GetAsync(Guid id, CancellationToken ct)
    {
        var employee = await db.Employees().AsNoTracking()
            .Where(u => u.Id == id)
            .Select(EmployeeDto.Projection)
            .SingleOrDefaultAsync(ct)
            ?? throw NotFound(id);

        var counts = await db.Visits
            .Where(v => v.EmployeeId == id)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Open = g.Count(v => v.Status == VisitStatus.Assigned || v.Status == VisitStatus.InProgress),
                Submitted = g.Count(v => v.Status == VisitStatus.Submitted)
            })
            .SingleOrDefaultAsync(ct);

        return new EmployeeDetailsDto(employee, counts?.Open ?? 0, counts?.Submitted ?? 0);
    }

    /// <summary>
    /// Creates the login and assigns the Employee role in ONE transaction: Identity saves each step
    /// separately, and an account without a role would be a user who can log in but sees nothing.
    /// </summary>
    public async Task<EmployeeDto> CreateAsync(CreateEmployeeRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true, // the manager vouches for it; there is no email flow in the MVP
            FullName = request.FullName.Trim(),
            PhoneNumber = NullIfBlank(request.PhoneNumber),
            IsActive = true
        };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        ThrowIfFailed(await users.CreateAsync(user, request.Password), "create employee");
        ThrowIfFailed(await users.AddToRoleAsync(user, Roles.Employee), "assign role");

        await transaction.CommitAsync(ct);

        logger.LogInformation("Employee {EmployeeId} created", user.Id);
        return EmployeeDto.From(user);
    }

    public async Task<EmployeeDto> UpdateAsync(Guid id, UpdateEmployeeRequest request, CancellationToken ct)
    {
        var user = await FindAsync(id, ct);
        EnsureNotDemoAccount(user);
        var email = request.Email.Trim();

        user.FullName = request.FullName.Trim();
        user.PhoneNumber = NullIfBlank(request.PhoneNumber);
        user.Email = email;
        user.UserName = email; // login name follows the email

        // One save: UpdateAsync validates uniqueness and refreshes the normalized email/username.
        ThrowIfFailed(await users.UpdateAsync(user), "update employee");

        logger.LogInformation("Employee {EmployeeId} updated", id);
        return EmployeeDto.From(user);
    }

    public async Task<EmployeeDto> ActivateAsync(Guid id, CancellationToken ct)
    {
        var user = await FindAsync(id, ct);
        user.IsActive = true;
        ThrowIfFailed(await users.UpdateAsync(user), "activate employee");

        logger.LogInformation("Employee {EmployeeId} activated", id);
        return EmployeeDto.From(user);
    }

    /// <summary>
    /// BR-13: the employee can no longer log in. Changing the security stamp in the same save also
    /// ends any session that is already open (within the 1-minute validation interval).
    /// Their open visits are kept and reported so the manager can reassign them.
    /// </summary>
    public async Task<DeactivateEmployeeResponse> DeactivateAsync(Guid id, CancellationToken ct)
    {
        var user = await FindAsync(id, ct);
        EnsureNotDemoAccount(user);
        user.IsActive = false;
        ThrowIfFailed(await users.UpdateSecurityStampAsync(user), "deactivate employee");

        var openVisits = await db.Visits.CountAsync(v =>
            v.EmployeeId == id && (v.Status == VisitStatus.Assigned || v.Status == VisitStatus.InProgress), ct);

        logger.LogInformation("Employee {EmployeeId} deactivated with {OpenVisits} open visit(s)", id, openVisits);
        return new DeactivateEmployeeResponse(EmployeeDto.From(user), openVisits);
    }

    /// <summary>
    /// Manager sets a new password (no email flow in the MVP). Also clears any lockout, and the
    /// password change rotates the security stamp so sessions using the old password end.
    /// </summary>
    public async Task ResetPasswordAsync(Guid id, ResetPasswordRequest request, CancellationToken ct)
    {
        var user = await FindAsync(id, ct);
        EnsureNotDemoAccount(user);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var token = await users.GeneratePasswordResetTokenAsync(user);
        ThrowIfFailed(await users.ResetPasswordAsync(user, token, request.NewPassword), "reset password");
        ThrowIfFailed(await users.SetLockoutEndDateAsync(user, null), "clear lockout");
        ThrowIfFailed(await users.ResetAccessFailedCountAsync(user), "clear failed attempts");

        await transaction.CommitAsync(ct);
        logger.LogInformation("Password reset for employee {EmployeeId}", id);
    }

    // ── Helpers ──

    private async Task<ApplicationUser> FindAsync(Guid id, CancellationToken ct) =>
        await db.Employees().SingleOrDefaultAsync(u => u.Id == id, ct)
        ?? throw NotFound(id);

    private static NotFoundException NotFound(Guid id) => new($"Employee {id} was not found.");

    /// <summary>
    /// Every visitor shares the demo employee account, so one visitor must not be able to lock the
    /// others out (deactivate it, change its email or password) or rename it.
    /// </summary>
    private void EnsureNotDemoAccount(ApplicationUser user)
    {
        if (demo.Value.Enabled && DemoAccounts.IsDemoAccount(user.Email))
            throw new ConflictException("This is the shared demo account. It can't be edited, deactivated or given a new password.");
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Translates Identity's error codes into our API's error shapes:
    /// duplicate email → 409, password/email rules → 400 field errors, anything else → 500.
    /// Throwing inside a transaction rolls it back when the transaction is disposed.
    /// </summary>
    private static void ThrowIfFailed(IdentityResult result, string operation)
    {
        if (result.Succeeded)
            return;

        if (result.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            throw new ConflictException("An account with this email already exists.");

        var fieldErrors = result.Errors
            .Select(e => (Field: FieldFor(e.Code), e.Description))
            .Where(e => e.Field is not null)
            .GroupBy(e => e.Field!)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());

        if (fieldErrors.Count > 0)
            throw new RequestValidationException(fieldErrors);

        throw new InvalidOperationException(
            $"Identity failed to {operation}: {string.Join(", ", result.Errors.Select(e => e.Code))}");
    }

    private static string? FieldFor(string code) => code switch
    {
        _ when code.StartsWith("Password", StringComparison.Ordinal) => "Password",
        "InvalidEmail" => "Email",
        "InvalidUserName" => "Email",
        "InvalidToken" => "Password",
        _ => null
    };
}
