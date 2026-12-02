using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Privacy.Data;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Privacy.Application;

public sealed record MonthsBody(int? Months);

/// <summary>How long records are kept (PRV-04). Only approved rules delete anything.</summary>
public sealed class Retention(PrivacyDbContext db, DbSession session, IAuditLog audit, IPermissions permissions, IPeople people, TimeProvider clock)
{
    /// <summary>The approved table of Stage 3. Months; 0 means a rule that the program does not run itself.</summary>
    private static readonly IReadOnlyList<(string Code, string Group, string Trigger, int Months, string Basis)> Defaults =
    [
        ("R-01", "Profile", "engagement-end", 36, "Profile, contact, professional details, photo, resume"),
        ("R-01R", "Profile", "rejected", 12, "Applicants who were not accepted: all their data"),
        ("R-02", "IdentityDocuments", "kyc", 1, "Aadhaar images after the KYC check"),
        ("R-03", "IdentityDocuments", "engagement-end", 96, "PAN, PAN image, GSTIN"),
        ("R-04", "Finance", "engagement-end", 96, "Bank details, invoices, payments"),
        ("R-05", "Contracts", "contract-end", 96, "NDA, MSA, SOW, signatures, commercial terms"),
        ("R-06", "Communication", "engagement-end", 36, "Decisions, assessments, feedback, comments, notes"),
        ("R-07", "Profile", "invitation", 6, "Invitations that were not accepted"),
        ("R-08", "Profile", "staff-end", 12, "Staff accounts after they end"),
        ("R-09", "Communication", "created", 12, "Sign-in and security records, IP addresses"),
        ("R-11", "Profile", "inactive", 3, "Registration drafts without activity"),
        ("R-13", "Communication", "created", 3, "Bodies of sent emails"),
        ("R-14", "Communication", "created", 3, "Bodies of calls of other systems"),
        ("R-15", "Profile", "job-closed", 12, "Job files of customers"),
    ];

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<object> ListAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var rows = await RulesAsync(ct);
        var names = await people.NamesAsync(me.UserId, [.. rows.SelectMany(r => new[] { r.ApprovedByUserId, r.ChangedByUserId }).Where(u => u is not null).Select(u => u!.Value).Distinct()], ct);
        return new
        {
            MayChange = await permissions.CanAsync(me.UserId, "retention.manage", ct),
            MayApprove = await permissions.CanAsync(me.UserId, "retention.approve", ct),
            Rules = rows.Select(r => new { Code = r.RecordType, r.GroupCode, Trigger = r.TriggerCode, r.Months, Data = r.LegalBasis, r.ApprovedAt, ApprovedBy = r.ApprovedByUserId is { } a ? names.GetValueOrDefault(a) : null, ChangedBy = r.ChangedByUserId is { } c ? names.GetValueOrDefault(c) : null, IsRun = r.RecordType is "R-01R" or "R-03" or "R-04" or "R-05" }),
        };
    }

    /// <summary>A change needs a new approval. Problems: not-found, retention-months.</summary>
    public async Task<string?> SetAsync(ICurrentUser me, string code, int? months, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        await RulesAsync(ct);
        return months is not (>= 1 and <= 240) ? "retention-months" : await ChangeAsync(me, code, "retention.change", r =>
        {
            r.Months = months.Value;
            r.ChangedByUserId = me.UserId;
            r.ApprovedAt = null;
            r.ApprovedByUserId = null;
            return null;
        }, ct);
    }

    /// <summary>The CEO approves, never the person who changed it. Problems: not-found, retention-same-person.</summary>
    public Task<string?> ApproveAsync(ICurrentUser me, string code, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        return ChangeAsync(me, code, "retention.approve", r =>
        {
            if (r.ChangedByUserId == me.UserId)
            {
                return "retention-same-person";
            }

            r.ApprovedAt = Now;
            r.ApprovedByUserId = me.UserId;
            return null;
        }, ct);
    }

    /// <summary>The months of a group that the law keeps, approved or not, because a hold only delays deletion.</summary>
    public async Task<int> MonthsAsync(DataGroup group, CancellationToken ct)
    {
        var code = group switch { DataGroup.IdentityDocuments => "R-03", DataGroup.Finance => "R-04", _ => "R-05" };
        return (await RulesAsync(ct)).FirstOrDefault(r => r.RecordType == code)?.Months ?? 96;
    }

    /// <summary>Months of an approved rule, or null.</summary>
    public async Task<int?> ApprovedMonthsAsync(string code, CancellationToken ct) =>
        (await RulesAsync(ct)).FirstOrDefault(r => r.RecordType == code && r.ApprovedAt != null)?.Months;

    private async Task<List<RetentionRule>> RulesAsync(CancellationToken ct)
    {
        var rows = await db.RetentionRules.AsNoTracking().ToListAsync(ct);
        var missing = Defaults.Where(d => rows.TrueForAll(r => r.RecordType != d.Code)).ToList();
        if (missing.Count > 0)
        {
            await session.TryUniqueAsync(
                db,
                async t =>
                {
                    db.RetentionRules.AddRange(missing.Select(d => new RetentionRule { Id = SequentialId.Create(clock.GetUtcNow()), RecordType = d.Code, GroupCode = d.Group, TriggerCode = d.Trigger, Months = d.Months, LegalBasis = d.Basis, EffectiveFrom = Now }));
                    await db.SaveChangesAsync(t);
                },
                ct);
            rows = await db.RetentionRules.AsNoTracking().ToListAsync(ct);
        }

        return [.. rows.OrderBy(r => r.RecordType, StringComparer.Ordinal)];
    }

    private async Task<string?> ChangeAsync(ICurrentUser me, string code, string action, Func<RetentionRule, string?> change, CancellationToken ct)
    {
        string? problem = null;
        await session.RunAsync(
            async t =>
            {
                await session.JoinAsync(db, t);
                db.ChangeTracker.Clear();
                if (await db.RetentionRules.SingleOrDefaultAsync(r => r.RecordType == code, t) is not { } rule)
                {
                    problem = "not-found";
                    return;
                }

                problem = change(rule);
                if (problem is null)
                {
                    await db.SaveChangesAsync(t);
                    await audit.WriteAsync(new AuditEvent(action, "privacy.RetentionRule", rule.Id) { ActorUserId = me.UserId, Purpose = code }, t);
                }
            },
            ct);
        return problem;
    }
}
