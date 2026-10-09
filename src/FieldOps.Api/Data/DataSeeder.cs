using FieldOps.Api.Common;
using FieldOps.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Data;

/// <summary>
/// Startup seeding. Idempotent: safe to run on every start.
///  - Roles: every environment (the app cannot work without them).
///  - First manager: every environment, only if no manager exists, credentials from configuration
///    (user-secrets locally, environment variables when deployed; never committed).
///  - Sample products: Development only.
/// Stores, employees and visits are NOT seeded: creating them is the ABC Supermarket scenario itself.
/// </summary>
public class DataSeeder(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole<Guid>> roles,
    IConfiguration config,
    IHostEnvironment env,
    ILogger<DataSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        foreach (var role in new[] { Roles.Manager, Roles.Employee })
        {
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole<Guid>(role));
        }

        await SeedFirstManagerAsync();

        if (env.IsDevelopment())
            await SeedSampleProductsAsync(ct);
    }

    private async Task SeedFirstManagerAsync()
    {
        if ((await users.GetUsersInRoleAsync(Roles.Manager)).Count > 0)
            return;

        var email = config["Seed:ManagerEmail"];
        var password = config["Seed:ManagerPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No manager exists and Seed:ManagerEmail / Seed:ManagerPassword are not configured.");
            return;
        }

        var manager = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = config["Seed:ManagerName"] ?? "Operations Manager"
        };

        var created = await users.CreateAsync(manager, password);
        if (!created.Succeeded)
        {
            // Log error codes only, never the password.
            logger.LogError("Seeding manager failed: {Errors}",
                string.Join(", ", created.Errors.Select(e => e.Code)));
            return;
        }

        await users.AddToRoleAsync(manager, Roles.Manager);
        logger.LogInformation("Seeded first manager account {UserId}", manager.Id);
    }

    private async Task SeedSampleProductsAsync(CancellationToken ct)
    {
        if (await db.Products.AnyAsync(ct))
            return;

        db.Products.AddRange(
            new Product("SKU-WATER-500", "Mineral Water 500ml", "Clearspring", "Beverages"),
            new Product("SKU-JUICE-1L", "Orange Juice 1L", "Sunvale", "Beverages"),
            new Product("SKU-CHIPS-150", "Potato Chips 150g", "Crunchy", "Snacks"),
            new Product("SKU-SOAP-125", "Hand Soap 125g", "Puraleaf", "Personal Care"),
            new Product("SKU-RICE-5KG", "Basmati Rice 5kg", "Golden Field", "Staples"));

        await db.SaveChangesAsync(ct);
    }
}
