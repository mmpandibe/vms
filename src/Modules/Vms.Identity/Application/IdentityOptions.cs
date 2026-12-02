namespace Vms.Identity.Application;

public sealed class IdentitySettings
{
    /// <summary>Address of the web app, used in emails.</summary>
    public string WebAddress { get; set; } = "http://localhost:4200";

    public int IdleMinutes { get; set; } = 30;

    public int SessionHours { get; set; } = 12;

    public int RecentMinutes { get; set; } = 10;

    public int AuthRequestsPerMinute { get; set; } = 30;
}
