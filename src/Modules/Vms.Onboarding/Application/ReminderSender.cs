using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Onboarding.Data;

namespace Vms.Onboarding.Application;

/// <summary>One reminder for a review that waits longer than two working days. It names no person.</summary>
internal sealed class ReminderSender(OnboardingDbContext db, IUnits units, IVendorDetails details, IContacts contacts, IEmails emails, ICodeLists lists) : IReminderSender
{
    public bool Handles(string rule) => rule is Applications.ReminderHr or Applications.ReminderBu or Applications.ReminderTest or Applications.ReminderResult or Applications.ReminderContract or Applications.ReminderVendor;

    public async Task SendAsync(string rule, Guid recordId, CancellationToken ct)
    {
        var row = await db.Applications.AsNoTracking().SingleOrDefaultAsync(a => a.Id == recordId, ct);
        if (row is null)
        {
            return;
        }

        var service = lists.Name("services", row.ServiceCode);
        if (rule == Applications.ReminderTest)
        {
            if (await details.ContactAsync(row.VendorId, ct) is { } vendor && await contacts.EmailOfAsync(vendor.UserId, ct) is { } address)
            {
                await emails.SendAsync(
                    new EmailMessage(address, "Chaser: regarding assessment for onboarding", $"Dear {vendor.Name},\n\nWe notice that you have not undertaken the assessment for {service}. You can download the test file and upload your result here: {contacts.WebAddress}/assessments\n\nIf you wish to withdraw your application, you can do so here: {contacts.WebAddress}/onboarding\n\nBest regards,\nVendor Management Team"),
                    ct);
            }

            return;
        }

        var contract = rule == Applications.ReminderContract;
        if (rule == Applications.ReminderVendor || (contract && row.WaitsFor == "Vendor"))
        {
            if (await details.ContactAsync(row.VendorId, ct) is { } vendor && await contacts.EmailOfAsync(vendor.UserId, ct) is { } address)
            {
                await emails.SendAsync(
                    new EmailMessage(address, "Chaser: onboarding process", $"Dear {vendor.Name},\n\nAs part of the onboarding process for {service}, please complete what is still open, such as the contract, your bank details and your capacity. You can see what is needed here: {contacts.WebAddress}/onboarding\n\nBest regards,\nVendor Management Team"),
                    ct);
            }

            if (row.NeedsContract || contract)
            {
                return;
            }
        }

        var to = rule == Applications.ReminderHr || (contract && row.WaitsFor == "HrTeam") ? await contacts.EmailsOfRoleAsync("HrTeam", ct) : row.BusinessUnitId is { } unit ? await units.EmailsAsync(unit, "BuHead", ct) : [];
        var (subject, task) = rule switch
        {
            Applications.ReminderResult => ("Chaser 1: regarding submitted assessment", $"An assessment for {service} is awaiting your review"),
            Applications.ReminderVendor => ("Chaser 1: capacity of a vendor", $"A vendor for {service} still needs a capacity, which the BU Head may enter"),
            Applications.ReminderContract when row.WaitsFor == "BuHead" => ("Chaser 1: please enter the rate", $"A vendor was accepted for {service} and waits for the rate"),
            Applications.ReminderContract => ("Chaser 1: HR alert: vendor contract and rate negotiation", $"A vendor for {service} has been shortlisted and must be onboarded"),
            _ => ("Chaser 1: regarding prospective vendor", $"This is a follow-up regarding a prospect who has applied for {service}. Please review the application and move it on or reject it"),
        };
        foreach (var email in to)
        {
            await emails.SendAsync(
                new EmailMessage(email, subject, $"{task}: {contacts.WebAddress}/applications/{row.RecordKey}\n\nVendor Management Team"),
                ct);
        }
    }
}
