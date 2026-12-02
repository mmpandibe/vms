using Vms.Security;

namespace Vms.Documents.Data;

/// <summary>A stored file. Only clean files are stored, so there is no other scan state to keep.</summary>
public sealed class Document
{
    public Guid Id { get; set; }

    public Guid SubjectId { get; set; }

    public required string OwnerRecordType { get; set; }

    public Guid OwnerRecordId { get; set; }

    public required string Kind { get; set; }

    public required string GroupCode { get; set; }

    public Guid StorageName { get; set; }

    [Pii(DataGroup.Profile)]
    public required EncryptedValue FileNameEnc { get; set; }

    public required string ContentType { get; set; }

    public long SizeBytes { get; set; }

    public required byte[] ContentMac { get; set; }

    public required string ScanState { get; set; }

    public DateTime? ScannedAt { get; set; }

    public Guid FileKeyId { get; set; }

    public Guid UploadedByUserId { get; set; }

    public DateTime CreatedAt { get; set; }
}
