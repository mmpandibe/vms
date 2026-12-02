namespace Vms.Work.Data;

/// <summary>The job ticket: one article, chapter or other piece of a title for one service.</summary>
public sealed class Job
{
    public Guid Id { get; set; }

    public required string RecordKey { get; set; }

    public Guid TitleId { get; set; }

    public required string ServiceCode { get; set; }

    public required string ArticleCode { get; set; }

    public byte ComplexityLevel { get; set; }

    public decimal Units { get; set; }

    public required string UnitCode { get; set; }

    public required string State { get; set; }

    /// <summary>Why a person is needed: no-rule, manual, full, service, rejected or withdrawn. While files are missing: files or partner.</summary>
    public string? NeedCode { get; set; }

    public required string PriorityCode { get; set; }

    public Guid? VendorId { get; set; }

    public Guid? AllocationRuleId { get; set; }

    public DateOnly DueOn { get; set; }

    public DateTime DueAt { get; set; }

    /// <summary>The connected system that sent the job, and its name for it.</summary>
    public Guid? ClientId { get; set; }

    public string? ExternalId { get; set; }

    /// <summary>The other system allocates, so VMS does not (INT-06).</summary>
    public bool IsPartnerAllocated { get; set; }

    /// <summary>Goes up with each new vendor and each return from the quality check.</summary>
    public int RoundNo { get; set; } = 1;

    public bool IsQcNeeded { get; set; }

    /// <summary>None, Waiting, Approved or Declined.</summary>
    public string ThresholdState { get; set; } = "None";

    /// <summary>What counts for the invoice, known when the job is completed.</summary>
    public decimal? UnitsFinal { get; set; }

    public DateTime CreatedAt { get; set; }

    public Guid CreatedByUserId { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
