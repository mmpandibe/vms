namespace Vms.Catalog.Data;

/// <summary>The billing cycle of a title.</summary>
public sealed class InvoiceSetup
{
    public Guid Id { get; set; }

    public Guid TitleId { get; set; }

    public required string CycleCode { get; set; }

    public int AlertDaysBefore { get; set; }
}
