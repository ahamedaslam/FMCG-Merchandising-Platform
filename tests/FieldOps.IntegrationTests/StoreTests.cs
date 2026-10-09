using System.Net;
using System.Net.Http.Json;
using FieldOps.Api.Common;
using FieldOps.Domain.Entities;
using FieldOps.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FieldOps.IntegrationTests;

[Collection(ApiCollection.Name)]
public class StoreTests(ApiFactory factory)
{
    private static object NewStore(string name, string city = "Riyadh", string address = "King Fahd Rd, Al Olaya",
        string? phone = "+966 50 000 0000") =>
        new { name, address, city, contactName = "Store Supervisor", contactPhone = phone };

    private async Task<StoreResponse> CreateStoreAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/stores", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<StoreResponse>();
    }

    // ── Create ──

    [Fact]
    public async Task Manager_creates_ABC_Supermarket()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var name = $"ABC Supermarket {Json.Unique()}";

        var response = await client.PostAsJsonAsync("/api/stores", NewStore($"  {name}  "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var store = await response.ReadAsync<StoreResponse>();
        Assert.Equal(name, store.Name); // trimmed
        Assert.True(store.IsActive);
        Assert.Equal(factory.Clock.GetUtcNow(), store.CreatedAt);
        Assert.Equal($"/api/stores/{store.Id}", response.Headers.Location?.AbsolutePath);

        // Persisted, not just echoed back.
        var fetched = await client.GetFromJsonAsync<StoreResponse>($"/api/stores/{store.Id}", Json.Options);
        Assert.Equal(store, fetched);
    }

    [Fact]
    public async Task Same_store_in_different_letter_case_is_a_409()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var name = $"Duplicate Mart {Json.Unique()}";
        await CreateStoreAsync(client, NewStore(name));

        var duplicate = await client.PostAsJsonAsync("/api/stores",
            NewStore(name.ToUpperInvariant(), city: "RIYADH", address: "king fahd rd, al olaya"));

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Same_name_in_another_city_is_a_different_branch()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var name = $"Branch Mart {Json.Unique()}";
        await CreateStoreAsync(client, NewStore(name, city: "Riyadh"));

        var jeddah = await client.PostAsJsonAsync("/api/stores", NewStore(name, city: "Jeddah"));

        Assert.Equal(HttpStatusCode.Created, jeddah.StatusCode);
    }

    [Fact]
    public async Task Missing_fields_and_bad_phone_are_400_with_field_errors()
    {
        var client = await factory.LoggedInAsManagerAsync();

        var response = await client.PostAsJsonAsync("/api/stores",
            new { name = "   ", address = "", city = "Riyadh", contactPhone = "call me" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ValidationErrorsAsync();
        Assert.Contains("Name", errors.Keys);
        Assert.Contains("Address", errors.Keys);
        Assert.Contains("ContactPhone", errors.Keys);
    }

    // ── Read ──

    [Fact]
    public async Task Unknown_store_is_404_problem_details()
    {
        var client = await factory.LoggedInAsManagerAsync();

        var response = await client.GetAsync("/api/stores/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task List_searches_filters_and_pages()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();
        await CreateStoreAsync(client, NewStore($"Alpha {tag}", city: "Riyadh"));
        await CreateStoreAsync(client, NewStore($"Bravo {tag}", city: "Riyadh"));
        await CreateStoreAsync(client, NewStore($"Charlie {tag}", city: "Dammam"));
        var inactive = await CreateStoreAsync(client, NewStore($"Delta {tag}", city: "Riyadh"));
        await client.PostAsync($"/api/stores/{inactive.Id}/deactivate", null);

        // Partial, case-insensitive search.
        var all = await client.GetFromJsonAsync<Paged<StoreResponse>>($"/api/stores?search={tag.ToUpper()}", Json.Options);
        Assert.Equal(4, all!.TotalCount);
        Assert.Equal(["Alpha", "Bravo", "Charlie", "Delta"], all.Items.Select(s => s.Name.Split(' ')[0]));

        // City (case-insensitive) + active filter.
        var riyadhActive = await client.GetFromJsonAsync<Paged<StoreResponse>>(
            $"/api/stores?search={tag}&city=riyadh&isActive=true", Json.Options);
        Assert.Equal(["Alpha", "Bravo"], riyadhActive!.Items.Select(s => s.Name.Split(' ')[0]));

        // Paging.
        var page2 = await client.GetFromJsonAsync<Paged<StoreResponse>>(
            $"/api/stores?search={tag}&page=2&pageSize=3", Json.Options);
        Assert.Equal(4, page2!.TotalCount);
        Assert.Equal(2, page2.TotalPages);
        Assert.Equal("Delta", page2.Items.Single().Name.Split(' ')[0]);
    }

    [Fact]
    public async Task Search_treats_percent_and_underscore_literally()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();
        await CreateStoreAsync(client, NewStore($"Store 50% {tag}"));
        await CreateStoreAsync(client, NewStore($"Store 500 {tag}"));

        var result = await client.GetFromJsonAsync<Paged<StoreResponse>>(
            $"/api/stores?search={Uri.EscapeDataString("50%")}%20{tag}", Json.Options);

        Assert.Equal($"Store 50% {tag}", Assert.Single(result!.Items).Name);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    public async Task Invalid_paging_is_400(string query)
    {
        var client = await factory.LoggedInAsManagerAsync();

        var response = await client.GetAsync($"/api/stores?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ── Update ──

    [Fact]
    public async Task Update_changes_details_and_UpdatedAt_but_not_CreatedAt()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var store = await CreateStoreAsync(client, NewStore($"Old Name {Json.Unique()}"));
        factory.Clock.Advance(TimeSpan.FromMinutes(5));

        var newName = $"New Name {Json.Unique()}";
        var response = await client.PutAsJsonAsync($"/api/stores/{store.Id}",
            NewStore(newName, city: "Jeddah", address: "Tahlia St", phone: null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.ReadAsync<StoreResponse>();
        Assert.Equal(newName, updated.Name);
        Assert.Equal("Jeddah", updated.City);
        Assert.Null(updated.ContactPhone);
        Assert.Equal(store.CreatedAt, updated.CreatedAt);
        Assert.True(updated.UpdatedAt > store.UpdatedAt);
    }

    [Fact]
    public async Task Updating_into_a_duplicate_of_another_store_is_409_but_saving_itself_is_fine()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var first = await CreateStoreAsync(client, NewStore($"First {Json.Unique()}"));
        var second = await CreateStoreAsync(client, NewStore($"Second {Json.Unique()}"));

        var clash = await client.PutAsJsonAsync($"/api/stores/{second.Id}", NewStore(first.Name));
        var unchanged = await client.PutAsJsonAsync($"/api/stores/{first.Id}", NewStore(first.Name));

        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unchanged.StatusCode);
    }

    [Fact]
    public async Task Update_unknown_store_is_404()
    {
        var client = await factory.LoggedInAsManagerAsync();

        var response = await client.PutAsJsonAsync("/api/stores/999999", NewStore("Nowhere"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ── Activate / deactivate ──

    [Fact]
    public async Task Deactivate_keeps_the_store_and_reports_open_visits()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var store = await CreateStoreAsync(client, NewStore($"Closing Soon {Json.Unique()}"));
        var ahmed = await factory.CreateEmployeeAsync();
        await AddVisitAsync(store.Id, ahmed.Id);

        var response = await client.PostAsync($"/api/stores/{store.Id}/deactivate", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.ReadAsync<DeactivateStoreResult>();
        Assert.False(result.Store.IsActive);
        Assert.Equal(1, result.OpenVisitCount);

        // Still readable (never deleted), and can be re-activated.
        var reactivated = await client.PostAsync($"/api/stores/{store.Id}/activate", null);
        Assert.True((await reactivated.ReadAsync<StoreResponse>()).IsActive);
    }

    // ── Authorization ──

    [Theory]
    [InlineData("GET", "/api/stores")]
    [InlineData("GET", "/api/stores/1")]
    [InlineData("POST", "/api/stores")]
    [InlineData("PUT", "/api/stores/1")]
    [InlineData("POST", "/api/stores/1/activate")]
    [InlineData("POST", "/api/stores/1/deactivate")]
    public async Task Employee_gets_403_and_anonymous_gets_401(string method, string url)
    {
        var employee = await factory.CreateEmployeeAsync();
        var asEmployee = await factory.LoggedInAsync(employee.Email!, TestUsers.DefaultPassword);
        var anonymous = factory.CreateApiClient();

        HttpRequestMessage Request() => new(new HttpMethod(method), url)
        {
            Content = method is "GET" ? null : JsonContent.Create(NewStore("Forbidden Mart"))
        };

        Assert.Equal(HttpStatusCode.Forbidden, (await asEmployee.SendAsync(Request())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.SendAsync(Request())).StatusCode);
    }

    [Fact]
    public async Task Employee_cannot_create_a_store_and_nothing_is_saved()
    {
        var employee = await factory.CreateEmployeeAsync();
        var asEmployee = await factory.LoggedInAsync(employee.Email!, TestUsers.DefaultPassword);
        var name = $"Sneaky Store {Json.Unique()}";

        await asEmployee.PostAsJsonAsync("/api/stores", NewStore(name));

        await factory.WithDbAsync(async db => Assert.False(await db.Stores.AnyAsync(s => s.Name == name)));
    }

    private async Task AddVisitAsync(int storeId, Guid employeeId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Api.Data.AppDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<IBusinessClock>();
        var managerId = await db.Users.Where(u => u.Email == ApiFactory.ManagerEmail).Select(u => u.Id).SingleAsync();
        var productId = await EnsureProductAsync(db);

        db.Visits.Add(Visit.Create(storeId, employeeId, clock.Today, null, [productId], managerId, clock.Today));
        await db.SaveChangesAsync();
    }

    private static async Task<int> EnsureProductAsync(Api.Data.AppDbContext db)
    {
        var product = new Product($"SKU-{Json.Unique()}", "Test Product", null, null);
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return product.Id;
    }
}
