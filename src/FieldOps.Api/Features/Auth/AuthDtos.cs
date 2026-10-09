using System.ComponentModel.DataAnnotations;

namespace FieldOps.Api.Features.Auth;

public record LoginRequest
{
    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; init; } = "";

    [Required, MaxLength(128)]
    public string Password { get; init; } = "";
}

/// <summary>What the frontend needs to show the right menu. Never includes credentials.</summary>
public record CurrentUserDto(Guid Id, string Email, string FullName, string Role);
