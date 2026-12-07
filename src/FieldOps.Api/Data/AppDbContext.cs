using FieldOps.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options, TimeProvider clock)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImport> ProductImports => Set<ProductImport>();
    public DbSet<Visit> Visits => Set<Visit>();
    public DbSet<VisitProductCheck> VisitProductChecks => Set<VisitProductCheck>();
    public DbSet<VisitIssue> VisitIssues => Set<VisitIssue>();

    /// <summary>Only used with Storage:Provider = Database and DataProtection:StoreInDatabase.</summary>
    public DbSet<StoredFile> StoredFiles => Set<StoredFile>();
    public DbSet<DataProtectionKeyRow> DataProtectionKeys => Set<DataProtectionKeyRow>();

    /// <summary>Only used with Demo:Enabled: the days on which the demo data was reset.</summary>
    public DbSet<Features.Demo.DemoReset> DemoResets => Set<Features.Demo.DemoReset>();

    /// <summary>Users in the Employee role, as one SQL query (no separate role lookup).</summary>
    public IQueryable<ApplicationUser> Employees() =>
        Users.Where(u => UserRoles.Any(ur => ur.UserId == u.Id &&
                                             Roles.Any(r => r.Id == ur.RoleId && r.NormalizedName == EmployeeRoleNormalized)));

    private const string EmployeeRoleNormalized = "EMPLOYEE"; // Roles.Employee upper-cased, as Identity stores it

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder); // Identity tables first

        // Identity names its tables explicitly ("AspNetUsers"), which the snake_case convention
        // does not override. Rename them so every table follows the same convention.
        builder.Entity<ApplicationUser>().ToTable("asp_net_users");
        builder.Entity<IdentityRole<Guid>>().ToTable("asp_net_roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("asp_net_user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("asp_net_user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("asp_net_user_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("asp_net_user_tokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("asp_net_role_claims");

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyTimestamps();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        ApplyTimestamps();
        return base.SaveChanges();
    }

    /// <summary>One place sets CreatedAt/UpdatedAt, always in UTC, from the injectable clock.</summary>
    private void ApplyTimestamps()
    {
        var now = clock.GetUtcNow();
        foreach (var entry in ChangeTracker.Entries<ITimestamped>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Property(e => e.CreatedAt).IsModified = false; // never rewrite creation time
            }
        }
    }
}
