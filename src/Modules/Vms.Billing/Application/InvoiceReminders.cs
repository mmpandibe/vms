using Microsoft.Extensions.DependencyInjection;
using Vms.Billing.Domain;
using Vms.Contracts;

namespace Vms.Billing.Application;

/// <summary>Warnings and escalations. Nothing is approved by time (INV-02). Invoices plan reminders themselves, so they are only fetched when one is sent.</summary>
internal sealed class InvoiceReminders(IServiceProvider services) : IReminderSender
{
    public bool Handles(string rule) => rule is Invoices.AlertPm or Invoices.LatePm or Invoices.AlertVendor or Invoices.AlertFinance;

    public async Task SendAsync(string rule, Guid recordId, CancellationToken ct)
    {
        var invoices = services.GetRequiredService<Invoices>();
        if (await invoices.FindAsync(recordId, ct) is not { } i)
        {
            return;
        }

        switch (rule)
        {
            case Invoices.AlertPm when i.State == InvoiceState.PmReview:
                await invoices.TellPmAsync(i, "Invoice Ready for Review and Approval (reminder)", "The vendor invoice still waits for your review. It is due soon.", ct);
                break;
            case Invoices.LatePm when i.State == InvoiceState.PmReview:
                await invoices.TellPmAsync(i, "Invoice not approved in time (escalation)", "The vendor invoice was not reviewed by its due date. It is not approved automatically, so please decide.", ct);
                break;
            case Invoices.AlertVendor when i.State == InvoiceState.VendorReview:
                await invoices.TellVendorAsync(i, "Invoice ready for your approval (reminder)", "Your invoice still waits for you. Please check it, and accept or reject it", ct);
                break;
            case Invoices.AlertFinance when i.State == InvoiceState.FinanceReview:
                await invoices.TellFinanceAsync(i, ct);
                break;
            default:
                break;
        }
    }
}
