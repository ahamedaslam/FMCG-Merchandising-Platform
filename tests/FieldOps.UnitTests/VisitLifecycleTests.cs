using FieldOps.Domain;
using FieldOps.Domain.Entities;

namespace FieldOps.UnitTests;

/// <summary>
/// Visit state machine and execution rules (BR-2, BR-4, BR-5, BR-7 to BR-11).
/// Pure C#: no database, runs in milliseconds.
/// </summary>
public class VisitLifecycleTests
{
    private static readonly DateOnly Today = new(2026, 10, 12);
    private static readonly DateTimeOffset Now = new(2026, 10, 12, 6, 0, 0, TimeSpan.Zero); // 09:00 Riyadh
    private static readonly Guid Manager = Guid.NewGuid();
    private static readonly Guid Ahmed = Guid.NewGuid();

    private static Visit NewVisit(DateOnly? planned = null, params int[] productIds) =>
        Visit.Create(storeId: 1, Ahmed, planned ?? Today, "Check beverage aisle",
            productIds.Length == 0 ? [1, 2, 3] : productIds, Manager, Today);

    private static Visit StartedVisit()
    {
        var visit = NewVisit();
        visit.Start(Today, Now);
        return visit;
    }

    // ── Creation ──

    [Fact]
    public void Create_sets_Assigned_with_one_empty_check_per_product()
    {
        var visit = NewVisit();

        Assert.Equal(VisitStatus.Assigned, visit.Status);
        Assert.Equal([1, 2, 3], visit.ProductChecks.Select(c => c.ProductId));
        Assert.All(visit.ProductChecks, c => Assert.False(c.IsChecked));
    }

    [Fact]
    public void Create_removes_duplicate_products()
    {
        var visit = NewVisit(null, 1, 1, 2);
        Assert.Equal(2, visit.ProductChecks.Count);
    }

    [Fact]
    public void Create_requires_at_least_one_product()
    {
        Assert.Throws<BusinessRuleException>(() =>
            Visit.Create(1, Ahmed, Today, null, [], Manager, Today));
    }

    [Fact]
    public void Create_rejects_a_past_date_but_allows_today()
    {
        Assert.Throws<BusinessRuleException>(() => NewVisit(Today.AddDays(-1)));
        Assert.Equal(Today, NewVisit(Today).PlannedDate);
    }

    // ── Start ──

    [Fact]
    public void Start_moves_to_InProgress_and_records_time()
    {
        var visit = StartedVisit();

        Assert.Equal(VisitStatus.InProgress, visit.Status);
        Assert.Equal(Now, visit.StartedAt);
    }

    [Fact]
    public void Start_before_planned_date_is_rejected()
    {
        var visit = NewVisit(Today.AddDays(1));
        Assert.Throws<BusinessRuleException>(() => visit.Start(Today, Now));
    }

    [Fact]
    public void Start_after_planned_date_is_allowed()
    {
        var visit = NewVisit(Today);
        visit.Start(Today.AddDays(2), Now.AddDays(2));
        Assert.Equal(VisitStatus.InProgress, visit.Status);
    }

    [Fact]
    public void Start_twice_is_a_state_conflict()
    {
        var visit = StartedVisit();
        Assert.Throws<InvalidVisitStateException>(() => visit.Start(Today, Now));
    }

    // ── Recording ──

    [Fact]
    public void RecordCheck_before_start_is_a_state_conflict()
    {
        var visit = NewVisit();
        Assert.Throws<InvalidVisitStateException>(() =>
            visit.RecordCheck(1, StockStatus.Available, null, Now));
    }

    [Fact]
    public void RecordCheck_for_a_product_not_on_the_visit_is_rejected()
    {
        var visit = StartedVisit();
        Assert.Throws<BusinessRuleException>(() =>
            visit.RecordCheck(99, StockStatus.Available, null, Now));
    }

    [Fact]
    public void RecordCheck_can_be_changed_while_in_progress()
    {
        var visit = StartedVisit();
        visit.RecordCheck(1, StockStatus.Available, null, Now);
        visit.RecordCheck(1, StockStatus.LowStock, "Two units left", Now.AddMinutes(5));

        var check = visit.ProductChecks.Single(c => c.ProductId == 1);
        Assert.Equal(StockStatus.LowStock, check.StockStatus);
        Assert.Equal("Two units left", check.Note);
        Assert.Equal(Now.AddMinutes(5), check.CheckedAt);
    }

    [Fact]
    public void AddIssue_requires_a_description_and_a_product_on_the_visit()
    {
        var visit = StartedVisit();
        Assert.Throws<BusinessRuleException>(() => visit.AddIssue(IssueCategory.Other, null, "  ", Now));
        Assert.Throws<BusinessRuleException>(() => visit.AddIssue(IssueCategory.PricingLabel, 99, "Wrong price", Now));

        visit.AddIssue(IssueCategory.PricingLabel, 2, "Shelf label shows old price", Now);
        Assert.Single(visit.Issues);
    }

    // ── Submit ──

    [Fact]
    public void Submit_ABC_scenario_two_available_one_out_of_stock_with_note()
    {
        var visit = StartedVisit();
        visit.RecordCheck(1, StockStatus.Available, null, Now);
        visit.RecordCheck(2, StockStatus.Available, null, Now);
        visit.RecordCheck(3, StockStatus.OutOfStock, "Shelf empty; storeroom also empty", Now);
        visit.SetEmployeeNotes("Store manager will reorder", Now);

        visit.Submit(Now.AddMinutes(20));

        Assert.Equal(VisitStatus.Submitted, visit.Status);
        Assert.Equal(Now.AddMinutes(20), visit.SubmittedAt);
    }

    [Fact]
    public void Submit_with_unchecked_products_lists_each_problem()
    {
        var visit = StartedVisit();
        visit.RecordCheck(1, StockStatus.Available, null, Now);

        var ex = Assert.Throws<BusinessRuleException>(() => visit.Submit(Now));

        Assert.Equal(2, ex.Details.Count);
        Assert.Equal(VisitStatus.InProgress, visit.Status);
    }

    [Theory]
    [InlineData(StockStatus.OutOfStock)]
    [InlineData(StockStatus.LowStock)]
    public void Submit_requires_a_note_for_stock_problems(StockStatus problem)
    {
        var visit = StartedVisit();
        visit.RecordCheck(1, StockStatus.Available, null, Now);
        visit.RecordCheck(2, StockStatus.Available, null, Now);
        visit.RecordCheck(3, problem, "   ", Now);

        var ex = Assert.Throws<BusinessRuleException>(() => visit.Submit(Now));
        Assert.Single(ex.Details);
    }

    [Fact]
    public void Submitted_visit_is_locked()
    {
        var visit = StartedVisit();
        foreach (var id in new[] { 1, 2, 3 })
            visit.RecordCheck(id, StockStatus.Available, null, Now);
        visit.Submit(Now);

        Assert.Throws<InvalidVisitStateException>(() => visit.Submit(Now));
        Assert.Throws<InvalidVisitStateException>(() => visit.RecordCheck(1, StockStatus.OutOfStock, "x", Now));
        Assert.Throws<InvalidVisitStateException>(() => visit.AddIssue(IssueCategory.Other, null, "x", Now));
        Assert.Throws<InvalidVisitStateException>(() => visit.SetEmployeeNotes("x", Now));
        Assert.Throws<InvalidVisitStateException>(() => visit.Cancel("x", Manager, Now));
    }

    // ── Manager changes ──

    [Fact]
    public void Reschedule_and_reassign_only_while_Assigned()
    {
        var visit = NewVisit(Today.AddDays(1));
        visit.Reschedule(Today.AddDays(3), Today);
        var sara = Guid.NewGuid();
        visit.Reassign(sara);

        Assert.Equal(Today.AddDays(3), visit.PlannedDate);
        Assert.Equal(sara, visit.EmployeeId);

        var started = StartedVisit();
        Assert.Throws<InvalidVisitStateException>(() => started.Reschedule(Today.AddDays(1), Today));
        Assert.Throws<InvalidVisitStateException>(() => started.Reassign(sara));
    }

    [Fact]
    public void Reschedule_into_the_past_is_rejected()
    {
        var visit = NewVisit(Today.AddDays(1));
        Assert.Throws<BusinessRuleException>(() => visit.Reschedule(Today.AddDays(-1), Today));
    }

    [Fact]
    public void Cancel_needs_a_reason_and_works_from_Assigned_or_InProgress()
    {
        var assigned = NewVisit();
        Assert.Throws<BusinessRuleException>(() => assigned.Cancel(" ", Manager, Now));
        assigned.Cancel("Store closed for inventory", Manager, Now);
        Assert.Equal(VisitStatus.Cancelled, assigned.Status);
        Assert.Equal(Manager, assigned.CancelledById);

        var started = StartedVisit();
        started.Cancel("Employee called in sick", Manager, Now);
        Assert.Equal(VisitStatus.Cancelled, started.Status);

        Assert.Throws<InvalidVisitStateException>(() => started.Start(Today, Now));
    }

    // ── Overdue (derived) ──

    [Fact]
    public void Overdue_only_for_open_visits_whose_date_has_passed()
    {
        var visit = NewVisit(Today);
        Assert.False(visit.IsOverdue(Today));
        Assert.True(visit.IsOverdue(Today.AddDays(1)));

        visit.Cancel("No longer needed", Manager, Now);
        Assert.False(visit.IsOverdue(Today.AddDays(1)));
    }
}
