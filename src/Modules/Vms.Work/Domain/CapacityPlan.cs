namespace Vms.Work.Domain;

public sealed record DayLoad(DateOnly Day, decimal Free);

/// <summary>Spreads a job over the free days, the earliest first.</summary>
public static class CapacityPlan
{
    /// <summary>The units for each day, or null when the job does not fit and may not go over.</summary>
    public static IReadOnlyList<(DateOnly Day, decimal Units)>? For(decimal units, IReadOnlyList<DayLoad> days, bool over)
    {
        ArgumentNullException.ThrowIfNull(days);
        var plan = new List<(DateOnly Day, decimal Units)>();
        var left = units;
        foreach (var day in days)
        {
            var part = Math.Min(left, Math.Max(0, day.Free));
            if (part > 0)
            {
                plan.Add((day.Day, part));
                left -= part;
            }
        }

        if (left == 0)
        {
            return plan;
        }

        if (!over || days.Count == 0)
        {
            return null;
        }

        // What does not fit is booked on the last day, so that later jobs see it.
        var last = days[^1].Day;
        var at = plan.FindIndex(p => p.Day == last);
        if (at < 0)
        {
            plan.Add((last, left));
        }
        else
        {
            plan[at] = (last, plan[at].Units + left);
        }

        return plan;
    }

    /// <summary>The order of a round robin: it goes on behind the last one.</summary>
    public static IReadOnlyList<Guid> Turn(IReadOnlyList<Guid> vendors, Guid? last)
    {
        ArgumentNullException.ThrowIfNull(vendors);
        var at = 0;
        for (var i = 0; i < vendors.Count; i++)
        {
            if (vendors[i] == last)
            {
                at = i + 1;
            }
        }

        return [.. vendors.Skip(at), .. vendors.Take(at)];
    }
}
