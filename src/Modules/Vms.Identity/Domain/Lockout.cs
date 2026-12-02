namespace Vms.Identity.Domain;

/// <summary>After five wrong tries the wait is one minute, then doubles up to one hour.</summary>
public static class Lockout
{
    public const int Free = 5;

    public static TimeSpan? WaitAfter(int failures) =>
        failures < Free ? null : TimeSpan.FromMinutes(Math.Min(60, Math.Pow(2, Math.Min(10, failures - Free))));
}
