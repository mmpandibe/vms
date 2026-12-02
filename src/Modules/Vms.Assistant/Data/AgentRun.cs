namespace Vms.Assistant.Data;

/// <summary>One call of an AI agent: what kind of data was sent and what came of it, without any content.</summary>
public sealed class AgentRun
{
    public Guid Id { get; set; }

    public required string PurposeCode { get; set; }

    public required string ProviderCode { get; set; }

    public required string ModelVersion { get; set; }

    public required string PromptVersion { get; set; }

    public required string RecordType { get; set; }

    public Guid RecordId { get; set; }

    public Guid SubjectId { get; set; }

    public required string FieldsSent { get; set; }

    /// <summary>How many restricted values were removed before sending, by kind. Counts only.</summary>
    public required string Removed { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime? EndedAt { get; set; }

    /// <summary>Running, Done, Failed or Stopped.</summary>
    public required string State { get; set; }

    public string? ProblemCode { get; set; }

    public int Attempts { get; set; }

    public decimal? Cost { get; set; }
}
