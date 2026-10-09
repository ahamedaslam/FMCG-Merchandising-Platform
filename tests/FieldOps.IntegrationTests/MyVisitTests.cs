using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FieldOps.Domain;
using FieldOps.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.IntegrationTests;

/// <summary>The field employee's side: steps 5–11 of the ABC Supermarket scenario, plus every way it must refuse.</summary>
[Collection(ApiCollection.Name)]
public class MyVisitTests(ApiFactory factory)
{
    private static string Url(int visitId, string suffix = "") => $"/api/my/visits/{visitId}{suffix}";

    private static Task<HttpResponseMessage> Check(HttpClient c, int visitId, int productId, string status, string? note = null) =>
        c.PutAsJsonAsync(Url(visitId, $"/checks/{productId}"), new { stockStatus = status, note });

    // ── The ABC Supermarket scenario, employee side ──

    [Fact]
    public async Task Ahmed_completes_the_ABC_Supermarket_visit_end_to_end()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var (water, juice, chips) = (setup.ProductIds[0], setup.ProductIds[1], setup.ProductIds[2]);
        var ahmed = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);

        // 5. Ahmed sees the visit.
        var mine = await ahmed.GetFromJsonAsync<Paged<VisitSummaryResponse>>("/api/my/visits?state=Pending", Json.Options);
        var row = Assert.Single(mine!.Items);
        Assert.Equal(setup.VisitId, row.Id);

        // 6. Opens it: store details and instructions, then starts.
        var opened = await ahmed.GetFromJsonAsync<VisitDetailsResponse>(Url(setup.VisitId), Json.Options);
        Assert.Equal("King Fahd Rd, Al Olaya", opened!.Store.Address);
        Assert.Equal("Check beverage aisle and snack end-cap.", opened.Instructions);

        var started = await (await ahmed.PostAsync(Url(setup.VisitId, "/start"), null)).ReadAsync<VisitDetailsResponse>();
        Assert.Equal("InProgress", started.Status);
        Assert.Equal(factory.Clock.GetUtcNow(), started.StartedAt);

        // 7–8. Inspects three products: two Available, one Out of Stock.
        Assert.Equal(HttpStatusCode.OK, (await Check(ahmed, setup.VisitId, water, "Available")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Check(ahmed, setup.VisitId, juice, "Available")).StatusCode);
        // 9. Records an observation explaining the shortage.
        Assert.Equal(HttpStatusCode.OK, (await Check(ahmed, setup.VisitId, chips, "OutOfStock",
            "Shelf empty; storeroom also empty. Last delivery 5 days ago.")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ahmed.PutAsJsonAsync(Url(setup.VisitId, "/notes"),
            new { notes = "Store manager will raise an urgent order." })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ahmed.PostAsJsonAsync(Url(setup.VisitId, "/issues"),
            new { category = "ShelfPlacement", productId = chips, description = "Empty shelf space given to a competitor." })).StatusCode);

        // 10. Submits.
        var submit = await ahmed.PostAsync(Url(setup.VisitId, "/submit"), null);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        var report = await submit.ReadAsync<VisitDetailsResponse>();
        Assert.Equal("Submitted", report.Status);
        Assert.Equal(factory.Clock.GetUtcNow(), report.SubmittedAt);

        // 11. Persisted exactly — read straight from the database.
        await factory.WithDbAsync(async db =>
        {
            var visit = await db.Visits.Include(v => v.ProductChecks).Include(v => v.Issues).SingleAsync(v => v.Id == setup.VisitId);
            Assert.Equal(VisitStatus.Submitted, visit.Status);
            Assert.Equal("Store manager will raise an urgent order.", visit.EmployeeNotes);
            Assert.All(visit.ProductChecks, c => Assert.NotNull(c.CheckedAt));
            Assert.Equal(2, visit.ProductChecks.Count(c => c.StockStatus == StockStatus.Available));
            var oos = Assert.Single(visit.ProductChecks, c => c.StockStatus == StockStatus.OutOfStock);
            Assert.Equal(chips, oos.ProductId);
            Assert.StartsWith("Shelf empty", oos.Note);
            Assert.Equal(IssueCategory.ShelfPlacement, Assert.Single(visit.Issues).Category);
        });

        // The manager sees the identical report; Ahmed's history shows it as Submitted.
        var managerView = await arrange.Manager.GetFromJsonAsync<VisitDetailsResponse>($"/api/visits/{setup.VisitId}", Json.Options);
        Json.AssertSame(report, managerView!);
        var history = await ahmed.GetFromJsonAsync<Paged<VisitSummaryResponse>>("/api/my/visits?state=Submitted", Json.Options);
        Assert.Equal(setup.VisitId, Assert.Single(history!.Items).Id);
    }

    // ── Ownership: one employee can never see or touch another's visits ──

    [Fact]
    public async Task Another_employees_list_does_not_contain_Ahmeds_visit()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        await arrange.VisitAsync();
        var sara = await arrange.EmployeeAsync("Sara");
        var asSara = await factory.LoggedInAsync(sara.Email, Arrange.EmployeePassword);

        var list = await asSara.GetFromJsonAsync<Paged<VisitSummaryResponse>>("/api/my/visits", Json.Options);

        Assert.Equal(0, list!.TotalCount);
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "/start")]
    [InlineData("PUT", "/checks/{product}")]
    [InlineData("POST", "/issues")]
    [InlineData("DELETE", "/issues/{issue}")]
    [InlineData("PUT", "/notes")]
    [InlineData("POST", "/submit")]
    public async Task Another_employee_gets_404_on_every_action_and_nothing_changes(string method, string suffix)
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var asAhmed = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);
        await asAhmed.PostAsync(Url(setup.VisitId, "/start"), null);
        await Check(asAhmed, setup.VisitId, setup.ProductIds[0], "Available");
        var issue = await (await asAhmed.PostAsJsonAsync(Url(setup.VisitId, "/issues"),
            new { category = "Other", description = "Ahmed's issue" })).ReadAsync<VisitDetailsResponse>();
        var before = await asAhmed.GetFromJsonAsync<VisitDetailsResponse>(Url(setup.VisitId), Json.Options);

        var sara = await arrange.EmployeeAsync("Sara");
        var asSara = await factory.LoggedInAsync(sara.Email, Arrange.EmployeePassword);
        var path = Url(setup.VisitId, suffix
            .Replace("{product}", setup.ProductIds[0].ToString())
            .Replace("{issue}", issue.Issues.Single().Id.ToString()));
        var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = method is "GET" or "DELETE" ? null
                : JsonContent.Create(new { stockStatus = "OutOfStock", note = "Sara was here", category = "Other", description = "Sara's issue", notes = "Sara's notes" })
        };

        var response = await asSara.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode); // not 403: doesn't even confirm the visit exists
        var after = await asAhmed.GetFromJsonAsync<VisitDetailsResponse>(Url(setup.VisitId), Json.Options);
        Json.AssertSame(before, after);
    }

    [Fact]
    public async Task The_404_for_someone_elses_visit_is_identical_to_a_nonexistent_one()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var sara = await arrange.EmployeeAsync("Sara");
        var asSara = await factory.LoggedInAsync(sara.Email, Arrange.EmployeePassword);

        var other = await asSara.GetAsync(Url(setup.VisitId));
        var missing = await asSara.GetAsync(Url(999999));

        Assert.Equal(await TitleOf(other), await TitleOf(missing));
        Assert.Equal(other.StatusCode, missing.StatusCode);
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "/start")]
    [InlineData("POST", "/submit")]
    public async Task Manager_cannot_fill_in_reports_and_anonymous_is_401(string method, string suffix)
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();

        var asManager = await arrange.Manager.SendAsync(new HttpRequestMessage(new HttpMethod(method), Url(setup.VisitId, suffix)));
        var anonymous = await factory.CreateApiClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), Url(setup.VisitId, suffix)));

        Assert.Equal(HttpStatusCode.Forbidden, asManager.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    // ── Start ──

    [Fact]
    public async Task Cannot_start_before_the_planned_date()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync(arrange.Today.AddDays(1));
        var ahmed = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);

        var response = await ahmed.PostAsync(Url(setup.VisitId, "/start"), null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_overdue_visit_can_still_be_started_and_completed()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var storeId = await arrange.StoreAsync();
        var ahmed = await arrange.EmployeeAsync();
        var products = await arrange.ProductsAsync(1);
        var overdue = await arrange.PastVisitInDbAsync(storeId, ahmed.Id, products[0], daysAgo: 1);
        var client = await factory.LoggedInAsync(ahmed.Email, Arrange.EmployeePassword);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(Url(overdue, "/start"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Check(client, overdue, products[0], "Available")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(Url(overdue, "/submit"), null)).StatusCode);
    }

    [Fact]
    public async Task Starting_twice_or_starting_a_cancelled_visit_is_409()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var started = await arrange.VisitAsync();
        var cancelled = await arrange.VisitAsync();
        await arrange.Manager.PostAsJsonAsync($"/api/visits/{cancelled.VisitId}/cancel", new { reason = "Not needed" });
        var a = await factory.LoggedInAsync(started.EmployeeEmail, Arrange.EmployeePassword);
        var b = await factory.LoggedInAsync(cancelled.EmployeeEmail, Arrange.EmployeePassword);
        await a.PostAsync(Url(started.VisitId, "/start"), null);

        Assert.Equal(HttpStatusCode.Conflict, (await a.PostAsync(Url(started.VisitId, "/start"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await b.PostAsync(Url(cancelled.VisitId, "/start"), null)).StatusCode);
    }

    // ── Recording ──

    [Fact]
    public async Task Recording_before_start_is_409()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var ahmed = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);

        var response = await Check(ahmed, setup.VisitId, setup.ProductIds[0], "Available");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Drafts_are_saved_immediately_and_survive_a_new_session()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var phone = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);
        await phone.PostAsync(Url(setup.VisitId, "/start"), null);
        await Check(phone, setup.VisitId, setup.ProductIds[0], "LowStock", "Two units left");
        await Check(phone, setup.VisitId, setup.ProductIds[0], "OutOfStock", "Sold out while I was here"); // changed mind

        // Signal lost; Ahmed logs in again on another device.
        var laterSession = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);
        var visit = await laterSession.GetFromJsonAsync<VisitDetailsResponse>(Url(setup.VisitId), Json.Options);

        var check = visit!.ProductChecks.Single(c => c.ProductId == setup.ProductIds[0]);
        Assert.Equal("OutOfStock", check.StockStatus);
        Assert.Equal("Sold out while I was here", check.Note);
        Assert.Equal(1, visit.ProductChecks.Count(c => c.StockStatus is not null));
    }

    [Fact]
    public async Task Product_not_on_the_visit_is_400()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var otherProduct = (await arrange.ProductsAsync(1))[0];
        var ahmed = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);
        await ahmed.PostAsync(Url(setup.VisitId, "/start"), null);

        Assert.Equal(HttpStatusCode.BadRequest, (await Check(ahmed, setup.VisitId, otherProduct, "Available")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ahmed.PostAsJsonAsync(Url(setup.VisitId, "/issues"),
            new { category = "PricingLabel", productId = otherProduct, description = "Wrong price" })).StatusCode);
    }

    [Theory]
    [InlineData("""{ "stockStatus": "Missing" }""")]
    [InlineData("""{ "stockStatus": 99 }""")]
    [InlineData("""{ "stockStatus": 0 }""")]
    [InlineData("""{ "note": "no status" }""")]
    public async Task Unknown_numeric_or_missing_stock_status_is_400(string json)
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var ahmed = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);
        await ahmed.PostAsync(Url(setup.VisitId, "/start"), null);

        var response = await ahmed.PutAsync(Url(setup.VisitId, $"/checks/{setup.ProductIds[0]}"),
            new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Issues_can_be_added_and_removed_while_in_progress()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var ahmed = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);
        await ahmed.PostAsync(Url(setup.VisitId, "/start"), null);

        var added = await (await ahmed.PostAsJsonAsync(Url(setup.VisitId, "/issues"),
            new { category = "ExpiredProduct", productId = setup.ProductIds[1], description = "Three expired units at front" }))
            .ReadAsync<VisitDetailsResponse>();
        var issue = Assert.Single(added.Issues);
        Assert.Equal("ExpiredProduct", issue.Category);
        Assert.NotNull(issue.ProductName);

        var removed = await (await ahmed.DeleteAsync(Url(setup.VisitId, $"/issues/{issue.Id}"))).ReadAsync<VisitDetailsResponse>();
        Assert.Empty(removed.Issues);
    }

    // ── Submit ──

    [Fact]
    public async Task Submit_with_unchecked_products_is_400_listing_each_one_and_stays_in_progress()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var ahmed = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);
        await ahmed.PostAsync(Url(setup.VisitId, "/start"), null);
        await Check(ahmed, setup.VisitId, setup.ProductIds[0], "Available");

        var response = await ahmed.PostAsync(Url(setup.VisitId, "/submit"), null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(2, (await DetailsOf(response)).Count);
        var visit = await ahmed.GetFromJsonAsync<VisitDetailsResponse>(Url(setup.VisitId), Json.Options);
        Assert.Equal("InProgress", visit!.Status);
    }

    [Theory]
    [InlineData("OutOfStock")]
    [InlineData("LowStock")]
    public async Task Submit_requires_a_note_for_stock_problems(string problem)
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var ahmed = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);
        await ahmed.PostAsync(Url(setup.VisitId, "/start"), null);
        await Check(ahmed, setup.VisitId, setup.ProductIds[0], "Available");
        await Check(ahmed, setup.VisitId, setup.ProductIds[1], "Available");
        await Check(ahmed, setup.VisitId, setup.ProductIds[2], problem); // no note

        var response = await ahmed.PostAsync(Url(setup.VisitId, "/submit"), null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("note is required", Assert.Single(await DetailsOf(response)));
    }

    [Fact]
    public async Task A_submitted_report_is_locked_against_every_change()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var ahmed = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);
        await ahmed.PostAsync(Url(setup.VisitId, "/start"), null);
        foreach (var p in setup.ProductIds)
            await Check(ahmed, setup.VisitId, p, "Available");
        var withIssue = await (await ahmed.PostAsJsonAsync(Url(setup.VisitId, "/issues"),
            new { category = "Other", description = "Before submit" })).ReadAsync<VisitDetailsResponse>();
        var submitted = await (await ahmed.PostAsync(Url(setup.VisitId, "/submit"), null)).ReadAsync<VisitDetailsResponse>();

        Assert.Equal(HttpStatusCode.Conflict, (await Check(ahmed, setup.VisitId, setup.ProductIds[0], "OutOfStock", "changed")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ahmed.PostAsJsonAsync(Url(setup.VisitId, "/issues"), new { category = "Other", description = "After" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ahmed.DeleteAsync(Url(setup.VisitId, $"/issues/{withIssue.Issues[0].Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ahmed.PutAsJsonAsync(Url(setup.VisitId, "/notes"), new { notes = "After" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ahmed.PostAsync(Url(setup.VisitId, "/submit"), null)).StatusCode);

        var after = await ahmed.GetFromJsonAsync<VisitDetailsResponse>(Url(setup.VisitId), Json.Options);
        Json.AssertSame(submitted, after);
    }

    [Fact]
    public async Task Two_simultaneous_submits_produce_exactly_one_success()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var tab1 = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);
        var tab2 = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);
        await tab1.PostAsync(Url(setup.VisitId, "/start"), null);
        foreach (var p in setup.ProductIds)
            await Check(tab1, setup.VisitId, p, "Available");

        var results = await Task.WhenAll(
            tab1.PostAsync(Url(setup.VisitId, "/submit"), null),
            tab2.PostAsync(Url(setup.VisitId, "/submit"), null));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task List_rejects_an_employeeId_parameter_by_simply_ignoring_it()
    {
        // There is no employeeId filter on /api/my/visits; trying to pass someone else's id changes nothing.
        var arrange = await Arrange.AsManagerAsync(factory);
        var ahmedsVisit = await arrange.VisitAsync();
        var sara = await arrange.EmployeeAsync("Sara");
        var asSara = await factory.LoggedInAsync(sara.Email, Arrange.EmployeePassword);

        var list = await asSara.GetFromJsonAsync<Paged<VisitSummaryResponse>>(
            $"/api/my/visits?employeeId={ahmedsVisit.EmployeeId}", Json.Options);

        Assert.Equal(0, list!.TotalCount);
    }

    private static async Task<string?> TitleOf(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("title").GetString();
    }

    private static async Task<List<string>> DetailsOf(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("details").EnumerateArray().Select(e => e.GetString()!).ToList();
    }
}
