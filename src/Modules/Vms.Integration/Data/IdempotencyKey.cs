using Vms.Security;

namespace Vms.Integration.Data;

/// <summary>A repeated call gets the first answer.</summary>
public sealed class IdempotencyKey
{
    public Guid Id { get; set; }

    public Guid ClientId { get; set; }

    public Guid SubjectId { get; set; }

    public required string KeyValue { get; set; }

    public required byte[] RequestHash { get; set; }

    public int? HttpStatus { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? ResponseEnc { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }
}
