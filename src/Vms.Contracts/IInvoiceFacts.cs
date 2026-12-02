namespace Vms.Contracts;

public sealed record OpenInvoice(string Key, string Status, DateTime? DueAt, DateOnly? PayBy);

public interface IInvoiceFacts
{
    Task<IReadOnlyList<OpenInvoice>> OpenAsync(CancellationToken ct);

    Task<int> OpenOfVendorAsync(Guid vendorId, CancellationToken ct);
}
