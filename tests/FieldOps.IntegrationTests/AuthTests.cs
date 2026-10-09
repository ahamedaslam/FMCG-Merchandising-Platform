using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FieldOps.Api.Data;
using FieldOps.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace FieldOps.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthTests(ApiFactory factory)
{
    private record MeResponse(Guid Id, string Email, string FullName, string Role);

    [Fact]
    public async Task Seeded_manager_can_log_in_and_me_returns_Manager_role()
    {
        var client = factory.CreateApiClient();

        var login = await client.LoginAsync(ApiFactory.ManagerEmail, ApiFactory.ManagerPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var me = await client.GetFromJsonAsync<MeResponse>("/api/auth/me");
        Assert.Equal("Manager", me!.Role);
        Assert.Equal(ApiFactory.ManagerEmail, me.Email);
    }

    [Fact]
    public async Task Login_sets_an_HttpOnly_SameSite_Strict_cookie_and_returns_no_token()
    {
        var client = factory.CreateApiClient();
        var login = await client.LoginAsync(ApiFactory.ManagerEmail, ApiFactory.ManagerPassword);

        var setCookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), c => c.StartsWith("fieldops.auth="));
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", setCookie, StringComparison.OrdinalIgnoreCase);

        var body = await login.Content.ReadAsStringAsync();
        Assert.DoesNotContain("token", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Employee_login_returns_Employee_role()
    {
        var ahmed = await factory.CreateEmployeeAsync();
        var client = factory.CreateApiClient();

        var login = await client.LoginAsync(ahmed.Email!, TestUsers.DefaultPassword);
        var me = await login.Content.ReadFromJsonAsync<MeResponse>();

        Assert.Equal("Employee", me!.Role);
        Assert.Equal(ahmed.Id, me.Id);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_401()
    {
        var client = factory.CreateApiClient();

        var wrongPassword = await client.LoginAsync(ApiFactory.ManagerEmail, "Wrong#Password1");
        var unknownEmail = await client.LoginAsync("nobody@test.local", "Wrong#Password1");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await TitleOf(wrongPassword), await TitleOf(unknownEmail));
        Assert.Equal("application/problem+json", wrongPassword.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Inactive_employee_cannot_log_in()
    {
        var inactive = await factory.CreateEmployeeAsync("Former Employee", active: false);
        var client = factory.CreateApiClient();

        var login = await client.LoginAsync(inactive.Email!, TestUsers.DefaultPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_even_for_the_right_password()
    {
        var employee = await factory.CreateEmployeeAsync();
        var client = factory.CreateApiClient();

        for (var i = 0; i < 5; i++)
            await client.LoginAsync(employee.Email!, "Wrong#Password1");

        var correct = await client.LoginAsync(employee.Email!, TestUsers.DefaultPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, correct.StatusCode);
        Assert.Equal("Account temporarily locked.", await TitleOf(correct));
    }

    [Fact]
    public async Task Me_without_a_session_is_401_problem_details()
    {
        var client = factory.CreateApiClient();

        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        Assert.Equal("application/problem+json", me.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var client = await factory.LoggedInAsManagerAsync();

        var logout = await client.PostAsync("/api/auth/logout", null);
        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task Deactivated_employee_loses_an_open_session()
    {
        var employee = await factory.CreateEmployeeAsync();
        var client = await factory.LoggedInAsync(employee.Email!, TestUsers.DefaultPassword);

        // What the Employees feature will do on deactivation: flag + new security stamp.
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByIdAsync(employee.Id.ToString()))!;
            user.IsActive = false;
            await users.UpdateAsync(user);
            await users.UpdateSecurityStampAsync(user);
        }

        // The open session re-checks its security stamp once the 1-minute validation interval passes.
        factory.Clock.Advance(TimeSpan.FromMinutes(2));

        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task State_changing_request_without_CSRF_header_is_rejected()
    {
        var client = factory.CreateClient(); // deliberately without the X-FieldOps-Client header

        var login = await client.PostAsJsonAsync("/api/auth/login",
            new { email = ApiFactory.ManagerEmail, password = ApiFactory.ManagerPassword });

        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
        Assert.False(login.Headers.Contains("Set-Cookie"));
    }

    [Theory]
    [InlineData("", "Manager#2026")]
    [InlineData("not-an-email", "Manager#2026")]
    [InlineData("manager@test.local", "")]
    public async Task Malformed_login_is_400_with_field_errors(string email, string password)
    {
        var client = factory.CreateApiClient();

        var login = await client.LoginAsync(email, password);

        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.TryGetProperty("errors", out _));
    }

    private static async Task<string?> TitleOf(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("title").GetString();
    }
}
