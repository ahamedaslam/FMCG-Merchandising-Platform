using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FieldOps.Api.Data;
using FieldOps.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FieldOps.IntegrationTests;

[Collection(ApiCollection.Name)]
public class VisitAssignmentTests(ApiFactory factory)
{
    // ── Assign (step 4 of the ABC scenario) ──

    [Fact]
    public async Task Manager_assigns_Ahmed_to_ABC_Supermarket_with_three_products()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var storeId = await arrange.StoreAsync("ABC Supermarket " + Json.Unique());
        var ahmed = await arrange.EmployeeAsync("Ahmed Al-Harbi");
        var products = await arrange.ProductsAsync(3);

        var response = await arrange.CreateVisitAsync(storeId, ahmed.Id, arrange.Today, products);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var visit = await response.ReadAsync<VisitDetailsResponse>();
        Assert.Equal($"/api/visits/{visit.Id}", response.Headers.Location?.AbsolutePath);
        Assert.Equal("Assigned", visit.Status);
        Assert.Equal("Pending", visit.State);
        Assert.Equal(arrange.Today, visit.PlannedDate);
        Assert.Equal("Ahmed Al-Harbi", visit.Employee.FullName);
        Assert.Equal(storeId, visit.Store.Id);
        Assert.Equal("Test Manager", visit.CreatedBy.FullName);
        Assert.Equal("Check beverage aisle and snack end-cap.", visit.Instructions);
        Assert.Equal(products.Order(), visit.ProductChecks.Select(c => c.ProductId).Order());
        Assert.All(visit.ProductChecks, c => { Assert.Null(c.StockStatus); Assert.Null(c.CheckedAt); });
        Assert.Null(visit.StartedAt);
        Assert.Null(visit.Cancellation);

        // Persisted: visit + 3 check rows.
        await factory.WithDbAsync(async db =>
            Assert.Equal(3, await db.VisitProductChecks.CountAsync(c => c.VisitId == visit.Id)));
    }

    [Fact]
    public async Task Duplicate_product_ids_are_merged()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var storeId = await arrange.StoreAsync();
        var ahmed = await arrange.EmployeeAsync();
        var products = await arrange.ProductsAsync(2);

        var response = await arrange.CreateVisitAsync(storeId, ahmed.Id, arrange.Today, [products[0], products[0], products[1]]);

        Assert.Equal(2, (await response.ReadAsync<VisitDetailsResponse>()).ProductChecks.Count);
    }

    [Fact]
    public async Task Missing_fields_are_400_with_field_errors()
    {
        var arrange = await Arrange.AsManagerAsync(factory);

        var response = await arrange.Manager.PostAsJsonAsync("/api/visits", new { productIds = Array.Empty<int>() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ValidationErrorsAsync();
        Assert.Contains("StoreId", errors.Keys);
        Assert.Contains("EmployeeId", errors.Keys);
        Assert.Contains("PlannedDate", errors.Keys);
        Assert.Contains("ProductIds", errors.Keys);
    }

    [Fact]
    public async Task Past_date_is_rejected_today_is_allowed()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var storeId = await arrange.StoreAsync();
        var ahmed = await arrange.EmployeeAsync();
        var products = await arrange.ProductsAsync(1);

        var yesterday = await arrange.CreateVisitAsync(storeId, ahmed.Id, arrange.Today.AddDays(-1), products);
        var today = await arrange.CreateVisitAsync(storeId, ahmed.Id, arrange.Today, products);

        Assert.Equal(HttpStatusCode.BadRequest, yesterday.StatusCode);
        Assert.Equal(HttpStatusCode.Created, today.StatusCode);
    }

    [Fact]
    public async Task Inactive_or_unknown_store_is_rejected()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var storeId = await arrange.StoreAsync();
        var ahmed = await arrange.EmployeeAsync();
        var products = await arrange.ProductsAsync(1);
        await arrange.Manager.PostAsync($"/api/stores/{storeId}/deactivate", null);

        var inactive = await arrange.CreateVisitAsync(storeId, ahmed.Id, arrange.Today, products);
        var unknown = await arrange.CreateVisitAsync(999999, ahmed.Id, arrange.Today, products);

        Assert.Equal(HttpStatusCode.BadRequest, inactive.StatusCode);
        Assert.Contains("inactive", await DetailAsync(inactive));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
    }

    [Fact]
    public async Task Inactive_employee_unknown_employee_or_a_manager_is_rejected()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var storeId = await arrange.StoreAsync();
        var products = await arrange.ProductsAsync(1);
        var sara = await arrange.EmployeeAsync("Sara");
        await arrange.Manager.PostAsync($"/api/employees/{sara.Id}/deactivate", null);
        Guid managerId = default;
        await factory.WithDbAsync(async db =>
            managerId = await db.Users.Where(u => u.Email == ApiFactory.ManagerEmail).Select(u => u.Id).SingleAsync());

        Assert.Equal(HttpStatusCode.BadRequest, (await arrange.CreateVisitAsync(storeId, sara.Id, arrange.Today, products)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await arrange.CreateVisitAsync(storeId, Guid.NewGuid(), arrange.Today, products)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await arrange.CreateVisitAsync(storeId, managerId, arrange.Today, products)).StatusCode);
    }

    [Fact]
    public async Task Inactive_or_unknown_products_are_rejected_with_details()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var storeId = await arrange.StoreAsync();
        var ahmed = await arrange.EmployeeAsync();
        var products = await arrange.ProductsAsync(2);
        await arrange.Manager.PostAsync($"/api/products/{products[1]}/deactivate", null);

        var inactive = await arrange.CreateVisitAsync(storeId, ahmed.Id, arrange.Today, products);
        var unknown = await arrange.CreateVisitAsync(storeId, ahmed.Id, arrange.Today, [products[0], 999999]);

        Assert.Equal(HttpStatusCode.BadRequest, inactive.StatusCode);
        Assert.Single(await DetailsListAsync(inactive));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Contains("999999", Assert.Single(await DetailsListAsync(unknown)));
    }

    [Fact]
    public async Task Same_employee_store_and_day_is_409_until_the_first_is_cancelled()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();

        var duplicate = await arrange.CreateVisitAsync(setup.StoreId, setup.EmployeeId, arrange.Today, setup.ProductIds);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        await arrange.Manager.PostAsJsonAsync($"/api/visits/{setup.VisitId}/cancel", new { reason = "Wrong products" });

        var again = await arrange.CreateVisitAsync(setup.StoreId, setup.EmployeeId, arrange.Today, setup.ProductIds);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    // ── Read ──

    [Fact]
    public async Task Unknown_visit_is_404()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        Assert.Equal(HttpStatusCode.NotFound, (await arrange.Manager.GetAsync("/api/visits/999999")).StatusCode);
    }

    [Fact]
    public async Task List_filters_by_employee_store_date_and_state()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var storeA = await arrange.StoreAsync();
        var storeB = await arrange.StoreAsync();
        var ahmed = await arrange.EmployeeAsync("Ahmed");
        var products = await arrange.ProductsAsync(1);
        var today = arrange.Today;

        var pending = await IdOf(arrange.CreateVisitAsync(storeA, ahmed.Id, today.AddDays(1), products));
        var started = await IdOf(arrange.CreateVisitAsync(storeB, ahmed.Id, today, products));
        var submitted = await IdOf(arrange.CreateVisitAsync(storeA, ahmed.Id, today, products));
        var overdue = await arrange.PastVisitInDbAsync(storeB, ahmed.Id, products[0], daysAgo: 2);
        var cancelled = await IdOf(arrange.CreateVisitAsync(storeA, ahmed.Id, today.AddDays(3), products));
        await arrange.StartAsync(started);
        await arrange.SubmitAsync(submitted);
        await arrange.Manager.PostAsJsonAsync($"/api/visits/{cancelled}/cancel", new { reason = "Store closed" });

        async Task<List<VisitSummaryResponse>> List(string q) =>
            (await arrange.Manager.GetFromJsonAsync<Paged<VisitSummaryResponse>>($"/api/visits?employeeId={ahmed.Id}&{q}", Json.Options))!.Items;

        var all = await List("");
        Assert.Equal(5, all.Count);
        Assert.Equal(all.OrderByDescending(v => v.PlannedDate).ThenByDescending(v => v.Id).Select(v => v.Id), all.Select(v => v.Id));

        // Each visit lands in exactly one state bucket.
        Assert.Equal([pending], (await List("state=Pending")).Select(v => v.Id));
        Assert.Equal([started], (await List("state=InProgress")).Select(v => v.Id));
        Assert.Equal([overdue], (await List("state=Overdue")).Select(v => v.Id));
        Assert.Equal([submitted], (await List("state=Submitted")).Select(v => v.Id));
        Assert.Equal([cancelled], (await List("state=Cancelled")).Select(v => v.Id));
        Assert.Equal("Overdue", all.Single(v => v.Id == overdue).State);
        Assert.Equal("Assigned", all.Single(v => v.Id == overdue).Status); // stored status is unchanged

        Assert.Equal(new[] { submitted, pending, cancelled }.Order(), (await List($"storeId={storeA}")).Select(v => v.Id).Order());
        Assert.Equal(new[] { submitted, started }.Order(), (await List($"from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}")).Select(v => v.Id).Order());

        var submittedRow = all.Single(v => v.Id == submitted);
        Assert.Equal(1, submittedRow.ProductCount);
        Assert.Equal(1, submittedRow.CheckedProductCount);
    }

    [Fact]
    public async Task From_after_To_is_400()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var response = await arrange.Manager.GetAsync("/api/visits?from=2026-10-20&to=2026-10-10");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Needs_reassignment_lists_open_visits_of_deactivated_employees_and_stores()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var leaving = await arrange.VisitAsync();
        var closing = await arrange.VisitAsync();
        var healthy = await arrange.VisitAsync();
        await arrange.Manager.PostAsync($"/api/employees/{leaving.EmployeeId}/deactivate", null);
        await arrange.Manager.PostAsync($"/api/stores/{closing.StoreId}/deactivate", null);

        var page = await arrange.Manager.GetFromJsonAsync<Paged<VisitSummaryResponse>>(
            "/api/visits?needsReassignment=true&pageSize=100", Json.Options);

        var ids = page!.Items.Select(v => v.Id).ToList();
        Assert.Contains(leaving.VisitId, ids);
        Assert.Contains(closing.VisitId, ids);
        Assert.DoesNotContain(healthy.VisitId, ids);
        Assert.False(page.Items.Single(v => v.Id == leaving.VisitId).EmployeeIsActive);
    }

    // ── Reschedule ──

    [Fact]
    public async Task Reschedule_moves_an_Assigned_visit()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var newDate = arrange.Today.AddDays(2);

        var response = await arrange.Manager.PostAsJsonAsync($"/api/visits/{setup.VisitId}/reschedule", new { plannedDate = newDate });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(newDate, (await response.ReadAsync<VisitDetailsResponse>()).PlannedDate);
    }

    [Fact]
    public async Task Reschedule_into_the_past_is_400()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();

        var response = await arrange.Manager.PostAsJsonAsync($"/api/visits/{setup.VisitId}/reschedule",
            new { plannedDate = arrange.Today.AddDays(-1) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Rescheduling_an_overdue_visit_brings_it_back_to_Pending()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var storeId = await arrange.StoreAsync();
        var ahmed = await arrange.EmployeeAsync();
        var products = await arrange.ProductsAsync(1);
        var overdue = await arrange.PastVisitInDbAsync(storeId, ahmed.Id, products[0], daysAgo: 3);

        var response = await arrange.Manager.PostAsJsonAsync($"/api/visits/{overdue}/reschedule", new { plannedDate = arrange.Today });

        Assert.Equal("Pending", (await response.ReadAsync<VisitDetailsResponse>()).State);
    }

    [Fact]
    public async Task Reschedule_or_reassign_after_the_employee_started_is_409()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var sara = await arrange.EmployeeAsync("Sara");
        await arrange.StartAsync(setup.VisitId);

        var reschedule = await arrange.Manager.PostAsJsonAsync($"/api/visits/{setup.VisitId}/reschedule",
            new { plannedDate = arrange.Today.AddDays(1) });
        var reassign = await arrange.Manager.PostAsJsonAsync($"/api/visits/{setup.VisitId}/reassign",
            new { employeeId = sara.Id });

        Assert.Equal(HttpStatusCode.Conflict, reschedule.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, reassign.StatusCode);
    }

    [Fact]
    public async Task Reschedule_onto_a_day_that_already_has_the_same_visit_is_409()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync(arrange.Today);
        var tomorrow = await IdOf(arrange.CreateVisitAsync(setup.StoreId, setup.EmployeeId, arrange.Today.AddDays(1), setup.ProductIds));

        var response = await arrange.Manager.PostAsJsonAsync($"/api/visits/{tomorrow}/reschedule", new { plannedDate = arrange.Today });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ── Reassign ──

    [Fact]
    public async Task Reassign_gives_the_visit_to_another_active_employee()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var sara = await arrange.EmployeeAsync("Sara Al-Qahtani");

        var response = await arrange.Manager.PostAsJsonAsync($"/api/visits/{setup.VisitId}/reassign", new { employeeId = sara.Id });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Sara Al-Qahtani", (await response.ReadAsync<VisitDetailsResponse>()).Employee.FullName);
    }

    [Fact]
    public async Task Reassign_to_an_inactive_employee_is_400_and_changes_nothing()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var sara = await arrange.EmployeeAsync("Sara");
        await arrange.Manager.PostAsync($"/api/employees/{sara.Id}/deactivate", null);

        var response = await arrange.Manager.PostAsJsonAsync($"/api/visits/{setup.VisitId}/reassign", new { employeeId = sara.Id });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var visit = await arrange.Manager.GetFromJsonAsync<VisitDetailsResponse>($"/api/visits/{setup.VisitId}", Json.Options);
        Assert.Equal(setup.EmployeeId, visit!.Employee.Id);
    }

    // ── Cancel ──

    [Fact]
    public async Task Cancel_records_reason_time_and_who_and_keeps_the_visit()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();

        var response = await arrange.Manager.PostAsJsonAsync($"/api/visits/{setup.VisitId}/cancel",
            new { reason = "  Store closed for inventory  " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var visit = await response.ReadAsync<VisitDetailsResponse>();
        Assert.Equal("Cancelled", visit.Status);
        Assert.Equal("Store closed for inventory", visit.Cancellation!.Reason);
        Assert.Equal("Test Manager", visit.Cancellation.CancelledBy.FullName);
        Assert.Equal(factory.Clock.GetUtcNow(), visit.Cancellation.CancelledAt);
    }

    [Fact]
    public async Task Cancel_works_while_In_Progress()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        await arrange.StartAsync(setup.VisitId);

        var response = await arrange.Manager.PostAsJsonAsync($"/api/visits/{setup.VisitId}/cancel", new { reason = "Employee unwell" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_needs_a_reason_and_is_409_once_Submitted_or_Cancelled()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var submitted = await arrange.VisitAsync();
        var cancelled = await arrange.VisitAsync();
        await arrange.SubmitAsync(submitted.VisitId);
        await arrange.Manager.PostAsJsonAsync($"/api/visits/{cancelled.VisitId}/cancel", new { reason = "First time" });

        var noReason = await arrange.Manager.PostAsJsonAsync($"/api/visits/{cancelled.VisitId}/cancel", new { reason = " " });
        var ofSubmitted = await arrange.Manager.PostAsJsonAsync($"/api/visits/{submitted.VisitId}/cancel", new { reason = "Too late" });
        var twice = await arrange.Manager.PostAsJsonAsync($"/api/visits/{cancelled.VisitId}/cancel", new { reason = "Again" });

        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, ofSubmitted.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
    }

    // ── Concurrency ──

    [Fact]
    public async Task A_stale_write_is_rejected_by_the_xmin_concurrency_check()
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();

        // Context A reads the visit...
        using var scopeA = factory.Services.CreateScope();
        var dbA = scopeA.ServiceProvider.GetRequiredService<AppDbContext>();
        var staleCopy = await dbA.Visits.SingleAsync(v => v.Id == setup.VisitId);

        // ...meanwhile the visit changes through the API...
        await arrange.Manager.PostAsJsonAsync($"/api/visits/{setup.VisitId}/reschedule", new { plannedDate = arrange.Today.AddDays(1) });

        // ...so A's write, based on the old row version, must fail rather than overwrite.
        staleCopy.Reschedule(arrange.Today.AddDays(5), arrange.Today);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbA.SaveChangesAsync());
    }

    // ── Authorization ──

    [Theory]
    [InlineData("GET", "/api/visits")]
    [InlineData("GET", "/api/visits/{id}")]
    [InlineData("POST", "/api/visits")]
    [InlineData("POST", "/api/visits/{id}/reschedule")]
    [InlineData("POST", "/api/visits/{id}/reassign")]
    [InlineData("POST", "/api/visits/{id}/cancel")]
    public async Task Employee_gets_403_even_for_their_own_visit_and_anonymous_gets_401(string method, string url)
    {
        var arrange = await Arrange.AsManagerAsync(factory);
        var setup = await arrange.VisitAsync();
        var asAhmed = await factory.LoggedInAsync(setup.EmployeeEmail, Arrange.EmployeePassword);
        var target = url.Replace("{id}", setup.VisitId.ToString());

        HttpRequestMessage Request() => new(new HttpMethod(method), target)
        {
            Content = method is "GET" ? null : JsonContent.Create(new
            {
                reason = "x", plannedDate = arrange.Today.AddDays(1), employeeId = setup.EmployeeId,
                storeId = setup.StoreId, productIds = setup.ProductIds
            })
        };

        Assert.Equal(HttpStatusCode.Forbidden, (await asAhmed.SendAsync(Request())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateApiClient().SendAsync(Request())).StatusCode);

        var visit = await arrange.Manager.GetFromJsonAsync<VisitDetailsResponse>($"/api/visits/{setup.VisitId}", Json.Options);
        Assert.Equal("Assigned", visit!.Status);
        Assert.Equal(arrange.Today, visit.PlannedDate);
    }

    // ── Helpers ──

    private static async Task<int> IdOf(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadAsync<VisitDetailsResponse>()).Id;
    }

    private static async Task<string> DetailAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("detail").GetString()!;
    }

    private static async Task<List<string>> DetailsListAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("details").EnumerateArray().Select(e => e.GetString()!).ToList();
    }
}
