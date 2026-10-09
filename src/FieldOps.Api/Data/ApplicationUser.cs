using FieldOps.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace FieldOps.Api.Data;

/// <summary>
/// The login identity for managers and field employees.
/// Identity already stores Email, UserName, PhoneNumber and the password hash;
/// we only add what Identity lacks. There is no separate EmployeeProfile table (see Phase 3 notes).
/// The user's role (Manager / Employee) lives in Identity's user-roles table.
/// </summary>
public class ApplicationUser : IdentityUser<Guid>, ITimestamped
{
    public string FullName { get; set; } = null!;

    /// <summary>Inactive users cannot log in and cannot receive new visits (BR-1, BR-13).</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
