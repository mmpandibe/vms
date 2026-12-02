namespace Vms.Contracts;

public interface IWorkCalendar
{
    /// <summary>The time this many working days later, at the same time of day.</summary>
    DateTime AddWorkingDays(DateTime utc, int days);

    /// <summary>The day in the place of work.</summary>
    DateOnly DayOf(DateTime utc);

    /// <summary>The last moment of this day in the place of work.</summary>
    DateTime EndOf(DateOnly day);

    bool IsWorkingDay(DateOnly day);
}
