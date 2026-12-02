namespace Vms.Contracts;

public enum SubjectType
{
    Organization = 1,
    Vendor = 2,
    Staff = 3,
    Contact = 4,
    Invitee = 5,
    CustomerContact = 6,
}

/// <summary>The people and organizations whose PII is encrypted.</summary>
public interface ISubjects
{
    /// <summary>Adds a subject to the running transaction.</summary>
    Task<Guid> CreateAsync(SubjectType type, CancellationToken ct);
}
