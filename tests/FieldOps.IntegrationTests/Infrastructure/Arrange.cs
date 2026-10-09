using System.Net;
using System.Net.Http.Json;
using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FieldOps.IntegrationTests.Infrastructure;

/// <summary>
/// Test data built through the real API (as a manager would), plus a few direct-to-database
/// shortcuts for states the API can't produce yet (started/submitted visits, past dates).
/// </summary>
public class Arrange(ApiFactory factory, HttpClient manager)
{
    public const string EmployeePassword = "Field#2026";

    public static async Task<Arrange> AsManagerAsync(ApiFactory factory) =>
        new(factory, await factory.LoggedInAsManagerAsync());

    public HttpClient Manager => manager;

    public DateOnly Today
    {
        get
        {
            using var scope = factory.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<IBusinessClock>().Today;
        }
    }

    public async Task<int> StoreAsync(string? name = null)
    {
        var response = await manager.PostAsJsonAsync("/api/stores", new
        {
            name = name ?? $"ABC Supermarket {Json.Unique()}",
            address = "King Fahd Rd, Al Olaya",
            city = "Riyadh"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadAsync<StoreResponse>()).Id;
    }

    public async Task<(Guid Id, string Email)> EmployeeAsync(string name = "Ahmed Al-Harbi")
    {
        var email = $"emp.{Json.Unique()}@fieldops.test";
        var response = await manager.PostAsJsonAsync("/api/employees",
            new { fullName = name, email, password = EmployeePassword });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return ((await response.ReadAsync<EmployeeResponse>()).Id, email);
    }

    public async Task<List<int>> ProductsAsync(int count = 3)
    {
        var ids = new List<int>();
        for (var i = 1; i <= count; i++)
        {
            var response = await manager.PostAsJsonAsync("/api/products",
                new { sku = $"SKU-{Json.Unique()}", name = $"Product {i} {Json.Unique()}" });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            ids.Add((await response.ReadAsync<ProductResponse>()).Id);
        }
        return ids;
    }

    public Task<HttpResponseMessage> CreateVisitAsync(int storeId, Guid employeeId, DateOnly date, IEnumerable<int> productIds,
        string? instructions = "Check beverage aisle and snack end-cap.") =>
        manager.PostAsJsonAsync("/api/visits", new
        {
            storeId,
            employeeId,
            plannedDate = date,
            instructions,
            productIds
        });

    /// <summary>A fresh store + employee + 3 products + a visit for today. Returns everything.</summary>
    public async Task<Setup> VisitAsync(DateOnly? date = null)
    {
        var storeId = await StoreAsync();
        var employee = await EmployeeAsync();
        var products = await ProductsAsync();
        var response = await CreateVisitAsync(storeId, employee.Id, date ?? Today, products);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var visit = await response.ReadAsync<VisitDetailsResponse>();
        return new Setup(visit.Id, storeId, employee.Id, employee.Email, products);
    }

    public record Setup(int VisitId, int StoreId, Guid EmployeeId, string EmployeeEmail, List<int> ProductIds);

    // ── Acting as the assigned employee, through the real /api/my/visits endpoints ──

    /// <summary>Logs in as whoever the visit is assigned to (all Arrange employees share one password).</summary>
    public async Task<HttpClient> AsAssigneeAsync(int visitId)
    {
        string email = "";
        await factory.WithDbAsync(async db => email = await (
            from v in db.Visits
            join u in db.Users on v.EmployeeId equals u.Id
            where v.Id == visitId
            select u.Email!).SingleAsync());
        return await factory.LoggedInAsync(email, EmployeePassword);
    }

    public async Task StartAsync(int visitId)
    {
        var employee = await AsAssigneeAsync(visitId);
        var response = await employee.PostAsync($"/api/my/visits/{visitId}/start", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>Starts (if needed), marks every product Available, and submits.</summary>
    public async Task SubmitAsync(int visitId)
    {
        var employee = await AsAssigneeAsync(visitId);
        var visit = await employee.GetFromJsonAsync<VisitDetailsResponse>($"/api/my/visits/{visitId}", Json.Options);
        if (visit!.Status == "Assigned")
            Assert.Equal(HttpStatusCode.OK, (await employee.PostAsync($"/api/my/visits/{visitId}/start", null)).StatusCode);

        foreach (var check in visit.ProductChecks)
        {
            var saved = await employee.PutAsJsonAsync($"/api/my/visits/{visitId}/checks/{check.ProductId}",
                new { stockStatus = "Available" });
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await employee.PostAsync($"/api/my/visits/{visitId}/submit", null)).StatusCode);
    }

    /// <summary>
    /// Starts the visit as its employee, records the given results and issues, and (by default) submits.
    /// Products not listed are marked Available.
    /// </summary>
    public async Task CompleteAsync(int visitId,
        (int ProductId, string Status, string? Note)[] checks,
        (string Category, int? ProductId, string Description)[]? issues = null,
        bool submit = true)
    {
        var employee = await AsAssigneeAsync(visitId);
        var visit = await employee.GetFromJsonAsync<VisitDetailsResponse>($"/api/my/visits/{visitId}", Json.Options);
        if (visit!.Status == "Assigned")
            Assert.Equal(HttpStatusCode.OK, (await employee.PostAsync($"/api/my/visits/{visitId}/start", null)).StatusCode);

        foreach (var productId in visit.ProductChecks.Select(c => c.ProductId))
        {
            var given = checks.FirstOrDefault(c => c.ProductId == productId);
            var body = given == default ? new { stockStatus = "Available", note = (string?)null } : new { stockStatus = given.Status, note = given.Note };
            Assert.Equal(HttpStatusCode.OK,
                (await employee.PutAsJsonAsync($"/api/my/visits/{visitId}/checks/{productId}", body)).StatusCode);
        }

        foreach (var issue in issues ?? [])
            Assert.Equal(HttpStatusCode.OK, (await employee.PostAsJsonAsync($"/api/my/visits/{visitId}/issues",
                new { category = issue.Category, productId = issue.ProductId, description = issue.Description })).StatusCode);

        if (submit)
            Assert.Equal(HttpStatusCode.OK, (await employee.PostAsync($"/api/my/visits/{visitId}/submit", null)).StatusCode);
    }

    // ── Direct-to-database shortcut (the API correctly refuses to create past-dated visits) ──

    /// <summary>Inserts an Assigned visit planned <paramref name="daysAgo"/> days in the past (overdue).</summary>
    public async Task<int> PastVisitInDbAsync(int storeId, Guid employeeId, int productId, int daysAgo)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var managerId = await db.Users.Where(u => u.Email == ApiFactory.ManagerEmail).Select(u => u.Id).SingleAsync();
        var past = Today.AddDays(-daysAgo);

        // Created "back then", when the date was still valid.
        var visit = Visit.Create(storeId, employeeId, past, null, [productId], managerId, today: past);
        db.Visits.Add(visit);
        await db.SaveChangesAsync();
        return visit.Id;
    }
}
