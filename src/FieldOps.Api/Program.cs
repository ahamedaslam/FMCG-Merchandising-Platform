using System.Text.Json.Serialization;
using FieldOps.Api.Common;
using FieldOps.Api.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ── Logging: readable in development, structured JSON everywhere else ──
builder.Logging.ClearProviders();
if (builder.Environment.IsDevelopment())
    builder.Logging.AddSimpleConsole(o => { o.SingleLine = true; o.TimestampFormat = "HH:mm:ss "; });
else
    builder.Logging.AddJsonConsole();

// ── Services ──
builder.Services.AddFieldOpsData();
builder.Services.AddFieldOpsStorage(builder.Configuration);
builder.Services.AddFieldOpsAuth(builder.Environment);
builder.Services.AddFieldOpsFeatures();

builder.Services
    .AddControllers()
    // Enums travel as names ("OutOfStock"). Numbers are refused so "stockStatus": 99 can't sneak in
    // an undefined value.
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
// The OpenAPI generator reads these (minimal-API) JSON options, not the controllers' ones above.
// Without the same converter here, Swagger would document enums as integers the API then refuses.
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
    ctx.ProblemDetails.Extensions.TryAdd("traceId", ctx.HttpContext.TraceIdentifier));
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddOpenApi();

// CORS is only needed if the frontend is ever served from a different origin.
// In development Vite proxies /api, and in production the API serves the frontend.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (allowedOrigins.Length > 0)
{
    builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
        .WithOrigins(allowedOrigins)
        .AllowCredentials()
        .AllowAnyMethod()
        .WithHeaders("Content-Type", CsrfHeaderMiddleware.HeaderName)));
}

// ── Deployment settings (both off unless configured; see README "Docker / deployment") ──

// The keys that encrypt the session cookie. By default they live in the user profile; in a container
// that folder disappears with the container, and every redeploy would sign everyone out.
// On a host with no permanent disk at all (e.g. Render's free plan), keep them in the database instead.
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (builder.Configuration.GetValue<bool>("DataProtection:StoreInDatabase"))
{
    builder.Services.AddDataProtection().SetApplicationName("FieldOps");
    builder.Services.AddOptions<Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions>()
        .Configure<IServiceScopeFactory>((o, scopes) => o.XmlRepository = new DatabaseXmlRepository(scopes));
}
else if (!string.IsNullOrWhiteSpace(keysPath))
{
    builder.Services.AddDataProtection()
        .SetApplicationName("FieldOps")
        .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}

// Behind a reverse proxy that handles HTTPS, the API itself only sees plain HTTP. Trusting the
// proxy's X-Forwarded-Proto/For headers lets it know the user's request was HTTPS (secure cookie,
// no redirect loop) and log the user's real IP. Enable only when the API is reachable solely
// through that proxy: any client could otherwise send these headers.
var behindProxy = builder.Configuration.GetValue<bool>("ForwardedHeaders:Enabled");
if (behindProxy)
{
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear(); // the proxy's address in a container network isn't known in advance
        o.KnownProxies.Clear();
    });
}

var app = builder.Build();

// ── Pipeline (order matters) ──
if (behindProxy)
    app.UseForwardedHeaders(); // first, so everything after sees the original scheme and IP

app.UseExceptionHandler();
app.UseStatusCodePages(); // gives bare 401/403/404 responses a Problem Details body

if (app.Environment.IsProduction() || app.Environment.IsStaging())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous(); // /openapi/v1.json
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "FieldOps API v1");
        // Swagger UI's "Try it out" must send the CSRF header like our frontend does.
        o.UseRequestInterceptor(
            $"(req) => {{ req.headers['{CsrfHeaderMiddleware.HeaderName}'] = 'swagger'; return req; }}");
    });
}

// Phase 5: the built React app is served from wwwroot.
app.UseDefaultFiles();
app.UseStaticFiles();

if (allowedOrigins.Length > 0)
    app.UseCors();

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<CsrfHeaderMiddleware>();

app.MapControllers();

// Unknown /api/... addresses are API errors (404 Problem Details), never the React page.
// Literal segments outrank catch-alls, so real API routes are unaffected.
app.Map("/api/{**rest}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not found."))
    .AllowAnonymous()
    .ExcludeFromDescription();

// Every other unknown path is a client-side route (e.g. /dashboard): serve the React app.
app.MapFallbackToFile("index.html").AllowAnonymous();

await SeedAsync(app);
app.Run();

static async Task SeedAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    // Migrations are applied explicitly (dotnet ef database update), never at startup.
    var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
    if (pending.Count > 0)
    {
        logger.LogWarning(
            "Database has {Count} pending migration(s); seeding skipped. Run: dotnet ef database update",
            pending.Count);
        return;
    }

    await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync();
}

// Lets the integration tests' WebApplicationFactory<Program> find this entry point.
public partial class Program;
