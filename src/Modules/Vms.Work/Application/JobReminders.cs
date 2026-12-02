using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Work.Data;
using Vms.Work.Domain;

namespace Vms.Work.Application;

/// <summary>The escalation when nobody allocated a job for two working days (ALC-07).</summary>
internal sealed class JobReminders(WorkDbContext db, IJobSetup setup, IUnits units, IContacts contacts, IEmails emails) : IReminderSender
{
    public bool Handles(string rule) => rule == Jobs.ReminderManual;

    public async Task SendAsync(string rule, Guid recordId, CancellationToken ct)
    {
        var job = await db.Jobs.AsNoTracking().SingleOrDefaultAsync(j => j.Id == recordId && j.State == JobState.NeedsPerson, ct);
        if (job is null || await setup.TitleAsync(job.TitleId, ct) is not { } title)
        {
            return;
        }

        var to = new HashSet<string>(await units.EmailsAsync(title.UnitId, "BuHead", ct));
        foreach (var user in title.AccountManagerUserId is { } manager ? [title.PmUserId, manager] : new[] { title.PmUserId })
        {
            if (await contacts.EmailOfAsync(user, ct) is { } email)
            {
                to.Add(email);
            }
        }

        var (subject, text) = job.NeedCode == "full"
            ? ($"{title.Customer}: ({job.ArticleCode}) Manual Allocation due to Full Vendor Capacity", "This is a chaser email. The file could not be allocated automatically since all mapped vendors have reached full capacity. Hence, it has been moved to manual allocation.")
            : ($"(Chaser 1) {title.Customer}: Assignment available for allocation ({job.ArticleCode})", "A new file is ready for manual allocation. It has been 2 working days, and the file has not been allocated yet.");
        foreach (var email in to)
        {
            await emails.SendAsync(new EmailMessage(email, subject, $"{text}\n\nPlease sign in to allocate it: {contacts.WebAddress}/jobs/{job.RecordKey}\n\nVendor Management Team"), ct);
        }
    }
}
