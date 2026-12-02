namespace Vms.Privacy.Data;

/// <summary>One row per person or organization whose PII is encrypted.</summary>
public sealed class Subject
{
    public Guid Id { get; set; }

    /// <summary>Vendor, staff, contact, invitee, customer contact or the organization itself.</summary>
    public required string SubjectType { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Set when all keys are destroyed.</summary>
    public DateTime? ErasedAt { get; set; }
}
