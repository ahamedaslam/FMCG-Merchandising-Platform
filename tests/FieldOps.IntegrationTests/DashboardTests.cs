using System.Net;
using System.Net.Http.Json;
using FieldOps.IntegrationTests.Infrastructure;

namespace FieldOps.IntegrationTests;

[Collection(ApiCollection.Name)]
public class DashboardTests(ApiFactory factory)
{
    /// <summary>
    /// One store with a known mix of visits, so every dashboard number can be checked exactly:
    ///   v1 Ahmed today      Submitted: p1 OutOfStock, p2 LowStock, p3 Available; 2 issues
    ///   v2 Sara  today      Submitted: all Available; 1 issue
    ///   v3 Ahmed tomorrow   Pending
    ///   v4 Omar  today      InProgress, with an UNSUBMITTED OutOfStock draft + draft issue (must not count)
    ///   v5 Ahmed 2 days ago Overdue (never started)
    ///   v6 Sara  tomorrow   Cancelled
    ///   v7 Omar  yesterday  Overdue although started (InProgress in the past is Overdue, not InProgress)
    /// </summary>
    private async Task<Scenario> BuildAsync()
    {
        var a = await Arrange.AsManagerAsync(factory);
        var store = await a.StoreAsync();
        var ahmed = await a.EmployeeAsync("Ahmed " + Json.Unique());
        var sara = await a.EmployeeAsync("Sara " + Json.Unique());
        var omar = await a.EmployeeAsync("Omar " + Json.Unique());
        var p = await a.ProductsAsync(3);
        var today = a.Today;

        async Task<int> Visit(Guid employee, DateOnly date)
        {
            var response = await a.CreateVisitAsync(store, employee, date, p);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.ReadAsync<VisitDetailsResponse>()).Id;
        }

        var v1 = await Visit(ahmed.Id, today);
        await a.CompleteAsync(v1,
            [(p[0], "OutOfStock", "Shelf and storeroom empty"), (p[1], "LowStock", "Two left")],
            [("ShelfPlacement", p[0], "Competitor took the space"), ("PricingLabel", null, "Old price tags")]);

        var v2 = await Visit(sara.Id, today);
        await a.CompleteAsync(v2, [], [("Other", null, "Aisle blocked by pallets")]);

        var v3 = await Visit(ahmed.Id, today.AddDays(1));

        var v4 = await Visit(omar.Id, today);
        await a.CompleteAsync(v4, [(p[0], "OutOfStock", "draft")], [("DamagedProduct", null, "draft")], submit: false);

        var v5 = await a.PastVisitInDbAsync(store, ahmed.Id, p[0], daysAgo: 2);

        var v6 = await Visit(sara.Id, today.AddDays(1));
        await a.Manager.PostAsJsonAsync($"/api/visits/{v6}/cancel", new { reason = "Store closed" });

        var v7 = await a.PastVisitInDbAsync(store, omar.Id, p[0], daysAgo: 1);
        await a.StartAsync(v7);

        return new Scenario(a, store, ahmed.Id, sara.Id, omar.Id, p, [v1, v2, v3, v4, v5, v6, v7]);
    }

    private record Scenario(Arrange A, int StoreId, Guid Ahmed, Guid Sara, Guid Omar, List<int> Products, int[] V);

    private static async Task<DashboardResponse> GetAsync(HttpClient manager, string query) =>
        (await manager.GetFromJsonAsync<DashboardResponse>($"/api/dashboard?{query}", Json.Options))!;

    [Fact]
    public async Task Every_number_matches_the_metric_definitions()
    {
        var s = await BuildAsync();

        var d = await GetAsync(s.A.Manager, $"storeId={s.StoreId}");

        // Visit states: exclusive buckets that add up to Total; Cancelled outside Total.
        Assert.Equal(new VisitCountsResponse(Total: 6, Pending: 1, InProgress: 1, Overdue: 2, Submitted: 2, Cancelled: 1), d.Visits);
        Assert.Equal(d.Visits.Total, d.Visits.Pending + d.Visits.InProgress + d.Visits.Overdue + d.Visits.Submitted);

        // Findings from submitted reports only: v4's draft OutOfStock and draft issue are excluded.
        Assert.Equal(new StockCountsResponse(Available: 4, LowStock: 1, OutOfStock: 1), d.Stock);
        Assert.Equal(3, d.IssueCount);
        Assert.Equal(["Other", "PricingLabel", "ShelfPlacement"], d.IssuesByCategory.Select(i => i.Category).Order());
        Assert.All(d.IssuesByCategory, i => Assert.Equal(1, i.Count));

        var top = Assert.Single(d.TopOutOfStockProducts);
        Assert.Equal(s.Products[0], top.ProductId);
        Assert.Equal(1, top.OutOfStockCount);

        // Completion = Submitted ÷ due (planned ≤ today, not cancelled). Lowest first.
        Assert.Equal([s.Omar, s.Ahmed, s.Sara], d.EmployeeCompletion.Select(e => e.EmployeeId));
        var omar = d.EmployeeCompletion[0];
        var ahmed = d.EmployeeCompletion[1];
        var sara = d.EmployeeCompletion[2];
        Assert.Equal((2, 0, 1, 0m), (omar.DueVisits, omar.Submitted, omar.Overdue, omar.CompletionRate));
        Assert.Equal((2, 1, 1, 0.5m), (ahmed.DueVisits, ahmed.Submitted, ahmed.Overdue, ahmed.CompletionRate)); // tomorrow's v3 isn't due
        Assert.Equal((1, 1, 0, 1m), (sara.DueVisits, sara.Submitted, sara.Overdue, sara.CompletionRate));     // cancelled v6 excluded
    }

    [Fact]
    public async Task Filters_by_employee_date_range_and_state()
    {
        var s = await BuildAsync();
        var today = s.A.Today;

        var ahmed = await GetAsync(s.A.Manager, $"storeId={s.StoreId}&employeeId={s.Ahmed}");
        Assert.Equal(new VisitCountsResponse(3, 1, 0, 1, 1, 0), ahmed.Visits);
        Assert.Single(ahmed.EmployeeCompletion);

        var todayOnly = await GetAsync(s.A.Manager, $"storeId={s.StoreId}&from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}");
        Assert.Equal(new VisitCountsResponse(3, 0, 1, 0, 2, 0), todayOnly.Visits);

        var overdue = await GetAsync(s.A.Manager, $"storeId={s.StoreId}&state=Overdue");
        Assert.Equal(new VisitCountsResponse(2, 0, 0, 2, 0, 0), overdue.Visits);
        Assert.Equal(new StockCountsResponse(0, 0, 0), overdue.Stock); // no submitted reports in this slice
    }

    [Fact]
    public async Task Dashboard_counts_equal_the_visit_list_counts_for_every_state()
    {
        // The same visit must never be counted differently on two screens.
        var s = await BuildAsync();
        var d = await GetAsync(s.A.Manager, "");

        async Task<int> ListCount(string state) =>
            (await s.A.Manager.GetFromJsonAsync<Paged<VisitSummaryResponse>>($"/api/visits?state={state}&pageSize=1", Json.Options))!.TotalCount;

        Assert.Equal(d.Visits.Pending, await ListCount("Pending"));
        Assert.Equal(d.Visits.InProgress, await ListCount("InProgress"));
        Assert.Equal(d.Visits.Overdue, await ListCount("Overdue"));
        Assert.Equal(d.Visits.Submitted, await ListCount("Submitted"));
        Assert.Equal(d.Visits.Cancelled, await ListCount("Cancelled"));
        Assert.Equal(d.Visits.Total, d.Visits.Pending + d.Visits.InProgress + d.Visits.Overdue + d.Visits.Submitted);

        var reports = await s.A.Manager.GetFromJsonAsync<Paged<ReportSummaryResponse>>("/api/reports?pageSize=1", Json.Options);
        Assert.Equal(d.Visits.Submitted, reports!.TotalCount);
    }

    [Fact]
    public async Task Empty_filter_result_is_all_zeros_not_an_error()
    {
        var a = await Arrange.AsManagerAsync(factory);
        var emptyStore = await a.StoreAsync();

        var d = await GetAsync(a.Manager, $"storeId={emptyStore}");

        Assert.Equal(new VisitCountsResponse(0, 0, 0, 0, 0, 0), d.Visits);
        Assert.Empty(d.EmployeeCompletion);
        Assert.Empty(d.TopOutOfStockProducts);
    }

    [Fact]
    public async Task Invalid_filters_are_400()
    {
        var a = await Arrange.AsManagerAsync(factory);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.Manager.GetAsync("/api/dashboard?from=2026-10-20&to=2026-10-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.Manager.GetAsync("/api/dashboard?state=Bogus")).StatusCode);
    }

    [Fact]
    public async Task Employees_get_403_and_anonymous_401()
    {
        var a = await Arrange.AsManagerAsync(factory);
        var emp = await a.EmployeeAsync();
        var asEmployee = await factory.LoggedInAsync(emp.Email, Arrange.EmployeePassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await asEmployee.GetAsync("/api/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateApiClient().GetAsync("/api/dashboard")).StatusCode);
    }
}
