using System.Net;
using System.Net.Http.Json;
using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Api.Features.Demo;
using FieldOps.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FieldOps.IntegrationTests;

/// <summary>
/// The one-click demo (Demo:Enabled = true), on its own database. Tests that need freshly reset data
/// move the server's clock to the next day first: the first demo sign-in of a day resets the data.
/// </summary>
[Collection(DemoCollection.Name)]
public class DemoTests(DemoApiFactory factory)
{
    private record MeResponse(Guid Id, string Email, string FullName, string Role);
    private record DemoInfoResponse(bool Enabled);

    private DateOnly Today => factory.Services.GetRequiredService<IBusinessClock>().Today; // Riyadh time, like the server

    private void NextDay() => factory.Clock.Advance(TimeSpan.FromDays(1));

    private async Task<(HttpClient Client, MeResponse Me)> TryAsAsync(string role)
    {
        var client = factory.CreateApiClient();
        var response = await client.PostAsJsonAsync("/api/demo/sign-in", new { role });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (client, await response.ReadAsync<MeResponse>());
    }

    private static async Task<int> CountAsync(HttpClient client, string path) =>
        (await client.GetFromJsonAsync<Paged<object>>(path, Json.Options))!.TotalCount;

    [Fact]
    public async Task The_login_page_is_told_that_the_demo_is_on()
    {
        var info = await factory.CreateClient().GetFromJsonAsync<DemoInfoResponse>("/api/demo", Json.Options);
        Assert.True(info!.Enabled);
    }

    [Fact]
    public async Task Try_as_manager_signs_in_to_the_demo_manager_and_shows_fresh_sample_data()
    {
        NextDay();
        var (manager, me) = await TryAsAsync("Manager");

        Assert.Equal(DemoAccounts.ManagerEmail, me.Email);
        Assert.Equal(Roles.Manager, me.Role);
        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync("/api/auth/me")).StatusCode); // a real session cookie

        var dashboard = await manager.GetFromJsonAsync<DashboardResponse>("/api/dashboard", Json.Options);
        Assert.Equal(Today, dashboard!.Today);
        Assert.Equal(new VisitCountsResponse(Total: 15, Pending: 7, InProgress: 1, Overdue: 2, Submitted: 5, Cancelled: 2), dashboard.Visits);
        Assert.True(dashboard.IssueCount > 0);
        Assert.True(dashboard.Stock.OutOfStock > 0);

        Assert.Equal(7, await CountAsync(manager, "/api/stores?pageSize=100"));     // 6 active + 1 inactive
        Assert.Equal(9, await CountAsync(manager, "/api/products?pageSize=100"));   // 8 active + 1 inactive
        Assert.Equal(4, await CountAsync(manager, "/api/employees?pageSize=100"));  // Ahmed, Sara, Omar + 1 inactive
    }

    [Fact]
    public async Task Try_as_field_employee_shows_Ahmeds_visits_and_he_can_start_todays_visit()
    {
        NextDay();
        var (ahmed, me) = await TryAsAsync("Employee");

        Assert.Equal(DemoAccounts.EmployeeEmail, me.Email);
        Assert.Equal(DemoAccounts.EmployeeName, me.FullName);
        Assert.Equal(Roles.Employee, me.Role);

        var visits = (await ahmed.GetFromJsonAsync<Paged<VisitSummaryResponse>>("/api/my/visits?pageSize=100", Json.Options))!.Items;
        Assert.Equal(8, visits.Count);
        Assert.All(visits, v => Assert.Equal(me.Id, v.EmployeeId));
        Assert.Contains(visits, v => v.State == "Overdue");
        Assert.Contains(visits, v => v.State == "Submitted");
        Assert.Contains(visits, v => v.State == "InProgress" && v.PlannedDate == Today);

        var ready = Assert.Single(visits, v => v.State == "Pending" && v.PlannedDate == Today);
        Assert.Equal(HttpStatusCode.OK, (await ahmed.PostAsync($"/api/my/visits/{ready.Id}/start", null)).StatusCode);

        // Still an employee: manager pages stay closed.
        Assert.Equal(HttpStatusCode.Forbidden, (await ahmed.GetAsync("/api/stores")).StatusCode);
    }

    [Fact]
    public async Task The_sample_reports_obey_the_same_rules_as_real_ones()
    {
        var (manager, _) = await TryAsAsync("Manager");
        var visits = (await manager.GetFromJsonAsync<Paged<VisitSummaryResponse>>("/api/visits?pageSize=100", Json.Options))!.Items;

        foreach (var summary in visits)
        {
            var visit = (await manager.GetFromJsonAsync<VisitDetailsResponse>($"/api/visits/{summary.Id}", Json.Options))!;
            Assert.NotEmpty(visit.ProductChecks); // BR-4

            if (visit.Status == "Submitted")
            {
                Assert.All(visit.ProductChecks, c => Assert.NotNull(c.StockStatus)); // BR-10
                Assert.All(visit.ProductChecks.Where(c => c.StockStatus is "LowStock" or "OutOfStock"),
                    c => Assert.False(string.IsNullOrWhiteSpace(c.Note)));            // BR-9
                Assert.True(visit.CreatedAt < visit.StartedAt && visit.StartedAt <= visit.SubmittedAt);
                Assert.True(visit.SubmittedAt <= factory.Clock.GetUtcNow());
            }

            if (visit.Status == "Cancelled")
                Assert.False(string.IsNullOrWhiteSpace(visit.Cancellation!.Reason)); // BR-11
        }
    }

    [Fact]
    public async Task The_shared_demo_employee_cannot_be_changed_but_other_employees_can()
    {
        var (manager, _) = await TryAsAsync("Manager");
        var employees = (await manager.GetFromJsonAsync<Paged<EmployeeResponse>>("/api/employees?pageSize=100", Json.Options))!.Items;
        var demo = Assert.Single(employees, e => e.Email == DemoAccounts.EmployeeEmail);
        var sara = Assert.Single(employees, e => e.Email == "sara.alotaibi@example.com");

        var update = await manager.PutAsJsonAsync($"/api/employees/{demo.Id}",
            new { fullName = "Someone Else", email = "taken@example.com" });
        Assert.Equal(HttpStatusCode.Conflict, update.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await manager.PostAsync($"/api/employees/{demo.Id}/deactivate", null)).StatusCode);
        var reset = await manager.PostAsJsonAsync($"/api/employees/{demo.Id}/reset-password", new { newPassword = "Stolen#2026" });
        Assert.Equal(HttpStatusCode.Conflict, reset.StatusCode);

        // Nothing changed, and the next visitor can still use the account.
        var (_, me) = await TryAsAsync("Employee");
        Assert.Equal(DemoAccounts.EmployeeName, me.FullName);

        // The other sample employees are ordinary accounts.
        var saraUpdate = await manager.PutAsJsonAsync($"/api/employees/{sara.Id}",
            new { fullName = "Sara Al-Otaibi", email = sara.Email, phoneNumber = "+966 11 000 0000" });
        Assert.Equal(HttpStatusCode.OK, saraUpdate.StatusCode);
    }

    [Fact]
    public async Task The_first_demo_sign_in_of_a_new_day_replaces_visitor_data_and_keeps_manager_accounts()
    {
        NextDay();
        var (manager, _) = await TryAsAsync("Manager");
        var storeName = $"Visitor store {Json.Unique()}";
        Assert.Equal(HttpStatusCode.Created, (await manager.PostAsJsonAsync("/api/stores",
            new { name = storeName, address = "Somewhere", city = "Riyadh" })).StatusCode);
        var employeeEmail = $"visitor-{Json.Unique()}@example.com";
        Assert.Equal(HttpStatusCode.Created, (await manager.PostAsJsonAsync("/api/employees",
            new { fullName = "Visitor Employee", email = employeeEmail, password = "Visitor#2026" })).StatusCode);

        // A product image the reset must clean up as well.
        var imageKey = $"products/demo-test-{Json.Unique()}.png";
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IFileStorage>()
                .SaveAsync(imageKey, new MemoryStream(new byte[] { 1, 2, 3 }), "image/png", CancellationToken.None);
        }
        await factory.WithDbAsync(db => db.Products.Where(p => p.Sku == "SKU-WATER-500")
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ImageKey, imageKey)));

        // Later the same day: no reset, the visitor's data is still there.
        await TryAsAsync("Employee");
        Assert.Equal(1, await CountAsync(manager, $"/api/stores?search={Uri.EscapeDataString(storeName)}"));

        NextDay();
        var (nextVisitor, _) = await TryAsAsync("Manager");

        Assert.Equal(0, await CountAsync(nextVisitor, $"/api/stores?search={Uri.EscapeDataString(storeName)}"));
        Assert.Equal(0, await CountAsync(nextVisitor, $"/api/employees?search={Uri.EscapeDataString(employeeEmail)}"));
        Assert.Equal(15, (await nextVisitor.GetFromJsonAsync<DashboardResponse>("/api/dashboard", Json.Options))!.Visits.Total); // + 2 cancelled

        using (var scope = factory.Services.CreateScope())
        {
            Assert.Null(await scope.ServiceProvider.GetRequiredService<IFileStorage>().OpenReadAsync(imageKey, CancellationToken.None));
        }

        // The owner's own manager account (Seed:*) survives every reset.
        await factory.LoggedInAsManagerAsync();
    }

    [Fact]
    public async Task Visitors_signing_in_at_the_same_moment_trigger_only_one_reset()
    {
        NextDay();
        var signIns = Enumerable.Range(0, 4)
            .Select(i => factory.CreateApiClient().PostAsJsonAsync("/api/demo/sign-in", new { role = i % 2 == 0 ? "Manager" : "Employee" }));
        var responses = await Task.WhenAll(signIns);

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        await factory.WithDbAsync(async db =>
        {
            Assert.Equal(1, await db.DemoResets.CountAsync(r => r.Day == Today));
            Assert.Equal(7, await db.Stores.CountAsync());
            Assert.Equal(17, await db.Visits.CountAsync());
        });
    }

    [Fact]
    public async Task The_demo_sign_in_needs_a_known_role_and_the_CSRF_header()
    {
        var client = factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/demo/sign-in", new { role = "Admin" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/demo/sign-in", new { })).StatusCode);

        var noHeader = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await noHeader.PostAsJsonAsync("/api/demo/sign-in", new { role = "Manager" })).StatusCode);
    }

    [Fact]
    public async Task The_demo_accounts_have_no_usable_password()
    {
        await TryAsAsync("Manager");
        var login = await factory.CreateApiClient().LoginAsync(DemoAccounts.ManagerEmail, "Manager#2026");
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var demoManager = await users.FindByEmailAsync(DemoAccounts.ManagerEmail);
        Assert.True(await users.IsInRoleAsync(demoManager!, Roles.Manager));
        Assert.True(demoManager!.IsActive);
    }
}

/// <summary>With the demo off (the default), nothing about it is reachable.</summary>
[Collection(ApiCollection.Name)]
public class DemoDisabledTests(ApiFactory factory)
{
    private record DemoInfoResponse(bool Enabled);

    [Fact]
    public async Task The_demo_is_off_by_default_and_its_sign_in_does_not_exist()
    {
        var info = await factory.CreateClient().GetFromJsonAsync<DemoInfoResponse>("/api/demo", Json.Options);
        Assert.False(info!.Enabled);

        var response = await factory.CreateApiClient().PostAsJsonAsync("/api/demo/sign-in", new { role = "Manager" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        await factory.WithDbAsync(async db =>
        {
            Assert.False(await db.Users.AnyAsync(u => u.Email == DemoAccounts.ManagerEmail || u.Email == DemoAccounts.EmployeeEmail));
            Assert.False(await db.DemoResets.AnyAsync());
        });
    }
}
