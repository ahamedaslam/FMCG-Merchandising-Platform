using System.ComponentModel.DataAnnotations;

namespace FieldOps.Api.Features.Demo;

/// <summary>Whether this server offers the one-click demo sign-in.</summary>
public record DemoInfoDto(bool Enabled);

public record DemoSignInRequest
{
    /// <summary>Which shared demo account to use: "Manager" or "Employee".</summary>
    [Required]
    public DemoRole? Role { get; init; }
}
