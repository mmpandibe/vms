namespace Vms.Support.Data;

/// <summary>An email report that was sent, so that it is sent once.</summary>
public sealed class ReportRun
{
    public required string Code { get; set; }

    public DateOnly Day { get; set; }

    public DateTime RanAt { get; set; }
}
