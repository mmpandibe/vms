namespace Vms.Contracts;

/// <summary>Email addresses for messages. Only for sending, never for showing.</summary>
public interface IContacts
{
    Task<string?> EmailOfAsync(Guid userId, CancellationToken ct);

    Task<IReadOnlyList<string>> EmailsOfRoleAsync(string role, CancellationToken ct);

    /// <summary>The freelancer or vendor account with this email.</summary>
    Task<(Guid UserId, Guid SubjectId)?> VendorOfEmailAsync(string email, CancellationToken ct);

    /// <summary>The address of the web app, for links.</summary>
    string WebAddress { get; }
}
