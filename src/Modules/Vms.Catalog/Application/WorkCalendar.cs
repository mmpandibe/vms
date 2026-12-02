using System.Globalization;
using Microsoft.Extensions.Configuration;
using Vms.Contracts;

namespace Vms.Catalog.Application;

/// <summary>Monday to Friday in India, without the holidays of the settings (GEN-08). The Technology Admin adds more under Lists.</summary>
internal sealed class WorkCalendar(IConfiguration configuration, CatalogCache cache) : IWorkCalendar
{
    private readonly TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(configuration["WorkCalendar:TimeZone"] ?? "Asia/Kolkata");
    private readonly HashSet<DateOnly> holidays = [.. configuration.GetSection("WorkCalendar:Holidays").GetChildren().Select(c => DateOnly.Parse(c.Value!, CultureInfo.InvariantCulture))];

    public DateTime AddWorkingDays(DateTime utc, int days)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
        while (days > 0)
        {
            local = local.AddDays(1);
            if (IsWorkingDay(DateOnly.FromDateTime(local)))
            {
                days--;
            }
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    public DateOnly DayOf(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone));

    public DateTime EndOf(DateOnly day) => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(new TimeOnly(23, 59, 59)), zone);

    public bool IsWorkingDay(DateOnly day) => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.Contains(day) && !cache.Holidays.Contains(day);
}
