using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using FieldOps.Api.Common;
using FieldOps.Api.Data;

namespace FieldOps.Api.Features.Employees;

/// <summary>A field employee. Never contains password hashes, security stamps or lockout internals.</summary>
public record EmployeeDto(
    Guid Id,
    string FullName,
    string Email,
    string? PhoneNumber,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static readonly Expression<Func<ApplicationUser, EmployeeDto>> Projection = u => new EmployeeDto(
        u.Id, u.FullName, u.Email!, u.PhoneNumber, u.IsActive, u.CreatedAt, u.UpdatedAt);

    private static readonly Func<ApplicationUser, EmployeeDto> Map = Projection.Compile();

    public static EmployeeDto From(ApplicationUser user) => Map(user);
}

/// <summary>Detail view: the employee plus a summary of their visit workload.</summary>
public record EmployeeDetailsDto(EmployeeDto Employee, int OpenVisitCount, int SubmittedVisitCount);

/// <summary>Returned on deactivation: open visits stay assigned and need reassignment (BR-13).</summary>
public record DeactivateEmployeeResponse(EmployeeDto Employee, int OpenVisitCount);

public record CreateEmployeeRequest
{
    [Required, MaxLength(150)]
    public string FullName { get; init; } = "";

    /// <summary>Used as the login name.</summary>
    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; init; } = "";

    [MaxLength(30), RegularExpression(@"^\+?[0-9][0-9 \-]{6,28}$", ErrorMessage = "Enter a valid phone number.")]
    public string? PhoneNumber { get; init; }

    /// <summary>Initial password chosen by the manager. Policy: 8+ characters with upper, lower and a digit.</summary>
    [Required, MaxLength(128)]
    public string Password { get; init; } = "";
}

public record UpdateEmployeeRequest
{
    [Required, MaxLength(150)]
    public string FullName { get; init; } = "";

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; init; } = "";

    [MaxLength(30), RegularExpression(@"^\+?[0-9][0-9 \-]{6,28}$", ErrorMessage = "Enter a valid phone number.")]
    public string? PhoneNumber { get; init; }
}

public record ResetPasswordRequest
{
    [Required, MaxLength(128)]
    public string NewPassword { get; init; } = "";
}

public class EmployeeListQuery : PageQuery
{
    /// <summary>Matches name, email or phone (case-insensitive, partial).</summary>
    [MaxLength(100)]
    public string? Search { get; init; }

    public bool? IsActive { get; init; }
}
