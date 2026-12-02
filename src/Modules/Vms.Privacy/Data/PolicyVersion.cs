namespace Vms.Privacy.Data;

/// <summary>Versions of notices and policies.</summary>
public sealed class PolicyVersion
{
    public Guid Id { get; set; }

    public required string Kind { get; set; }

    public required string VersionNo { get; set; }

    public required string Title { get; set; }

    public Guid? BodyDocumentId { get; set; }

    /// <summary>A short version in plain words.</summary>
    public string Summary { get; set; } = string.Empty;

    public string BodyText { get; set; } = string.Empty;

    public DateTime PublishedAt { get; set; }
}
