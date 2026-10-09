using System.Net;
using System.Net.Http.Json;
using FieldOps.IntegrationTests.Infrastructure;

namespace FieldOps.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ProductTests(ApiFactory factory)
{
    private static async Task<ProductResponse> CreateAsync(HttpClient client, string sku, string name,
        string? brand = "Sunvale", string? category = "Beverages")
    {
        var response = await client.PostAsJsonAsync("/api/products", new { sku, name, brand, category });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<ProductResponse>();
    }

    [Fact]
    public async Task Manager_creates_a_product_with_upper_case_SKU()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var sku = $"sku-juice-{Json.Unique()}";

        var product = await CreateAsync(client, sku, "Orange Juice 1L");

        Assert.Equal(sku.ToUpperInvariant(), product.Sku);
        Assert.True(product.IsActive);
        var fetched = await client.GetFromJsonAsync<ProductResponse>($"/api/products/{product.Id}", Json.Options);
        Assert.Equal(product, fetched);
    }

    [Fact]
    public async Task Duplicate_SKU_in_any_letter_case_is_409()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var sku = $"SKU-DUP-{Json.Unique()}";
        await CreateAsync(client, sku, "Original");

        var duplicate = await client.PostAsJsonAsync("/api/products",
            new { sku = sku.ToLowerInvariant(), name = "Copy" });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Theory]
    [InlineData("", "Water")]
    [InlineData("SKU WITH SPACES", "Water")]
    [InlineData("-STARTS-WITH-DASH", "Water")]
    [InlineData("SKU-OK", "  ")]
    public async Task Invalid_SKU_or_name_is_400(string sku, string name)
    {
        var client = await factory.LoggedInAsManagerAsync();

        var response = await client.PostAsJsonAsync("/api/products", new { sku, name });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_changes_details_but_SKU_is_ignored()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var product = await CreateAsync(client, $"SKU-CHIPS-{Json.Unique()}", "Chips 150g");

        // A client trying to sneak a new SKU in: the update contract has no SKU field.
        var response = await client.PutAsJsonAsync($"/api/products/{product.Id}",
            new { sku = "HACKED", name = "Potato Chips 150g", brand = "Crunchy", category = "Snacks" });

        var updated = await response.ReadAsync<ProductResponse>();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(product.Sku, updated.Sku);
        Assert.Equal("Potato Chips 150g", updated.Name);
        Assert.Equal("Snacks", updated.Category);
    }

    [Fact]
    public async Task List_searches_SKU_name_and_brand_and_filters_category_and_status()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();
        var water = await CreateAsync(client, $"W-{tag}", $"Mineral Water {tag}", "Clearspring", "Beverages");
        await CreateAsync(client, $"S-{tag}", $"Hand Soap {tag}", "Puraleaf", "Personal Care");
        var juice = await CreateAsync(client, $"J-{tag}", $"Apple Juice {tag}", "Sunvale", "Beverages");
        await client.PostAsync($"/api/products/{juice.Id}/deactivate", null);

        var byTag = await client.GetFromJsonAsync<Paged<ProductResponse>>($"/api/products?search={tag}", Json.Options);
        Assert.Equal(3, byTag!.TotalCount);

        var byBrand = await client.GetFromJsonAsync<Paged<ProductResponse>>($"/api/products?search=clearspring&category=beverages", Json.Options);
        Assert.Contains(byBrand!.Items, p => p.Id == water.Id);

        var activeBeverages = await client.GetFromJsonAsync<Paged<ProductResponse>>(
            $"/api/products?search={tag}&category=Beverages&isActive=true", Json.Options);
        Assert.Equal([water.Id], activeBeverages!.Items.Select(p => p.Id));
    }

    [Fact]
    public async Task Deactivate_and_activate_round_trip()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var product = await CreateAsync(client, $"SKU-RICE-{Json.Unique()}", "Basmati Rice 5kg");

        var off = await (await client.PostAsync($"/api/products/{product.Id}/deactivate", null)).ReadAsync<ProductResponse>();
        var on = await (await client.PostAsync($"/api/products/{product.Id}/activate", null)).ReadAsync<ProductResponse>();

        Assert.False(off.IsActive);
        Assert.True(on.IsActive);
    }

    [Fact]
    public async Task Unknown_product_is_404()
    {
        var client = await factory.LoggedInAsManagerAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/products/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/products/999999/activate", null)).StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/products")]
    [InlineData("GET", "/api/products/1")]
    [InlineData("POST", "/api/products")]
    [InlineData("PUT", "/api/products/1")]
    [InlineData("POST", "/api/products/1/deactivate")]
    public async Task Employee_gets_403_and_anonymous_gets_401(string method, string url)
    {
        var employee = await factory.CreateEmployeeAsync();
        var asEmployee = await factory.LoggedInAsync(employee.Email!, TestUsers.DefaultPassword);
        var anonymous = factory.CreateApiClient();

        HttpRequestMessage Request() => new(new HttpMethod(method), url)
        {
            Content = method is "GET" ? null : JsonContent.Create(new { sku = "X-1", name = "X" })
        };

        Assert.Equal(HttpStatusCode.Forbidden, (await asEmployee.SendAsync(Request())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.SendAsync(Request())).StatusCode);
    }
}
