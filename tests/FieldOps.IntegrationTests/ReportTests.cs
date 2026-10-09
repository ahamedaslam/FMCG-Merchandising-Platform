using System.Net;
using System.Net.Http.Json;
using FieldOps.IntegrationTests.Infrastructure;

namespace FieldOps.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ReportTests(ApiFactory factory)
{
    private async Task<(Arrange A, int Store, Guid Ahmed, Guid Sara, List<int> P, int WithFindings, int Clean, int Pending)> BuildAsync()
    {
        var a = await Arrange.AsManagerAsync(factory);
        var store = await a.StoreAsync();
        var ahmed = await a.EmployeeAsync("Ahmed");
        var sara = await a.EmployeeAsync("Sara");
        var p = await a.ProductsAsync(3);

        async Task<int> Visit(Guid e, DateOnly d) =>
            (await (await a.CreateVisitAsync(store, e, d, p)).ReadAsync<VisitDetailsResponse>()).Id;

        var withFindings = await Visit(ahmed.Id, a.Today);
        await a.CompleteAsync(withFindings,
            [(p[2], "OutOfStock", "Shelf empty; storeroom also empty"), (p[1], "LowStock", "Two units left")],
            [("ShelfPlacement", p[2], "Competitor took the space"), ("Other", null, "Fridge not cooling")]);

        factory.Clock.Advance(TimeSpan.FromMinutes(10)); // so the two submissions have different times
        var clean = await Visit(sara.Id, a.Today);
        await a.CompleteAsync(clean, []);

        var pending = await Visit(ahmed.Id, a.Today.AddDays(1));
        return (a, store, ahmed.Id, sara.Id, p, withFindings, clean, pending);
    }

    private static async Task<List<ReportSummaryResponse>> ListAsync(HttpClient c, string q) =>
        (await c.GetFromJsonAsync<Paged<ReportSummaryResponse>>($"/api/reports?{q}", Json.Options))!.Items;

    [Fact]
    public async Task List_shows_only_submitted_reports_newest_first_with_finding_counts()
    {
        var s = await BuildAsync();

        var reports = await ListAsync(s.A.Manager, $"storeId={s.Store}");

        Assert.Equal([s.Clean, s.WithFindings], reports.Select(r => r.VisitId)); // pending visit excluded
        var r = reports.Single(x => x.VisitId == s.WithFindings);
        Assert.Equal((3, 1, 1, 2), (r.ProductCount, r.LowStockCount, r.OutOfStockCount, r.IssueCount));
        Assert.True(r.SubmittedAt >= r.StartedAt);
        Assert.Equal("Ahmed", r.EmployeeName);
    }

    [Fact]
    public async Task Filters_by_out_of_stock_issues_and_employee()
    {
        var s = await BuildAsync();

        Assert.Equal([s.WithFindings], (await ListAsync(s.A.Manager, $"storeId={s.Store}&hasOutOfStock=true")).Select(r => r.VisitId));
        Assert.Equal([s.WithFindings], (await ListAsync(s.A.Manager, $"storeId={s.Store}&hasIssues=true")).Select(r => r.VisitId));
        Assert.Equal([s.Clean], (await ListAsync(s.A.Manager, $"storeId={s.Store}&employeeId={s.Sara}")).Select(r => r.VisitId));
        Assert.Empty(await ListAsync(s.A.Manager, $"storeId={s.Store}&from={s.A.Today.AddDays(1):yyyy-MM-dd}"));
    }

    [Fact]
    public async Task Report_detail_has_everything_the_spec_lists()
    {
        var s = await BuildAsync();

        var report = await s.A.Manager.GetFromJsonAsync<VisitDetailsResponse>($"/api/reports/{s.WithFindings}", Json.Options);

        Assert.NotNull(report!.Store.Address);                  // store information
        Assert.Equal("Ahmed", report.Employee.FullName);         // assigned employee
        Assert.Equal(s.A.Today, report.PlannedDate);             // planned date
        Assert.NotNull(report.StartedAt);                        // actual start
        Assert.NotNull(report.SubmittedAt);                      // actual submission
        Assert.Equal("Submitted", report.Status);                // status
        Assert.Equal(3, report.ProductChecks.Count);             // product inspection results
        var oos = Assert.Single(report.ProductChecks, c => c.StockStatus == "OutOfStock"); // out-of-stock items
        Assert.Equal("Shelf empty; storeroom also empty", oos.Note);
        Assert.Equal(2, report.Issues.Count);                    // merchandising issues
    }

    [Fact]
    public async Task A_visit_that_is_not_submitted_has_no_report()
    {
        var s = await BuildAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await s.A.Manager.GetAsync($"/api/reports/{s.Pending}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.A.Manager.GetAsync("/api/reports/999999")).StatusCode);
    }

    [Theory]
    [InlineData("/api/reports")]
    [InlineData("/api/reports/1")]
    public async Task Employees_get_403_and_anonymous_401(string url)
    {
        var a = await Arrange.AsManagerAsync(factory);
        var emp = await a.EmployeeAsync();
        var asEmployee = await factory.LoggedInAsync(emp.Email, Arrange.EmployeePassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await asEmployee.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateApiClient().GetAsync(url)).StatusCode);
    }
}
