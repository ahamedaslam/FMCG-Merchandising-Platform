using System.Security.Cryptography;
using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Domain;
using FieldOps.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace FieldOps.Api.Features.Demo;

/// <summary>
/// The one-click demo (Demo:Enabled). Visitors sign in to shared demo accounts; the first demo sign-in
/// of each business day (Riyadh) first replaces all business data with a fresh sample whose visits are
/// dated around that day, so every visitor sees "today's" work, an overdue visit, submitted reports, etc.
///
/// The sample is built with the same domain methods the API uses (Visit.Create, Start, RecordCheck,
/// Submit, Cancel), so it obeys the same rules (BR-3, BR-4, BR-9, BR-10, ...) as real data.
/// </summary>
public class DemoService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    IFileStorage files,
    IBusinessClock clock,
    IOptions<DemoOptions> options,
    ILogger<DemoService> logger)
{
    public bool Enabled => options.Value.Enabled;

    /// <summary>The demo account for the role, after making sure today's demo data exists.</summary>
    public async Task<ApplicationUser> GetAccountAsync(DemoRole role, CancellationToken ct)
    {
        if (!Enabled)
            throw new NotFoundException("The demo is not available on this server.");

        await ResetIfNewDayAsync(ct);

        var email = role == DemoRole.Manager ? DemoAccounts.ManagerEmail : DemoAccounts.EmployeeEmail;
        return await users.FindByEmailAsync(email)
            ?? throw new InvalidOperationException($"The demo {role} account is missing.");
    }

    private async Task ResetIfNewDayAsync(CancellationToken ct)
    {
        var today = clock.Today;
        if (await db.DemoResets.AnyAsync(r => r.Day == today, ct))
            return;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Claim today's reset first. A visitor signing in at the same moment waits here until this
        // transaction ends, then gets a duplicate-key error: by then the fresh data is committed.
        db.DemoResets.Add(new DemoReset { Day = today, ResetAt = clock.UtcNow });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return; // disposing the transaction rolls it back
        }

        var imageKeys = await DeleteBusinessDataAsync(ct);
        await SeedAsync(today, ct);
        await transaction.CommitAsync(ct);

        // Files are not part of the database transaction, so they are removed only after the commit.
        foreach (var key in imageKeys)
        {
            try { await files.DeleteAsync(key, CancellationToken.None); }
            catch (Exception e) { logger.LogWarning(e, "Could not delete stored file {Key}", key); }
        }

        logger.LogInformation("Demo data reset for {Day}", today);
    }

    /// <summary>
    /// Deletes everything visitors can create, children before the rows they point to. Kept: manager
    /// accounts (the owner's own sign-in too), the demo employee account (so its id stays the same),
    /// roles, sign-in keys and the reset log.
    /// </summary>
    private async Task<List<string>> DeleteBusinessDataAsync(CancellationToken ct)
    {
        var imageKeys = await db.Products.Where(p => p.ImageKey != null).Select(p => p.ImageKey!).ToListAsync(ct);

        await db.VisitIssues.ExecuteDeleteAsync(ct);
        await db.VisitProductChecks.ExecuteDeleteAsync(ct);
        await db.Visits.ExecuteDeleteAsync(ct);
        await db.Products.ExecuteDeleteAsync(ct);
        await db.ProductImports.ExecuteDeleteAsync(ct);
        await db.Stores.ExecuteDeleteAsync(ct);

        // Identity's role/claim/login/token rows of these users go with them (ON DELETE CASCADE).
        var demoEmployee = DemoAccounts.EmployeeEmail.ToUpperInvariant();
        await db.Employees().Where(u => u.NormalizedEmail != demoEmployee).ExecuteDeleteAsync(ct);

        return imageKeys;
    }

    private async Task SeedAsync(DateOnly today, CancellationToken ct)
    {
        var now = clock.UtcNow;

        // ── People ──
        var manager = await EnsureAccountAsync(DemoAccounts.ManagerEmail, DemoAccounts.ManagerName, Roles.Manager);
        var ahmed = await EnsureAccountAsync(DemoAccounts.EmployeeEmail, DemoAccounts.EmployeeName, Roles.Employee);
        var sara = await EnsureAccountAsync("sara.alotaibi@example.com", "Sara Al-Otaibi", Roles.Employee);
        var omar = await EnsureAccountAsync("omar.alzahrani@example.com", "Omar Al-Zahrani", Roles.Employee);
        await EnsureAccountAsync("khalid.almutairi@example.com", "Khalid Al-Mutairi", Roles.Employee, active: false);

        // ── Master data (fictional stores and brands) ──
        var palmGrove = new Store("Palm Grove Market", "King Fahd Rd, Al Olaya", "Riyadh", "Faisal Al-Dosari", null);
        var desertRose = new Store("Desert Rose Supermarket", "Prince Sultan Rd, Al Malaz", "Riyadh", "Nora Al-Shehri", null);
        var falcon = new Store("Falcon Fresh Hypermarket", "Northern Ring Rd, Al Yasmin", "Riyadh", "Majed Al-Ghamdi", null);
        var oasis = new Store("Oasis Daily Mart", "Takhassusi St, Al Rahmaniyah", "Riyadh", "Huda Al-Anazi", null);
        var najd = new Store("Najd Corner Grocery", "Imam Saud Rd, Al Nakheel", "Riyadh", "Turki Al-Subaie", null);
        var redSea = new Store("Red Sea Family Market", "Tahlia St, Al Andalus", "Jeddah", "Reem Al-Harthi", null);
        var closed = new Store("Crescent Express", "Olaya St, Al Sulimaniyah", "Riyadh", null, null);
        closed.Deactivate();
        db.Stores.AddRange(palmGrove, desertRose, falcon, oasis, najd, redSea, closed);

        var water = new Product("SKU-WATER-500", "Mineral Water 500ml", "Clearspring", "Beverages");
        var juice = new Product("SKU-JUICE-1L", "Orange Juice 1L", "Sunvale", "Beverages");
        var chips = new Product("SKU-CHIPS-150", "Potato Chips 150g", "Crunchy", "Snacks");
        var soap = new Product("SKU-SOAP-125", "Hand Soap 125g", "Puraleaf", "Personal Care");
        var rice = new Product("SKU-RICE-5KG", "Basmati Rice 5kg", "Golden Field", "Staples");
        var dates = new Product("SKU-DATES-1KG", "Premium Dates 1kg", "Golden Field", "Staples");
        var yogurt = new Product("SKU-YOGURT-400", "Greek Yogurt 400g", "Sunvale", "Dairy");
        var detergent = new Product("SKU-DETERG-3L", "Laundry Detergent 3L", "Puraleaf", "Household");
        var discontinued = new Product("SKU-CHIPS-40", "Potato Chips 40g", "Crunchy", "Snacks");
        discontinued.Deactivate();
        db.Products.AddRange(water, juice, chips, soap, rice, dates, yogurt, detergent, discontinued);

        await db.SaveChangesAsync(ct); // the visits below need the ids

        // ── Visits around today ──
        var assignedAt = new List<(Visit Visit, DateTimeOffset At)>();

        Visit Plan(ApplicationUser employee, Store store, int days, string? instructions, params Product[] items)
        {
            var day = today.AddDays(days);
            // A visit for a past day was planned before that day came, so BR-2 is checked against that day.
            var visit = Visit.Create(store.Id, employee.Id, day, instructions, items.Select(p => p.Id),
                manager.Id, today: day < today ? day : today);
            db.Visits.Add(visit);
            if (day <= today)
                assignedAt.Add((visit, clock.At(day.AddDays(-1), new TimeOnly(16, 30)))); // "assigned yesterday afternoon"
            return visit;
        }

        DateTimeOffset At(int days, int hour, int minute) => clock.At(today.AddDays(days), new TimeOnly(hour, minute));

        // Started earlier today, but never before midnight and never in the future.
        var startOfToday = clock.At(today, TimeOnly.MinValue);
        var startedToday = now.AddMinutes(-50) > startOfToday ? now.AddMinutes(-50) : startOfToday;
        DateTimeOffset SinceStart(double share) => startedToday + (now - startedToday) * share;

        // Ahmed (the demo employee): two visits today, one in progress, plus upcoming, overdue and past ones.
        Plan(ahmed, palmGrove, 0, "Check the beverage aisle and the snack end-cap.", water, juice, chips);

        var inProgress = Plan(ahmed, desertRose, 0, "Focus on the staples aisle; the dates promotion starts this week.", rice, dates, soap, yogurt);
        inProgress.Start(today, startedToday);
        inProgress.RecordCheck(rice.Id, StockStatus.Available, null, SinceStart(0.3));
        inProgress.RecordCheck(dates.Id, StockStatus.LowStock, "Only 4 boxes left on the shelf; next delivery is on Thursday.", SinceStart(0.6));
        inProgress.AddIssue(IssueCategory.PricingLabel, dates.Id, "Shelf label shows SAR 32, the till charges SAR 35.", SinceStart(0.7));

        Plan(ahmed, falcon, 1, null, water, yogurt, detergent);
        Plan(ahmed, oasis, 3, "New planogram for household products.", soap, detergent);
        Plan(ahmed, najd, -1, "Count the chips facings and check the juice chiller.", juice, chips); // overdue

        var submitted = Plan(ahmed, palmGrove, -2, "Check the juice promotion stand.", water, juice, chips);
        submitted.Start(today.AddDays(-2), At(-2, 9, 30));
        submitted.RecordCheck(water.Id, StockStatus.Available, null, At(-2, 9, 38));
        submitted.RecordCheck(juice.Id, StockStatus.OutOfStock, "Shelf empty; the store manager says the order was delayed.", At(-2, 9, 45));
        submitted.RecordCheck(chips.Id, StockStatus.LowStock, "Two rows left; refill requested from the store team.", At(-2, 9, 52));
        submitted.AddIssue(IssueCategory.ShelfPlacement, chips.Id, "Chips moved from eye level to the bottom shelf.", At(-2, 9, 55));
        submitted.AddIssue(IssueCategory.PromotionNotExecuted, null, "The 2-for-1 juice promotion stand was not set up.", At(-2, 10, 0));
        submitted.SetEmployeeNotes("Store manager was helpful. Please follow up on the juice delivery.", At(-2, 10, 5));
        submitted.Submit(At(-2, 10, 6));

        var allGood = Plan(ahmed, falcon, -4, null, water, yogurt, detergent);
        allGood.Start(today.AddDays(-4), At(-4, 11, 0));
        allGood.RecordCheck(water.Id, StockStatus.Available, null, At(-4, 11, 8));
        allGood.RecordCheck(yogurt.Id, StockStatus.Available, null, At(-4, 11, 12));
        allGood.RecordCheck(detergent.Id, StockStatus.Available, null, At(-4, 11, 17));
        allGood.SetEmployeeNotes("All products available and well placed.", At(-4, 11, 20));
        allGood.Submit(At(-4, 11, 21));

        Plan(ahmed, oasis, -3, null, soap, detergent)
            .Cancel("The store was closed for stock-taking.", manager.Id, At(-3, 7, 45));

        // Sara
        Plan(sara, falcon, 0, null, rice, dates);
        Plan(sara, oasis, 2, null, water, juice, soap);

        var damaged = Plan(sara, desertRose, -1, null, water, yogurt, dates);
        damaged.Start(today.AddDays(-1), At(-1, 10, 15));
        damaged.RecordCheck(water.Id, StockStatus.Available, null, At(-1, 10, 20));
        damaged.RecordCheck(yogurt.Id, StockStatus.LowStock, "Damaged tubs removed; 6 left on the shelf.", At(-1, 10, 28));
        damaged.RecordCheck(dates.Id, StockStatus.Available, null, At(-1, 10, 33));
        damaged.AddIssue(IssueCategory.DamagedProduct, yogurt.Id, "Three yogurt tubs had broken seals; removed from the shelf.", At(-1, 10, 30));
        damaged.AddIssue(IssueCategory.ExpiredProduct, dates.Id, "Two boxes past their expiry date at the back of the shelf.", At(-1, 10, 36));
        damaged.Submit(At(-1, 10, 41));

        var older = Plan(sara, palmGrove, -5, null, water, juice);
        older.Start(today.AddDays(-5), At(-5, 13, 0));
        older.RecordCheck(water.Id, StockStatus.Available, null, At(-5, 13, 6));
        older.RecordCheck(juice.Id, StockStatus.Available, null, At(-5, 13, 9));
        older.Submit(At(-5, 13, 12));

        // Omar
        Plan(omar, najd, 0, null, soap, detergent, water);
        Plan(omar, redSea, 2, null, juice, chips);

        var stuck = Plan(omar, redSea, -2, null, juice, chips, water); // started but never submitted: overdue
        stuck.Start(today.AddDays(-2), At(-2, 14, 0));
        stuck.RecordCheck(juice.Id, StockStatus.Available, null, At(-2, 14, 9));

        var outOfRice = Plan(omar, desertRose, -3, null, rice, dates, soap);
        outOfRice.Start(today.AddDays(-3), At(-3, 9, 0));
        outOfRice.RecordCheck(rice.Id, StockStatus.OutOfStock, "Supplier stock-out across Riyadh; expected next week.", At(-3, 9, 7));
        outOfRice.RecordCheck(dates.Id, StockStatus.Available, null, At(-3, 9, 11));
        outOfRice.RecordCheck(soap.Id, StockStatus.Available, null, At(-3, 9, 14));
        outOfRice.AddIssue(IssueCategory.Other, null, "The store asked for new shelf dividers.", At(-3, 9, 16));
        outOfRice.Submit(At(-3, 9, 20));

        var earlier = now.AddMinutes(-30) > startOfToday ? now.AddMinutes(-30) : now;
        Plan(omar, palmGrove, 1, null, water, chips)
            .Cancel("The store asked to move the visit to next week.", manager.Id, earlier);

        await db.SaveChangesAsync(ct);

        // SaveChanges stamps CreatedAt with "now"; a visit for today or earlier was assigned before its day.
        foreach (var (visit, at) in assignedAt)
            await db.Visits.Where(v => v.Id == visit.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.CreatedAt, at), ct);
    }

    /// <summary>
    /// Finds or creates a demo account. New accounts get a long random password that is never shown or
    /// stored anywhere, so they can only be used through the demo sign-in (or after a manager sets a password).
    /// </summary>
    private async Task<ApplicationUser> EnsureAccountAsync(string email, string fullName, string role, bool active = true)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                IsActive = active
            };
            ThrowIfFailed(await users.CreateAsync(user, RandomPassword()), "create a demo account");
        }
        else if (user.IsActive != active || user.FullName != fullName)
        {
            user.IsActive = active;
            user.FullName = fullName;
            ThrowIfFailed(await users.UpdateAsync(user), "update a demo account");
        }

        if (!await users.IsInRoleAsync(user, role))
            ThrowIfFailed(await users.AddToRoleAsync(user, role), "assign a demo role");

        return user;
    }

    /// <summary>Random, and always meets the password rules (upper, lower, digit, length).</summary>
    private static string RandomPassword() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)) + "Aa1";

    private static void ThrowIfFailed(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Could not {operation}: {string.Join(", ", result.Errors.Select(e => e.Code))}");
    }
}
