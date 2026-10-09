using FieldOps.Domain;

namespace FieldOps.UnitTests;

/// <summary>The one classification rule behind lists, filters and the dashboard.</summary>
public class VisitStateTests
{
    private static readonly DateOnly Today = new(2026, 10, 12);

    [Theory]
    [InlineData(VisitStatus.Assigned, 0, VisitState.Pending)]
    [InlineData(VisitStatus.Assigned, 3, VisitState.Pending)]
    [InlineData(VisitStatus.Assigned, -1, VisitState.Overdue)]
    [InlineData(VisitStatus.InProgress, 0, VisitState.InProgress)]
    [InlineData(VisitStatus.InProgress, -1, VisitState.Overdue)]
    [InlineData(VisitStatus.Submitted, -10, VisitState.Submitted)]
    [InlineData(VisitStatus.Submitted, 0, VisitState.Submitted)]
    [InlineData(VisitStatus.Cancelled, -10, VisitState.Cancelled)]
    [InlineData(VisitStatus.Cancelled, 5, VisitState.Cancelled)]
    public void Classify(VisitStatus status, int daysFromToday, VisitState expected)
    {
        Assert.Equal(expected, VisitStates.Classify(status, Today.AddDays(daysFromToday), Today));
    }

    [Fact]
    public void Every_status_and_date_combination_maps_to_exactly_one_state()
    {
        foreach (var status in Enum.GetValues<VisitStatus>())
        foreach (var offset in new[] { -30, -1, 0, 1, 30 })
            Assert.True(Enum.IsDefined(VisitStates.Classify(status, Today.AddDays(offset), Today)));
    }
}
