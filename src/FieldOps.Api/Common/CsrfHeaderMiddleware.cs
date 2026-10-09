using Microsoft.AspNetCore.Mvc;

namespace FieldOps.Api.Common;

/// <summary>
/// Second layer of CSRF protection, after SameSite=Strict cookies.
/// Every state-changing /api request must carry a custom header. Our API client always sends it;
/// a malicious page's HTML form cannot add custom headers, and cross-origin fetch with custom
/// headers is blocked by CORS preflight.
/// </summary>
public class CsrfHeaderMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-FieldOps-Client";

    public async Task InvokeAsync(HttpContext context, IProblemDetailsService problems)
    {
        var request = context.Request;
        var isUnsafeMethod = !(HttpMethods.IsGet(request.Method)
                               || HttpMethods.IsHead(request.Method)
                               || HttpMethods.IsOptions(request.Method));

        if (isUnsafeMethod
            && request.Path.StartsWithSegments("/api")
            && !request.Headers.ContainsKey(HeaderName))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await problems.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Missing required header.",
                    Detail = $"State-changing requests must include the {HeaderName} header."
                }
            });
            return;
        }

        await next(context);
    }
}
