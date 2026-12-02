using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Work.Data;
using Vms.Work.Domain;

namespace Vms.Work.Application;

internal sealed class WorkFacts(WorkDbContext db, IJobSetup setup) : IWorkFacts
{
    public async Task<IReadOnlyList<CompletedJob>> CompletedAsync(DateTime since, DateTime until, CancellationToken ct) =>
        await (from j in db.Jobs.AsNoTracking()
               where j.State == JobState.Completed && j.VendorId != null
               let at = db.StateChanges.Where(c => c.JobId == j.Id && c.ToState == JobState.Completed).Max(c => (DateTime?)c.ChangedAt)
               where at != null && at >= since && at <= until
               orderby at
               select new CompletedJob(j.Id, j.VendorId!.Value, j.TitleId, j.ServiceCode, j.Units, j.UnitsFinal ?? j.Units, j.UnitCode, at!.Value)).ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> AllocatedAsync(string service, DateTime since, DateTime until, CancellationToken ct) =>
        await (from a in db.Assignments.AsNoTracking() join j in db.Jobs.AsNoTracking() on a.JobId equals j.Id where j.ServiceCode == service && a.AssignedAt > since && a.AssignedAt <= until && a.EndedAt == null orderby a.AssignedAt select j.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<WorkedFile>> FilesAsync(IReadOnlyCollection<Guid> vendors, DateTime from, CancellationToken ct)
    {
        var customers = (await setup.TitlesAsync(null, ct)).ToDictionary(t => t.Id, t => t.CustomerId);
        var result = new List<WorkedFile>();
        foreach (var part in vendors.Distinct().Chunk(1000))
        {
            var rows = await (from s in db.Submissions.AsNoTracking()
                              join a in db.Assignments.AsNoTracking() on s.JobAssignmentId equals a.Id
                              join j in db.Jobs.AsNoTracking() on s.JobId equals j.Id
                              where part.Contains(a.VendorId)
                              select new { s.JobId, a.VendorId, j.TitleId, j.ServiceCode, j.ComplexityLevel, s.SubmittedAt, s.IsLate, Checked = db.Checks.Any(q => q.SubmissionId == s.Id) }).ToListAsync(ct);
            foreach (var g in rows.GroupBy(r => (r.JobId, r.VendorId)))
            {
                var one = g.First();
                var sent = g.Max(r => r.SubmittedAt);
                if (sent >= from && customers.TryGetValue(one.TitleId, out var customer))
                {
                    result.Add(new WorkedFile(g.Key.JobId, g.Key.VendorId, customer, one.ServiceCode, one.ComplexityLevel, sent, g.Any(r => r.IsLate), g.Any(r => r.Checked)));
                }
            }
        }

        return result;
    }
}
