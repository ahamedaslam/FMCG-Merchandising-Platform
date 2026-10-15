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

    private static Task<HttpResponseMessage> ImportAsync(HttpClient client, params object[] rows) =>
        client.PostAsJsonAsync("/api/products/import", new { rows });

    private static async Task<int> CountBySearchAsync(HttpClient client, string tag) =>
        (await client.GetFromJsonAsync<Paged<ProductResponse>>($"/api/products?search={tag}", Json.Options))!.TotalCount;

    [Fact]
    public async Task Import_creates_all_valid_rows_with_upper_case_SKUs()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();

        var response = await ImportAsync(client,
            new { sku = $"imp-a-{tag}", name = "Import A", brand = "Sunvale", category = "Beverages" },
            new { sku = $"imp-b-{tag}", name = "Import B" },
            new { sku = $"IMP-C-{tag}", name = "Import C", category = "Snacks" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, (await response.ReadAsync<ImportResponse>()).Created);
        var list = await client.GetFromJsonAsync<Paged<ProductResponse>>($"/api/products?search={tag}", Json.Options);
        Assert.Equal(3, list!.TotalCount);
        Assert.All(list.Items, p => Assert.Equal(p.Sku.ToUpperInvariant(), p.Sku));
        Assert.All(list.Items, p => Assert.True(p.IsActive));
    }

    [Fact]
    public async Task Import_rejects_the_same_SKU_twice_in_the_file_and_saves_nothing()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();

        var response = await ImportAsync(client,
            new { sku = $"abc-{tag}", name = "First" },
            new { sku = $"ABC-{tag}", name = "Second" },
            new { sku = $"other-{tag}", name = "Other" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ValidationErrorsAsync();
        Assert.Contains("Rows[1].Sku", errors.Keys);
        Assert.DoesNotContain("Rows[0].Sku", errors.Keys);
        Assert.Equal(0, await CountBySearchAsync(client, tag));
    }

    [Fact]
    public async Task Import_rejects_a_SKU_that_already_exists_and_does_not_save_the_other_rows()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();
        await CreateAsync(client, $"IMP-EXISTS-{tag}", "Already here");

        var response = await ImportAsync(client,
            new { sku = $"imp-new1-{tag}", name = "New 1" },
            new { sku = $"imp-exists-{tag}", name = "Duplicate of DB" },
            new { sku = $"imp-new2-{tag}", name = "New 2" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ValidationErrorsAsync();
        Assert.Equal(["Rows[1].Sku"], errors.Keys);
        Assert.Equal(1, await CountBySearchAsync(client, tag));
    }

    [Fact]
    public async Task Import_reports_missing_name_and_bad_SKU_per_row()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();

        var response = await ImportAsync(client,
            new { sku = $"imp-ok-{tag}", name = "Fine" },
            new { sku = $"imp-noname-{tag}", name = "" },
            new { sku = "BAD SKU!", name = "Bad characters" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ValidationErrorsAsync();
        Assert.Contains("Rows[1].Name", errors.Keys);
        Assert.Contains("Rows[2].Sku", errors.Keys);
        Assert.Equal(0, await CountBySearchAsync(client, tag));
    }

    [Fact]
    public async Task Import_needs_between_1_and_1000_rows()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();

        var empty = await ImportAsync(client);
        var tooMany = await ImportAsync(client,
            Enumerable.Range(0, 1001).Select(i => (object)new { sku = $"imp-{tag}-{i}", name = $"Row {i}" }).ToArray());

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal(0, await CountBySearchAsync(client, tag));
    }

    private static Task<HttpResponseMessage> ImportFileAsync(HttpClient client, string? fileName, params object[] rows) =>
        client.PostAsJsonAsync("/api/products/import", new { fileName, rows });

    private static async Task<List<ProductImportResponse>> ImportHistoryAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Paged<ProductImportResponse>>("/api/products/imports?pageSize=100", Json.Options))!.Items;

    [Fact]
    public async Task Import_history_records_file_name_row_count_who_and_when()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();
        var fileName = $"  products-{tag}.xlsx ";

        var response = await ImportFileAsync(client, fileName,
            new { sku = $"hist-a-{tag}", name = "History A" },
            new { sku = $"hist-b-{tag}", name = "History B" });

        var result = await response.ReadAsync<ImportResponse>();
        var record = Assert.Single(await ImportHistoryAsync(client), i => i.Id == result.ImportId);
        Assert.Equal($"products-{tag}.xlsx", record.FileName); // trimmed
        Assert.Equal(2, record.RowCount);
        Assert.Equal("Test Manager", record.ImportedByName);   // from the session, not from the request
        Assert.Equal(factory.Clock.GetUtcNow(), record.ImportedAt);
    }

    [Fact]
    public async Task Import_history_file_name_is_optional_and_limited_to_255_characters()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();

        var withoutName = await ImportAsync(client, new { sku = $"hist-noname-{tag}", name = "No file name" });
        var tooLong = await ImportFileAsync(client, new string('x', 256), new { sku = $"hist-long-{tag}", name = "Long" });

        Assert.Equal(HttpStatusCode.OK, withoutName.StatusCode);
        var imported = await withoutName.ReadAsync<ImportResponse>();
        var record = Assert.Single(await ImportHistoryAsync(client), i => i.Id == imported.ImportId);
        Assert.Null(record.FileName);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Contains("FileName", (await tooLong.ValidationErrorsAsync()).Keys);
    }

    [Fact]
    public async Task A_failed_import_leaves_no_history_record()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();
        var before = (await ImportHistoryAsync(client)).Count;

        var response = await ImportFileAsync(client, $"bad-{tag}.xlsx",
            new { sku = $"hist-ok-{tag}", name = "Fine" },
            new { sku = $"HIST-OK-{tag}", name = "Duplicate in file" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var after = await ImportHistoryAsync(client);
        Assert.Equal(before, after.Count);
        Assert.DoesNotContain(after, i => i.FileName == $"bad-{tag}.xlsx");
    }

    [Fact]
    public async Task Import_history_lists_newest_first()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();

        var first = await (await ImportFileAsync(client, $"first-{tag}.xlsx", new { sku = $"hist-1-{tag}", name = "One" })).ReadAsync<ImportResponse>();
        factory.Clock.Advance(TimeSpan.FromMinutes(5));
        var second = await (await ImportFileAsync(client, $"second-{tag}.xlsx", new { sku = $"hist-2-{tag}", name = "Two" })).ReadAsync<ImportResponse>();

        var ids = (await ImportHistoryAsync(client)).Select(i => i.Id).ToList();
        Assert.True(ids.IndexOf(second.ImportId) < ids.IndexOf(first.ImportId));
    }

    [Fact]
    public async Task Imported_products_remember_their_import_and_can_be_listed_by_it()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();
        var single = await CreateAsync(client, $"link-single-{tag}", "Created on its own");

        var first = await (await ImportFileAsync(client, $"first-{tag}.xlsx",
            new { sku = $"link-a-{tag}", name = "Link A" },
            new { sku = $"link-b-{tag}", name = "Link B" })).ReadAsync<ImportResponse>();
        var second = await (await ImportAsync(client, new { sku = $"link-c-{tag}", name = "Link C" })).ReadAsync<ImportResponse>();

        Assert.Null(single.ImportId);
        Assert.Null(single.ImportFileName);

        var fromFirst = await client.GetFromJsonAsync<Paged<ProductResponse>>($"/api/products?importId={first.ImportId}", Json.Options);
        Assert.Equal([$"LINK-A-{tag}".ToUpperInvariant(), $"LINK-B-{tag}".ToUpperInvariant()],
            fromFirst!.Items.Select(p => p.Sku).Order());
        Assert.All(fromFirst.Items, p =>
        {
            Assert.Equal(first.ImportId, p.ImportId);
            Assert.Equal($"first-{tag}.xlsx", p.ImportFileName);
        });

        var fromSecond = await client.GetFromJsonAsync<Paged<ProductResponse>>($"/api/products?importId={second.ImportId}", Json.Options);
        var c = Assert.Single(fromSecond!.Items);
        Assert.Null(c.ImportFileName); // that import had no file name

        // The link survives edits and shows on every endpoint that returns a product.
        var updated = await (await client.PutAsJsonAsync($"/api/products/{c.Id}", new { name = "Link C (renamed)" })).ReadAsync<ProductResponse>();
        var deactivated = await (await client.PostAsync($"/api/products/{fromFirst.Items[0].Id}/deactivate", null)).ReadAsync<ProductResponse>();
        Assert.Equal(second.ImportId, updated.ImportId);
        Assert.Equal(first.ImportId, deactivated.ImportId);
        Assert.Equal($"first-{tag}.xlsx", deactivated.ImportFileName);
    }

    [Fact]
    public async Task One_import_record_can_be_fetched_by_id()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var tag = Json.Unique();
        var imported = await (await ImportFileAsync(client, $"one-{tag}.xlsx",
            new { sku = $"one-a-{tag}", name = "One A" })).ReadAsync<ImportResponse>();

        var record = await client.GetFromJsonAsync<ProductImportResponse>($"/api/products/imports/{imported.ImportId}", Json.Options);
        var missing = await client.GetAsync("/api/products/imports/999999");
        var employee = await factory.CreateEmployeeAsync();
        var asEmployee = await factory.LoggedInAsync(employee.Email!, TestUsers.DefaultPassword);

        Assert.Equal($"one-{tag}.xlsx", record!.FileName);
        Assert.Equal(1, record.RowCount);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await asEmployee.GetAsync($"/api/products/imports/{imported.ImportId}")).StatusCode);
    }

    [Fact]
    public async Task Listing_by_an_unknown_or_invalid_import_id()
    {
        var client = await factory.LoggedInAsManagerAsync();

        var unknown = await client.GetFromJsonAsync<Paged<ProductResponse>>("/api/products?importId=999999", Json.Options);
        var invalid = await client.GetAsync("/api/products?importId=0");

        Assert.Equal(0, unknown!.TotalCount);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Import_history_is_manager_only()
    {
        var employee = await factory.CreateEmployeeAsync();
        var asEmployee = await factory.LoggedInAsync(employee.Email!, TestUsers.DefaultPassword);
        var anonymous = factory.CreateApiClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await asEmployee.GetAsync("/api/products/imports")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/products/imports")).StatusCode);
    }

    [Fact]
    public async Task Import_is_manager_only()
    {
        var employee = await factory.CreateEmployeeAsync();
        var asEmployee = await factory.LoggedInAsync(employee.Email!, TestUsers.DefaultPassword);
        var anonymous = factory.CreateApiClient();
        var row = new { sku = $"imp-denied-{Json.Unique()}", name = "Denied" };

        Assert.Equal(HttpStatusCode.Forbidden, (await ImportAsync(asEmployee, row)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ImportAsync(anonymous, row)).StatusCode);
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
