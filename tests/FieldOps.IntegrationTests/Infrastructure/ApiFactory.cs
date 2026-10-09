using FieldOps.Api.Common;
using FieldOps.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Testcontainers.PostgreSql;

namespace FieldOps.IntegrationTests.Infrastructure;

/// <summary>
/// Runs the real API in memory against a real, throwaway PostgreSQL database.
///
/// Database source, in order:
///  1. FIELDOPS_TEST_ADMIN_CONNECTION set → a new database "fieldops_test_xxxx" is created on that
///     server for this test run and dropped afterwards. Use with a local PostgreSQL (no Docker).
///  2. Otherwise → Testcontainers starts a disposable postgres:17 container (requires Docker).
/// Never point this at a database you care about: tests create and drop their own database only.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string ManagerEmail = "manager@test.local";
    public const string ManagerPassword = "Manager#2026";

    /// <summary>Frozen clock: Monday 12 Oct 2026, 09:00 in Riyadh.</summary>
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 10, 12, 6, 0, 0, TimeSpan.Zero));

    private PostgreSqlContainer? _container;
    private string? _adminConnection;
    private string _databaseName = "";
    private string _connectionString = "";

    public async Task InitializeAsync()
    {
        _adminConnection = Environment.GetEnvironmentVariable("FIELDOPS_TEST_ADMIN_CONNECTION");

        if (string.IsNullOrWhiteSpace(_adminConnection))
        {
            _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await _container.StartAsync();
            _connectionString = _container.GetConnectionString();
        }
        else
        {
            _databaseName = $"fieldops_test_{Guid.NewGuid():N}"[..26];
            await using (var admin = new NpgsqlConnection(_adminConnection))
            {
                await admin.OpenAsync();
                await using var create = new NpgsqlCommand($"CREATE DATABASE \"{_databaseName}\"", admin);
                await create.ExecuteNonQueryAsync();
            }
            _connectionString = new NpgsqlConnectionStringBuilder(_adminConnection) { Database = _databaseName }.ToString();
        }

        // Apply the real migrations, exactly as `dotnet ef database update` would.
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new AppDbContext(options, TimeProvider.System);
        await db.Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // A stand-in for the built React app, so the SPA fallback can be tested without npm.
        var webRoot = Directory.CreateTempSubdirectory("fieldops-wwwroot-").FullName;
        File.WriteAllText(Path.Combine(webRoot, "index.html"), "<!doctype html><title>FieldOps SPA</title>");
        builder.UseWebRoot(webRoot);
        builder.UseSetting("ConnectionStrings:Default", _connectionString);
        builder.UseSetting("Seed:ManagerEmail", ManagerEmail);
        builder.UseSetting("Seed:ManagerPassword", ManagerPassword);
        builder.UseSetting("Seed:ManagerName", "Test Manager");

        builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    /// <summary>A client with its own cookie jar, sending the CSRF header like the real frontend.</summary>
    public HttpClient CreateApiClient()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add(CsrfHeaderMiddleware.HeaderName, "tests");
        return client;
    }

    /// <summary>Direct database access for arranging data and asserting what was persisted.</summary>
    public async Task WithDbAsync(Func<AppDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();

        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
        else if (_adminConnection is not null)
        {
            NpgsqlConnection.ClearAllPools();
            await using var admin = new NpgsqlConnection(_adminConnection);
            await admin.OpenAsync();
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)", admin);
            await drop.ExecuteNonQueryAsync();
        }
    }
}

/// <summary>All integration test classes share one API instance and database per run.</summary>
[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
