namespace Vms.Security.Data;

/// <summary>Next number for APP-, JOB-, FBK-, INV- and other keys.</summary>
public sealed class KeyCounter
{
    public required string Prefix { get; set; }

    public int NextNumber { get; set; }
}
