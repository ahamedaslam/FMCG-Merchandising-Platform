using FieldOps.Api.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Common;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddFieldOpsData(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IBusinessClock, BusinessClock>();

        // The connection string is read when the DbContext is first created, not at startup,
        // so tests can supply their own database through configuration.
        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException(
                    "ConnectionStrings:Default is not configured. Set it with dotnet user-secrets or the ConnectionStrings__Default environment variable.");

            options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
        });

        services.AddScoped<DataSeeder>();
        return services;
    }

    /// <summary>Where uploaded files go (Storage:Provider). Unknown providers fail at startup, not on first upload.</summary>
    public static IServiceCollection AddFieldOpsStorage(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(StorageOptions.Section);
        services.Configure<StorageOptions>(section);

        var settings = section.Get<StorageOptions>() ?? new StorageOptions();
        if (settings.Provider.Equals("Local", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IFileStorage, LocalFileStorage>();
        }
        else if (settings.Provider.Equals("S3", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton(S3FileStorage.CreateClient(settings.S3)); // checks the settings now, at startup
            services.AddSingleton<IFileStorage, S3FileStorage>();
        }
        else if (settings.Provider.Equals("Database", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IFileStorage, DatabaseFileStorage>(); // uses the request's AppDbContext
        }
        else
        {
            throw new InvalidOperationException($"Storage:Provider '{settings.Provider}' is not supported. Use 'Local', 'S3' or 'Database'.");
        }
        return services;
    }

    /// <summary>One line per feature module's services.</summary>
    public static IServiceCollection AddFieldOpsFeatures(this IServiceCollection services)
    {
        services.AddScoped<Features.Stores.StoreService>();
        services.AddScoped<Features.Products.ProductService>();
        services.AddScoped<Features.Products.ProductImageService>();
        services.AddScoped<Features.Employees.EmployeeService>();
        services.AddScoped<Features.Visits.VisitQueries>();
        services.AddScoped<Features.Visits.VisitAssignmentService>();
        services.AddScoped<Features.MyVisits.MyVisitService>();
        services.AddScoped<Features.Dashboard.DashboardService>();
        services.AddScoped<Features.Reports.ReportService>();
        services.AddOptions<Features.Demo.DemoOptions>().BindConfiguration(Features.Demo.DemoOptions.Section);
        services.AddScoped<Features.Demo.DemoService>();
        return services;
    }

    public static IServiceCollection AddFieldOpsAuth(this IServiceCollection services, IHostEnvironment env)
    {
        services
            .AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedAccount = false; // managers create accounts; no email flow in MVP

                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        // How often an open session re-checks the user's security stamp. Deactivating an employee
        // changes their stamp, so an already-logged-in employee is signed out within this interval.
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "fieldops.auth";
            options.Cookie.HttpOnly = true;                 // JavaScript cannot read it, so XSS cannot steal it
            options.Cookie.SameSite = SameSiteMode.Strict;  // not sent on cross-site requests (CSRF layer 1)
            options.Cookie.SecurePolicy = env.IsProduction() || env.IsStaging()
                ? CookieSecurePolicy.Always
                : CookieSecurePolicy.SameAsRequest;         // allows plain-http localhost and test servers
            options.ExpireTimeSpan = TimeSpan.FromHours(8); // one work shift
            options.SlidingExpiration = true;

            // This is an API: answer with status codes, never redirect to a login page.
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        services.AddAuthorizationBuilder()
            // Every endpoint requires a logged-in user unless it explicitly says [AllowAnonymous].
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.ManagerOnly, p => p.RequireAuthenticatedUser().RequireRole(Roles.Manager))
            .AddPolicy(Policies.EmployeeOnly, p => p.RequireAuthenticatedUser().RequireRole(Roles.Employee));

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        return services;
    }
}
