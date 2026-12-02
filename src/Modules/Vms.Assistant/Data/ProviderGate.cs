namespace Vms.Assistant.Data;

/// <summary>The recorded checks before a real AI provider may be used for a purpose.</summary>
public sealed class ProviderGate
{
    public Guid Id { get; set; }

    public required string PurposeCode { get; set; }

    public required string ProviderCode { get; set; }

    public required string ChecklistJson { get; set; }

    public Guid? ApprovedByUserId { get; set; }

    public DateTime? ApprovedAt { get; set; }

    public bool IsEnabled { get; set; }
}
