using System.Net;
using System.Net.Http.Json;
using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Domain.Entities;
using FieldOps.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FieldOps.IntegrationTests;

[Collection(ApiCollection.Name)]
public class EmployeeTests(ApiFactory factory)
{
    private const string Password = "Ahmed#2026";

    private static object NewEmployee(string email, string name = "Ahmed Al-Harbi", string? phone = "+966 55 123 4567",
        string password = Password) =>
        new { fullName = name, email, phoneNumber = phone, password };

    private static string UniqueEmail(string prefix = "ahmed") => $"{prefix}.{Json.Unique()}@fieldops.test";

    private static async Task<EmployeeResponse> CreateAsync(HttpClient manager, string email, string name = "Ahmed Al-Harbi")
    {
        var response = await manager.PostAsJsonAsync("/api/employees", NewEmployee(email, name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<EmployeeResponse>();
    }

    // ── Register ──

    [Fact]
    public async Task Manager_registers_Ahmed_who_can_then_log_in_as_Employee()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var email = UniqueEmail();

        var response = await manager.PostAsJsonAsync("/api/employees", NewEmployee(email));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securityStamp", body, StringComparison.OrdinalIgnoreCase);

        var ahmed = await response.ReadAsync<EmployeeResponse>();
        Assert.Equal("Ahmed Al-Harbi", ahmed.FullName);
        Assert.True(ahmed.IsActive);
        Assert.Equal($"/api/employees/{ahmed.Id}", response.Headers.Location?.AbsolutePath);

        // Real login with the password the manager chose.
        var asAhmed = factory.CreateApiClient();
        var login = await asAhmed.LoginAsync(email, Password);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Contains("\"role\":\"Employee\"", await login.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Password_is_stored_hashed_not_in_plain_text()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var ahmed = await CreateAsync(manager, UniqueEmail());

        await factory.WithDbAsync(async db =>
        {
            var hash = await db.Users.Where(u => u.Id == ahmed.Id).Select(u => u.PasswordHash).SingleAsync();
            Assert.False(string.IsNullOrEmpty(hash));
            Assert.DoesNotContain(Password, hash);
        });
    }

    [Fact]
    public async Task Duplicate_email_in_any_letter_case_is_409_and_creates_nothing()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var email = UniqueEmail();
        await CreateAsync(manager, email);

        var duplicate = await manager.PostAsJsonAsync("/api/employees", NewEmployee(email.ToUpperInvariant(), "Someone Else"));

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        await factory.WithDbAsync(async db =>
            Assert.Equal(1, await db.Users.CountAsync(u => u.NormalizedEmail == email.ToUpperInvariant())));
    }

    [Theory]
    [InlineData("short1A")]       // too short
    [InlineData("alllowercase1")] // no upper case
    [InlineData("NoDigitsHere")]  // no digit
    public async Task Weak_password_is_400_on_the_Password_field_and_creates_nothing(string weak)
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var email = UniqueEmail();

        var response = await manager.PostAsJsonAsync("/api/employees", NewEmployee(email, password: weak));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Password", (await response.ValidationErrorsAsync()).Keys);
        await factory.WithDbAsync(async db =>
            Assert.False(await db.Users.AnyAsync(u => u.NormalizedEmail == email.ToUpperInvariant())));
    }

    [Fact]
    public async Task Invalid_fields_are_400()
    {
        var manager = await factory.LoggedInAsManagerAsync();

        var response = await manager.PostAsJsonAsync("/api/employees",
            new { fullName = " ", email = "not-an-email", phoneNumber = "abc", password = Password });

        var errors = await response.ValidationErrorsAsync();
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("FullName", errors.Keys);
        Assert.Contains("Email", errors.Keys);
        Assert.Contains("PhoneNumber", errors.Keys);
    }

    // ── Read ──

    [Fact]
    public async Task List_shows_only_employees_with_search_and_status_filter()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();
        await CreateAsync(manager, UniqueEmail("a"), $"Ahmed {tag}");
        var sara = await CreateAsync(manager, UniqueEmail("s"), $"Sara {tag}");
        await manager.PostAsync($"/api/employees/{sara.Id}/deactivate", null);

        var byName = await manager.GetFromJsonAsync<Paged<EmployeeResponse>>($"/api/employees?search={tag}", Json.Options);
        Assert.Equal([$"Ahmed {tag}", $"Sara {tag}"], byName!.Items.Select(e => e.FullName));

        var active = await manager.GetFromJsonAsync<Paged<EmployeeResponse>>($"/api/employees?search={tag}&isActive=true", Json.Options);
        Assert.Equal([$"Ahmed {tag}"], active!.Items.Select(e => e.FullName));

        // The manager account is never listed as an employee.
        var managers = await manager.GetFromJsonAsync<Paged<EmployeeResponse>>(
            $"/api/employees?search={ApiFactory.ManagerEmail}", Json.Options);
        Assert.Equal(0, managers!.TotalCount);
    }

    [Fact]
    public async Task Details_include_visit_counts()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var ahmed = await CreateAsync(manager, UniqueEmail());
        await AddVisitAsync(ahmed.Id);
        await AddVisitAsync(ahmed.Id);

        var details = await manager.GetFromJsonAsync<EmployeeDetailsResponse>($"/api/employees/{ahmed.Id}", Json.Options);

        Assert.Equal(ahmed.Id, details!.Employee.Id);
        Assert.Equal(2, details.OpenVisitCount);
        Assert.Equal(0, details.SubmittedVisitCount);
    }

    [Fact]
    public async Task Unknown_id_and_the_managers_own_id_are_404()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        Guid managerId = default;
        await factory.WithDbAsync(async db =>
            managerId = await db.Users.Where(u => u.Email == ApiFactory.ManagerEmail).Select(u => u.Id).SingleAsync());

        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync($"/api/employees/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync($"/api/employees/{managerId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.PostAsync($"/api/employees/{managerId}/deactivate", null)).StatusCode);
    }

    // ── Update ──

    [Fact]
    public async Task Update_changes_details_and_the_login_email()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var oldEmail = UniqueEmail();
        var ahmed = await CreateAsync(manager, oldEmail);
        var newEmail = UniqueEmail("ahmed.harbi");

        var response = await manager.PutAsJsonAsync($"/api/employees/{ahmed.Id}",
            new { fullName = "Ahmed Saleh Al-Harbi", email = newEmail, phoneNumber = (string?)null });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.ReadAsync<EmployeeResponse>();
        Assert.Equal("Ahmed Saleh Al-Harbi", updated.FullName);
        Assert.Null(updated.PhoneNumber);

        Assert.Equal(HttpStatusCode.OK, (await factory.CreateApiClient().LoginAsync(newEmail, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateApiClient().LoginAsync(oldEmail, Password)).StatusCode);
    }

    [Fact]
    public async Task Changing_email_to_another_employees_email_is_409()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var ahmedEmail = UniqueEmail();
        await CreateAsync(manager, ahmedEmail);
        var sara = await CreateAsync(manager, UniqueEmail("sara"), "Sara");

        var response = await manager.PutAsJsonAsync($"/api/employees/{sara.Id}",
            new { fullName = "Sara", email = ahmedEmail });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ── Deactivate / activate ──

    [Fact]
    public async Task Deactivate_blocks_login_ends_the_open_session_and_reports_open_visits()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var email = UniqueEmail();
        var ahmed = await CreateAsync(manager, email);
        await AddVisitAsync(ahmed.Id);
        var ahmedSession = await factory.LoggedInAsync(email, Password);

        var response = await manager.PostAsync($"/api/employees/{ahmed.Id}/deactivate", null);

        var result = await response.ReadAsync<DeactivateEmployeeResult>();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(result.Employee.IsActive);
        Assert.Equal(1, result.OpenVisitCount);

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateApiClient().LoginAsync(email, Password)).StatusCode);

        factory.Clock.Advance(TimeSpan.FromMinutes(2)); // past the security-stamp validation interval
        Assert.Equal(HttpStatusCode.Unauthorized, (await ahmedSession.GetAsync("/api/auth/me")).StatusCode);

        // The visit is kept for reassignment, not deleted.
        await factory.WithDbAsync(async db => Assert.Equal(1, await db.Visits.CountAsync(v => v.EmployeeId == ahmed.Id)));
    }

    [Fact]
    public async Task Activate_lets_the_employee_log_in_again()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var email = UniqueEmail();
        var ahmed = await CreateAsync(manager, email);
        await manager.PostAsync($"/api/employees/{ahmed.Id}/deactivate", null);

        var response = await manager.PostAsync($"/api/employees/{ahmed.Id}/activate", null);

        Assert.True((await response.ReadAsync<EmployeeResponse>()).IsActive);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateApiClient().LoginAsync(email, Password)).StatusCode);
    }

    // ── Password reset ──

    [Fact]
    public async Task Reset_password_replaces_the_old_one_unlocks_and_ends_old_sessions()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var email = UniqueEmail();
        var ahmed = await CreateAsync(manager, email);
        var oldSession = await factory.LoggedInAsync(email, Password);

        var anonymous = factory.CreateApiClient();
        for (var i = 0; i < 5; i++)
            await anonymous.LoginAsync(email, "Wrong#Pass1"); // now locked out

        var reset = await manager.PostAsJsonAsync($"/api/employees/{ahmed.Id}/reset-password", new { newPassword = "NewPass#2026" });

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateApiClient().LoginAsync(email, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateApiClient().LoginAsync(email, "NewPass#2026")).StatusCode);

        factory.Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(HttpStatusCode.Unauthorized, (await oldSession.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Reset_with_a_weak_password_is_400_and_keeps_the_old_password()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var email = UniqueEmail();
        var ahmed = await CreateAsync(manager, email);

        var reset = await manager.PostAsJsonAsync($"/api/employees/{ahmed.Id}/reset-password", new { newPassword = "weak" });

        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);
        Assert.Contains("Password", (await reset.ValidationErrorsAsync()).Keys);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateApiClient().LoginAsync(email, Password)).StatusCode);
    }

    // ── Authorization ──

    [Theory]
    [InlineData("GET", "/api/employees")]
    [InlineData("GET", "/api/employees/{id}")]
    [InlineData("POST", "/api/employees")]
    [InlineData("PUT", "/api/employees/{id}")]
    [InlineData("POST", "/api/employees/{id}/deactivate")]
    [InlineData("POST", "/api/employees/{id}/activate")]
    [InlineData("POST", "/api/employees/{id}/reset-password")]
    public async Task Employee_gets_403_and_anonymous_gets_401(string method, string url)
    {
        var employee = await factory.CreateEmployeeAsync();
        var asEmployee = await factory.LoggedInAsync(employee.Email!, TestUsers.DefaultPassword);
        var anonymous = factory.CreateApiClient();
        var target = url.Replace("{id}", employee.Id.ToString()); // even their OWN record

        HttpRequestMessage Request() => new(new HttpMethod(method), target)
        {
            Content = method is "GET" ? null : JsonContent.Create(new { newPassword = "Hacked#2026", fullName = "X", email = "x@x.com", password = "Hacked#2026" })
        };

        Assert.Equal(HttpStatusCode.Forbidden, (await asEmployee.SendAsync(Request())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.SendAsync(Request())).StatusCode);

        // Their own password and status are unchanged.
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateApiClient().LoginAsync(employee.Email!, TestUsers.DefaultPassword)).StatusCode);
    }

    private async Task AddVisitAsync(Guid employeeId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<IBusinessClock>();
        var managerId = await db.Users.Where(u => u.Email == ApiFactory.ManagerEmail).Select(u => u.Id).SingleAsync();

        var store = new Store($"Visit Store {Json.Unique()}", "Addr", "Riyadh", null, null);
        var product = new Product($"SKU-{Json.Unique()}", "Product", null, null);
        db.AddRange(store, product);
        await db.SaveChangesAsync();

        db.Visits.Add(Visit.Create(store.Id, employeeId, clock.Today, null, [product.Id], managerId, clock.Today));
        await db.SaveChangesAsync();
    }
}
