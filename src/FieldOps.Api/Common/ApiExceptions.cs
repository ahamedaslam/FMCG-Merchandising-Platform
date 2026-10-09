namespace FieldOps.Api.Common;

/// <summary>
/// The resource doesn't exist, OR it exists but belongs to someone else.
/// Both cases return 404 so an employee can't probe for other employees' visits.
/// </summary>
public class NotFoundException(string message) : Exception(message);

/// <summary>The request conflicts with existing data (e.g. duplicate SKU). Mapped to 409.</summary>
public class ConflictException(string message) : Exception(message);

/// <summary>
/// Field-level validation found by the service rather than by DTO attributes (e.g. Identity's
/// password policy). Mapped to the same 400 ValidationProblemDetails shape as attribute errors,
/// so the frontend handles both identically.
/// </summary>
public class RequestValidationException(IDictionary<string, string[]> errors)
    : Exception("One or more validation errors occurred.")
{
    public IDictionary<string, string[]> Errors { get; } = errors;
}
