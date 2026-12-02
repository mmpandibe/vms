namespace Vms.Contracts;

public sealed record DetailItem(string Label, string Value);

public sealed record DetailSection(string Title, IReadOnlyList<DetailItem> Items);

public sealed record DetailFile(string Kind, string Label);

public sealed record VendorDetail(IReadOnlyList<DetailSection> Sections, IReadOnlyList<DetailFile> Files, IReadOnlyList<string> Hidden);

public sealed record VendorLine(string? Name, string Kind, string Country, DateTime? RegisteredAt);

/// <summary>Details of vendors for staff, already cut to what the reader may see (Appendix A).</summary>
public interface IVendorDetails
{
    Task<IReadOnlyDictionary<Guid, VendorLine>> LinesAsync(Guid reader, IReadOnlyCollection<Guid> vendorIds, CancellationToken ct);

    /// <summary>Emails for exported lists. They are always masked (GEN-10).</summary>
    Task<IReadOnlyDictionary<Guid, string>> MaskedEmailsAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken ct);

    Task<VendorDetail?> ReadAsync(Guid reader, Guid vendorId, CancellationToken ct);

    Task<(string FileName, byte[] Content)?> FileAsync(Guid reader, Guid vendorId, string kind, CancellationToken ct);

    /// <summary>The professional details as plain lines, without name and contact details, for a suggestion to reviewers.</summary>
    Task<string> ProfessionalAsync(Guid vendorId, CancellationToken ct);

    /// <summary>The text without the names, emails and phone numbers of this vendor.</summary>
    Task<string> WithoutIdentityAsync(Guid vendorId, string text, CancellationToken ct);

    Task<Guid> SubjectAsync(Guid vendorId, CancellationToken ct);

    /// <summary>The account and name for messages to the vendor. Only for sending.</summary>
    Task<(Guid UserId, string Name)?> ContactAsync(Guid vendorId, CancellationToken ct);
}

public sealed record StaffNoteView(DateTime At, string? Author, string Text);

public interface IVendorNotes
{
    /// <summary>Null when the reader may not see notes.</summary>
    Task<IReadOnlyList<StaffNoteView>?> ListAsync(Guid reader, Guid vendorId, CancellationToken ct);

    Task AddAsync(Guid author, Guid vendorId, string text, CancellationToken ct);
}
