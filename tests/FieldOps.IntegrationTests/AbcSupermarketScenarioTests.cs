using System.Net;
using System.Net.Http.Json;
using FieldOps.IntegrationTests.Infrastructure;

namespace FieldOps.IntegrationTests;

/// <summary>
/// The MVP's primary acceptance test (spec, section 8): all 14 steps, only through the public API,
/// exactly as the frontend will call it. No database shortcuts.
/// </summary>
[Collection(ApiCollection.Name)]
public class AbcSupermarketScenarioTests(ApiFactory factory)
{
    [Fact]
    public async Task The_complete_ABC_Supermarket_workflow()
    {
        var tag = Json.Unique();

        // 1. The manager logs in.
        var manager = factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.OK, (await manager.LoginAsync(ApiFactory.ManagerEmail, ApiFactory.ManagerPassword)).StatusCode);

        // 2. The manager creates a store called ABC Supermarket.
        var store = await (await manager.PostAsJsonAsync("/api/stores", new
        {
            name = "ABC Supermarket",
            address = $"King Fahd Rd, Al Olaya, Unit {tag}",
            city = "Riyadh",
            contactName = "Store Supervisor",
            contactPhone = "+966 11 000 0000"
        })).ReadAsync<StoreResponse>();

        // 3. The manager registers a field employee called Ahmed.
        var ahmedEmail = $"ahmed.{tag}@fieldops.test";
        var ahmed = await (await manager.PostAsJsonAsync("/api/employees", new
        {
            fullName = "Ahmed",
            email = ahmedEmail,
            phoneNumber = "+966 55 123 4567",
            password = "Ahmed#2026"
        })).ReadAsync<EmployeeResponse>();

        // (Products to inspect, from the product master.)
        var products = new List<ProductResponse>();
        foreach (var (sku, name) in new[] { ("WATER-500", "Mineral Water 500ml"), ("JUICE-1L", "Orange Juice 1L"), ("CHIPS-150", "Potato Chips 150g") })
            products.Add(await (await manager.PostAsJsonAsync("/api/products",
                new { sku = $"{sku}-{tag}", name, brand = "Client Brand" })).ReadAsync<ProductResponse>());
        var (water, juice, chips) = (products[0], products[1], products[2]);

        // 4. The manager creates a visit assignment for Ahmed at ABC Supermarket.
        var today = (await manager.GetFromJsonAsync<DashboardResponse>("/api/dashboard", Json.Options))!.Today;
        var assign = await manager.PostAsJsonAsync("/api/visits", new
        {
            storeId = store.Id,
            employeeId = ahmed.Id,
            plannedDate = today,
            instructions = "Check the beverage aisle and the snack end-cap.",
            productIds = products.Select(p => p.Id)
        });
        Assert.Equal(HttpStatusCode.Created, assign.StatusCode);
        var visitId = (await assign.ReadAsync<VisitDetailsResponse>()).Id;

        // 5. Ahmed logs in and sees the assigned visit.
        var asAhmed = factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.OK, (await asAhmed.LoginAsync(ahmedEmail, "Ahmed#2026")).StatusCode);
        var myVisits = await asAhmed.GetFromJsonAsync<Paged<VisitSummaryResponse>>("/api/my/visits", Json.Options);
        Assert.Equal("ABC Supermarket", Assert.Single(myVisits!.Items).StoreName);

        // 6. Ahmed opens the assignment and starts the visit.
        var opened = await asAhmed.GetFromJsonAsync<VisitDetailsResponse>($"/api/my/visits/{visitId}", Json.Options);
        Assert.Equal("Check the beverage aisle and the snack end-cap.", opened!.Instructions);
        Assert.Equal(HttpStatusCode.OK, (await asAhmed.PostAsync($"/api/my/visits/{visitId}/start", null)).StatusCode);

        // 7–8. Ahmed inspects three products: two Available and one Out of Stock.
        // 9. He records an observation explaining the stock shortage.
        Assert.Equal(HttpStatusCode.OK, (await asAhmed.PutAsJsonAsync($"/api/my/visits/{visitId}/checks/{water.Id}", new { stockStatus = "Available" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await asAhmed.PutAsJsonAsync($"/api/my/visits/{visitId}/checks/{juice.Id}", new { stockStatus = "Available" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await asAhmed.PutAsJsonAsync($"/api/my/visits/{visitId}/checks/{chips.Id}",
            new { stockStatus = "OutOfStock", note = "Shelf empty and none in the storeroom. Last delivery was 5 days ago." })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await asAhmed.PutAsJsonAsync($"/api/my/visits/{visitId}/notes",
            new { notes = "Store supervisor will place an urgent order for chips." })).StatusCode);

        // 10. Ahmed submits the visit report.
        // 11. The backend validates the request and persists the visit and product inspection results.
        var submit = await asAhmed.PostAsync($"/api/my/visits/{visitId}/submit", null);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await asAhmed.PostAsync($"/api/my/visits/{visitId}/submit", null)).StatusCode);

        // 12. The manager opens the dashboard and sees the submitted visit and the out-of-stock issue.
        var dashboard = await manager.GetFromJsonAsync<DashboardResponse>($"/api/dashboard?storeId={store.Id}", Json.Options);
        Assert.Equal(1, dashboard!.Visits.Submitted);
        Assert.Equal(1, dashboard.Visits.Total);
        Assert.Equal(1, dashboard.Stock.OutOfStock);
        Assert.Equal(2, dashboard.Stock.Available);
        Assert.Equal("Potato Chips 150g", Assert.Single(dashboard.TopOutOfStockProducts).Name);
        Assert.Equal(1m, Assert.Single(dashboard.EmployeeCompletion).CompletionRate);

        // 13. The manager opens the visit report and reviews the inspection details.
        var reportRow = Assert.Single((await manager.GetFromJsonAsync<Paged<ReportSummaryResponse>>(
            $"/api/reports?storeId={store.Id}", Json.Options))!.Items);
        Assert.Equal((3, 1, 0), (reportRow.ProductCount, reportRow.OutOfStockCount, reportRow.LowStockCount));

        var report = await manager.GetFromJsonAsync<VisitDetailsResponse>($"/api/reports/{visitId}", Json.Options);
        Assert.Equal("ABC Supermarket", report!.Store.Name);
        Assert.Equal("Ahmed", report.Employee.FullName);
        Assert.Equal(today, report.PlannedDate);
        Assert.NotNull(report.StartedAt);
        Assert.NotNull(report.SubmittedAt);
        Assert.Equal("Submitted", report.Status);
        Assert.Equal(["Available", "Available", "OutOfStock"], report.ProductChecks.Select(c => c.StockStatus).Order());
        Assert.StartsWith("Shelf empty", report.ProductChecks.Single(c => c.ProductId == chips.Id).Note);
        Assert.Equal("Store supervisor will place an urgent order for chips.", report.EmployeeNotes);

        // 14. The visit remains available in the historical reports.
        factory.Clock.Advance(TimeSpan.FromMinutes(30));
        var later = await manager.GetFromJsonAsync<VisitDetailsResponse>($"/api/reports/{visitId}", Json.Options);
        Json.AssertSame(report, later!);
        var history = await asAhmed.GetFromJsonAsync<Paged<VisitSummaryResponse>>("/api/my/visits?state=Submitted", Json.Options);
        Assert.Equal(visitId, Assert.Single(history!.Items).Id);
    }
}
