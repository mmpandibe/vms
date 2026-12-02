using Vms.Security;

namespace Vms.Identity.Data;

/// <summary>Staff name and work contact.</summary>
public sealed class StaffProfile
{
    public Guid UserId { get; set; }

    public Guid SubjectId { get; set; }

    [Pii(DataGroup.Profile)]
    public required EncryptedValue NameEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? WorkPhoneEnc { get; set; }

    public Guid? PhotoDocumentId { get; set; }

    public string? DepartmentCode { get; set; }

    public Guid? BusinessUnitId { get; set; }
}
