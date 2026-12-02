namespace Vms.Audit.Data;

/// <summary>Daily check of the chain.</summary>
public sealed class ChainCheck
{
    public Guid Id { get; set; }

    public long FromEntryNo { get; set; }

    public long ToEntryNo { get; set; }

    public bool IsIntact { get; set; }

    public DateTime CheckedAt { get; set; }
}
