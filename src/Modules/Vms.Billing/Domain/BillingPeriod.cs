namespace Vms.Billing.Domain;

public static class BillingPeriod
{
    /// <summary>The month or half month of this day.</summary>
    public static (DateOnly From, DateOnly To) Of(string cycle, DateOnly day)
    {
        var first = new DateOnly(day.Year, day.Month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        return cycle != "HALFMONTH" ? (first, last) : day.Day <= 15 ? (first, first.AddDays(14)) : (first.AddDays(15), last);
    }

    /// <summary>Days of a payment term such as NET30.</summary>
    public static int Days(string? term) => term?.StartsWith("NET", StringComparison.Ordinal) == true && int.TryParse(term.AsSpan(3), System.Globalization.CultureInfo.InvariantCulture, out var days) ? days : 30;
}
