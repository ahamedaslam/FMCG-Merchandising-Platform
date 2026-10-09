using System.Net.Http.Json;
using FieldOps.Api.Common;
using FieldOps.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace FieldOps.IntegrationTests.Infrastructure;

public static class TestUsers
{
    public const string DefaultPassword = "Employee#2026";

    /// <summary>
    /// Creates an employee directly through Identity. Until the Employees API exists (next feature),
    /// this is how tests get a second role. Emails are unique so tests never collide.
    /// </summary>
    public static async Task<ApplicationUser> CreateEmployeeAsync(
        this ApiFactory factory, string name = "Ahmed Al-Harbi", bool active = true)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var email = $"emp-{Guid.NewGuid():N}@test.local";
        var user = new ApplicationUser { UserName = email, Email = email, FullName = name, IsActive = active };

        var result = await users.CreateAsync(user, DefaultPassword);
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, Roles.Employee);
        return user;
    }

    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password });

    public static async Task<HttpClient> LoggedInAsync(this ApiFactory factory, string email, string password)
    {
        var client = factory.CreateApiClient();
        var response = await client.LoginAsync(email, password);
        response.EnsureSuccessStatusCode();
        return client;
    }

    public static Task<HttpClient> LoggedInAsManagerAsync(this ApiFactory factory) =>
        factory.LoggedInAsync(ApiFactory.ManagerEmail, ApiFactory.ManagerPassword);
}
