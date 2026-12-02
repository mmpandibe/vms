using Vms.Security;

namespace Vms.Vendors.Data;

/// <summary>An internal note. The person can ask to see it.</summary>
public sealed class StaffNote
{
    public Guid Id { get; set; }

    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    [Pii(DataGroup.Communication)]
    public required EncryptedValue NoteEnc { get; set; }

    public Guid AuthorUserId { get; set; }

    public DateTime CreatedAt { get; set; }
}
