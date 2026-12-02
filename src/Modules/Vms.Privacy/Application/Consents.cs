using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Privacy.Data;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Privacy.Application;

public sealed class Consents(PrivacyDbContext db, DbSession session, IPiiProtector pii, IAuditLog audit, TimeProvider clock) : IConsents
{
    public const string Sign = "policy";

    /// <summary>What a person may give and take back at any time.</summary>
    public static readonly IReadOnlyDictionary<string, string> Optional = new Dictionary<string, string>
    {
        ["ai-resume"] = "Let an AI service read my resume to suggest answers",
        ["ai-review"] = "Let an AI service suggest a summary, matching skills and test ratings to the people who review my application",
        ["ai-work"] = "Let an AI service suggest a wording and a type for feedback about my work, and a summary of my performance, to the people I work with",
        ["gender"] = "Keep my gender, if I give it",
    };

    public async Task<bool> MustAcceptAsync(Guid subjectId, CancellationToken ct)
    {
        var missing = true;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var ids = (await CurrentAsync(token)).Select(p => p.Id).ToList();
                var accepted = await db.Consents.AsNoTracking().Where(c => c.SubjectId == subjectId && c.IsGiven && c.WithdrawnAt == null && ids.Contains(c.PolicyVersionId) && c.Purpose == Sign)
                    .Select(c => c.PolicyVersionId).Distinct().CountAsync(token);
                missing = accepted < ids.Count;
            },
            ct);
        return missing;
    }

    public Task<bool> HasAsync(Guid subjectId, string purpose, CancellationToken ct) =>
        db.Consents.AsNoTracking().AnyAsync(c => c.SubjectId == subjectId && c.Purpose == purpose && c.IsGiven && c.WithdrawnAt == null, ct);

    public async Task<List<PolicyVersion>> CurrentAsync(CancellationToken ct) =>
        [.. (await db.PolicyVersions.AsNoTracking().ToListAsync(ct)).GroupBy(p => p.Kind).Select(g => g.MaxBy(p => p.PublishedAt)!).OrderBy(p => p.Kind, StringComparer.Ordinal)];

    public async Task<object> OverviewAsync(Guid subjectId, CancellationToken ct)
    {
        var all = await (from c in db.Consents.AsNoTracking()
                         join p in db.PolicyVersions.AsNoTracking() on c.PolicyVersionId equals p.Id
                         where c.SubjectId == subjectId
                         orderby c.GivenAt descending
                         select new { c.Purpose, c.IsGiven, c.GivenAt, c.WithdrawnAt, p.Kind, p.VersionNo, p.Title }).ToListAsync(ct);
        return new
        {
            Policies = all.Where(c => c.Purpose == Sign).Select(c => new { c.Title, c.VersionNo, c.GivenAt, c.WithdrawnAt }),
            Optional = Optional.Select(o => new { Code = o.Key, Text = o.Value, Since = all.Where(c => c.Purpose == o.Key && c.WithdrawnAt == null).Select(c => (DateTime?)c.GivenAt).FirstOrDefault() }),
        };
    }

    /// <summary>Gives or takes back an optional consent. Earlier records stay as proof.</summary>
    public async Task<bool> SetAsync(Guid subjectId, Guid userId, string purpose, bool given, CancellationToken ct)
    {
        if (!Optional.ContainsKey(purpose))
        {
            return false;
        }

        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var now = clock.GetUtcNow().UtcDateTime;
                var open = await db.Consents.Where(c => c.SubjectId == subjectId && c.Purpose == purpose && c.WithdrawnAt == null).ToListAsync(token);
                if (given && open.Count == 0)
                {
                    var notice = (await CurrentAsync(token)).Single(p => p.Kind == "PrivacyNotice");
                    db.Consents.Add(new Consent { Id = SequentialId.Create(clock.GetUtcNow()), SubjectId = subjectId, PolicyVersionId = notice.Id, Purpose = purpose, IsGiven = true, GivenAt = now });
                }
                else if (!given)
                {
                    foreach (var c in open)
                    {
                        c.WithdrawnAt = now;
                    }
                }

                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent(given ? "consent.give" : "consent.withdraw", "privacy.Consent", null) { ActorUserId = userId, Purpose = purpose }, token);
            },
            ct);
        return true;
    }

    public async Task RecordAsync(Guid subjectId, string purpose, DateTimeOffset givenAt, string? ip, CancellationToken ct)
    {
        await session.JoinAsync(db, ct);
        var current = await CurrentAsync(ct);
        if (current.Count == 0)
        {
            throw new InvalidOperationException("No policy has been published.");
        }

        foreach (var policy in current)
        {
            var id = SequentialId.Create(clock.GetUtcNow());
            db.Consents.Add(new Consent
            {
                Id = id,
                SubjectId = subjectId,
                PolicyVersionId = policy.Id,
                Purpose = purpose,
                IsGiven = true,
                GivenAt = givenAt.UtcDateTime,
                IpEnc = ip is null ? null : await pii.ProtectAsync(ip, new PiiLocation("privacy.Consent", "IpEnc", id, subjectId, DataGroup.Communication), ct),
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
