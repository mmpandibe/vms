namespace Vms.Security.Keys;

/// <summary>One locked key per file.</summary>
public sealed class FileKey
{
    public Guid Id { get; set; }

    public Guid SubjectId { get; set; }

    public required string GroupCode { get; set; }

    public required byte[] WrappedKey { get; set; }

    public Guid MasterKeyVersionId { get; set; }

    public DateTime CreatedAt { get; set; }
}
