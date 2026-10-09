using FieldOps.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FieldOps.Api.Common;

/// <summary>
/// Turns exceptions into RFC 7807 Problem Details. Known business exceptions become 4xx with a
/// safe message; anything else becomes a generic 500. Stack traces and SQL never reach the client.
/// </summary>
public class GlobalExceptionHandler(IProblemDetailsService problems, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var problem = Map(exception);

        if (problem.Status >= 500)
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
        else
            logger.LogWarning("Request rejected ({Status}): {Reason}", problem.Status, exception.Message);

        context.Response.StatusCode = problem.Status ?? 500;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    private static ProblemDetails Map(Exception exception) => exception switch
    {
        BusinessRuleException e => WithDetails(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Business rule violated.",
            Detail = e.Message
        }, e.Details),

        InvalidVisitStateException e => new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Invalid visit status.",
            Detail = e.Message
        },

        NotFoundException e => new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = "Not found.",
            Detail = e.Message
        },

        RequestValidationException e => new HttpValidationProblemDetails(e.Errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more validation errors occurred."
        },

        ConflictException e => new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Conflict.",
            Detail = e.Message
        },

        // Someone else changed the same row since it was read (xmin mismatch).
        DbUpdateConcurrencyException => new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Concurrent update.",
            Detail = "This record was changed by another request. Reload it and try again."
        },

        // Database constraints are the last line of defence. Services check rules first, so
        // reaching these usually means a race (e.g. two managers creating the same visit at once).
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Duplicate record.",
            Detail = "A record with the same unique values already exists."
        },

        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } => new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Related record conflict.",
            Detail = "The record is referenced by, or refers to, data that does not allow this change."
        },

        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.CheckViolation } } => new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid data.",
            Detail = "The request violates a data rule."
        },

        BadHttpRequestException e => new ProblemDetails
        {
            Status = e.StatusCode,
            Title = "Bad request."
        },

        _ => new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Detail = "Please try again. If the problem continues, contact support with the trace id."
        }
    };

    private static ProblemDetails WithDetails(ProblemDetails problem, IReadOnlyList<string> details)
    {
        if (details.Count > 0)
            problem.Extensions["details"] = details;
        return problem;
    }
}
