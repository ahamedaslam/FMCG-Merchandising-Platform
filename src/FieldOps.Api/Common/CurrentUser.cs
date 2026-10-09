using System.Security.Claims;

namespace FieldOps.Api.Common;

/// <summary>
/// Who is calling, taken from the authentication cookie's claims (BR-14).
/// Services use this instead of any employee id sent in a request body or URL.
/// </summary>
public interface ICurrentUser
{
    Guid Id { get; }
    bool IsManager { get; }
}

public class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal Principal =>
        accessor.HttpContext?.User ?? throw new InvalidOperationException("No HTTP context.");

    public Guid Id
    {
        get
        {
            var value = Principal.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out var id)
                ? id
                : throw new InvalidOperationException("The current request is not authenticated.");
        }
    }

    public bool IsManager => Principal.IsInRole(Roles.Manager);
}
