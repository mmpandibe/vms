namespace Vms.Catalog.Data;

/// <summary>File name, types and size of a service, for all customers or one.</summary>
public sealed class UploadRule
{
    public Guid Id { get; set; }

    public required string ServiceCode { get; set; }

    public Guid? CustomerId { get; set; }

    public required string NamePattern { get; set; }

    public required string AllowedTypes { get; set; }

    public long MaxBytes { get; set; }
}
