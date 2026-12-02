namespace Vms.Privacy.Data;

/// <summary>Steps of a request (PRV-02).</summary>
public sealed class DataRequestStep
{
    public Guid Id { get; set; }

    public Guid DataRequestId { get; set; }

    public required string StepCode { get; set; }

    public required string State { get; set; }

    public DateTime? DoneAt { get; set; }

    public Guid? ByUserId { get; set; }

    public string? ResultCode { get; set; }
}
