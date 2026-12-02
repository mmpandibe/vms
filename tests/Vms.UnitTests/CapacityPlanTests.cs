using Vms.Work.Domain;
using Xunit;

namespace Vms.UnitTests;

public sealed class CapacityPlanTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);

    [Theory]
    [InlineData(10, false, "0:10")]
    [InlineData(35, false, "0:30,2:5")]
    [InlineData(51, false, null)]
    [InlineData(51, true, "0:30,2:21")]
    public void A_job_is_spread_over_the_free_days(int units, bool over, string? plan)
    {
        DayLoad[] days = [new(Monday, 30), new(Monday.AddDays(1), 0), new(Monday.AddDays(2), 20)];
        var found = CapacityPlan.For(units, days, over);
        Assert.Equal(plan, found is null ? null : string.Join(',', found.Select(p => $"{p.Day.DayNumber - Monday.DayNumber}:{p.Units:0}")));
    }

    [Fact]
    public void Nothing_fits_without_days() => Assert.Null(CapacityPlan.For(1, [], true));

    [Fact]
    public void Over_capacity_is_booked_on_the_last_day() => Assert.Equal((Monday, 5m), Assert.Single(CapacityPlan.For(5, [new(Monday, 0)], true)!));

    [Fact]
    public void A_round_robin_goes_on_behind_the_last_one()
    {
        Guid[] v = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Assert.Equal([v[1], v[2], v[0]], CapacityPlan.Turn(v, v[0]));
        Assert.Equal(v, CapacityPlan.Turn(v, v[2]));
        Assert.Equal(v, CapacityPlan.Turn(v, null));
        Assert.Equal(v, CapacityPlan.Turn(v, Guid.NewGuid()));
    }
}
