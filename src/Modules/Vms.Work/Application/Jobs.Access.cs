using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Work.Data;

namespace Vms.Work.Application;

/// <summary>Jobs for the modules of feedback, performance and billing.</summary>
public sealed partial class Jobs
{
    public async Task<JobHeader?> HeaderAsync(Guid reader, string key, CancellationToken ct) =>
        await db.Jobs.AsNoTracking().SingleOrDefaultAsync(j => j.RecordKey == key, ct) is { } job ? (await OfAsync(reader, [job.Id], ct)).GetValueOrDefault(job.Id) : null;

    public async Task<IReadOnlyDictionary<Guid, JobHeader>> OfAsync(Guid reader, IReadOnlyCollection<Guid> jobIds, CancellationToken ct)
    {
        var titles = (await TitlesAsync(reader, ct)).ToDictionary(t => t.Id);
        return await HeadersAsync(jobIds, titles, reader, ct);
    }

    public async Task<IReadOnlyDictionary<Guid, JobHeader>> AllAsync(IReadOnlyCollection<Guid> jobIds, CancellationToken ct) =>
        await HeadersAsync(jobIds, (await setup.TitlesAsync(null, ct)).ToDictionary(t => t.Id), null, ct);

    private async Task<Dictionary<Guid, JobHeader>> HeadersAsync(IReadOnlyCollection<Guid> jobIds, Dictionary<Guid, JobTitle> titles, Guid? reader, CancellationToken ct)
    {
        var result = new Dictionary<Guid, JobHeader>();
        var manages = new Dictionary<Guid, bool>();
        foreach (var part in jobIds.Distinct().Chunk(1000))
        {
            var sent = (await (from s in db.Submissions.AsNoTracking()
                               join a in db.Assignments.AsNoTracking() on s.JobAssignmentId equals a.Id
                               where part.Contains(s.JobId)
                               select new { s.JobId, a.VendorId }).ToListAsync(ct)).Select(s => (s.JobId, (Guid?)s.VendorId)).ToHashSet();
            foreach (var job in await db.Jobs.AsNoTracking().Where(j => part.Contains(j.Id)).ToListAsync(ct))
            {
                if (!titles.TryGetValue(job.TitleId, out var title))
                {
                    continue;
                }

                if (!manages.TryGetValue(title.Id, out var may))
                {
                    may = reader is { } r && await ManagesAsync(r, title, ct);
                    manages[title.Id] = may;
                }

                result[job.Id] = new JobHeader(job.Id, job.RecordKey, job.ArticleCode, job.ServiceCode, title.Name, title.Customer, title.CustomerId, title.UnitId, title.PmUserId, job.VendorId, sent.Contains((job.Id, job.VendorId)), may);
            }
        }

        return result;
    }
}
