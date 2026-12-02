namespace Vms.Billing.Data;

/// <summary>One completed job. A job is on one invoice only.</summary>
public sealed class InvoiceLine
{
    public Guid Id { get; set; }

    public Guid InvoiceId { get; set; }

    public Guid JobId { get; set; }

    public decimal AgreedUnits { get; set; }

    public decimal SentUnits { get; set; }

    public decimal Units { get; set; }
}
