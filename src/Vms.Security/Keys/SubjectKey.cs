namespace Vms.Security.Keys;

/// <summary>One locked key per person and group.</summary>
public sealed class SubjectKey
{
    public Guid Id { get; set; }

    public Guid SubjectId { get; set; }

    public required string GroupCode { get; set; }

    public required byte[] WrappedKey { get; set; }

    public Guid MasterKeyVersionId { get; set; }

    public DateTime CreatedAt { get; set; }
}
