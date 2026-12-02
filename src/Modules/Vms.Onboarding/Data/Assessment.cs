using Vms.Security;

namespace Vms.Onboarding.Data;

/// <summary>A test given to an applicant.</summary>
public sealed class Assessment
{
    public Guid Id { get; set; }

    public Guid ApplicationId { get; set; }

    public Guid SubjectId { get; set; }

    public Guid TestFileId { get; set; }

    public Guid AssignedByUserId { get; set; }

    public DateTime AssignedAt { get; set; }

    public DateTime DueAt { get; set; }

    public DateTime? SubmittedAt { get; set; }

    public Guid? SubmissionDocumentId { get; set; }

    /// <summary>pass or fail.</summary>
    public string? ResultCode { get; set; }

    public Guid? DecidedByUserId { get; set; }

    public DateTime? DecidedAt { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? RemarksEnc { get; set; }

    public Guid? CorrectionsDocumentId { get; set; }
}
