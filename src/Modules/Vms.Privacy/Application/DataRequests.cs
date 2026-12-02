using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Privacy.Data;
using Vms.Privacy.Domain;
using Vms.Security;
using Vms.Security.Data;
using Vms.Security.Keys;
using Vms.Shared;

namespace Vms.Privacy.Application;

public sealed record NewRequest(string? Type, string? Details);

public sealed record AnswerBody(string? Text, string? Version);

public sealed record StepBody(string? Version, string? Note);

/// <summary>Requests about a person's own data (PRV-01, PRV-02, PRV-06).</summary>
public sealed class DataRequests(PrivacyDbContext db, DbSession session, RecordKeys keys, IPiiProtector pii, IAuditLog audit, PersonalData personal, ISubjectKeys subjectKeys, IEnumerable<IErasureStep> steps, Retention retention, IPermissions permissions, IPeople people, IVendorProfiles profiles, IWorkLoad work, IInvoiceFacts invoices, IContacts contacts, IEmails emails, TimeProvider clock)
{
    private const string RecordType = "privacy.DataRequest";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Problems: choose, request-text, request-open.</summary>
    public async Task<(string? Key, string? Problem)> AddAsync(ICurrentUser me, NewRequest n, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(n);
        if (n.Type is not (RequestType.Correction or RequestType.Restriction or RequestType.Deletion))
        {
            return (null, "choose");
        }

        var details = n.Details?.Trim() ?? string.Empty;
        if (details.Length > 4000 || (n.Type != RequestType.Deletion && details.Length < 3))
        {
            return (null, "request-text");
        }

        if (await db.DataRequests.AnyAsync(r => r.UserId == me.UserId && r.RequestType == n.Type && (r.State == RequestState.Open || r.State == RequestState.Verifying), ct))
        {
            return (null, "request-open");
        }

        var token = RandomNumberGenerator.GetBytes(32);
        DataRequest? request = null;
        await session.RunAsync(
            async t =>
            {
                await session.JoinAsync(db, t);
                db.ChangeTracker.Clear();
                request = new DataRequest { Id = SequentialId.Create(clock.GetUtcNow()), RecordKey = await keys.NextAsync("PRV", t), SubjectId = me.SubjectId, UserId = me.UserId, RequestType = n.Type, State = RequestState.Open, ReceivedAt = Now, DueAt = Now.AddDays(30), IdentityVerifiedAt = Now, TrackingTokenHash = SHA256.HashData(token) };
                request.DetailsEnc = details.Length == 0 ? null : await pii.ProtectAsync(details, DetailsPlace(request), t);
                db.DataRequests.Add(request);
                Step(request, StepCode.Received, me.UserId);
                Step(request, StepCode.Identity, me.UserId);
                await db.SaveChangesAsync(t);
                await audit.WriteAsync(new AuditEvent("privacy.request", RecordType, request.Id) { ActorUserId = me.UserId, Purpose = n.Type }, t);
            },
            ct);
        if (await contacts.EmailOfAsync(me.UserId, ct) is { } address)
        {
            var link = $"{contacts.WebAddress}/privacy-request#id={request!.Id:N}&token={Convert.ToBase64String(token).TrimEnd('=').Replace('+', '-').Replace('/', '_')}";
            await emails.SendAsync(new EmailMessage(address, n.Type == RequestType.Deletion ? "Acknowledgement: Data Deletion Request" : "Acknowledgement: Data Request", $"We have received your request ({request.RecordKey}). You can track its status with this link:\n\n{link}\n\nRegards,\nCustomer Success Team"), ct);
        }

        return (request!.RecordKey, null);
    }

    public async Task<object> MineAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var rows = await db.DataRequests.AsNoTracking().Where(r => r.UserId == me.UserId).OrderByDescending(r => r.ReceivedAt).ToListAsync(ct);
        var result = new List<object>();
        foreach (var r in rows)
        {
            result.Add(new { Key = r.RecordKey, Type = r.RequestType, TypeName = RequestType.Name(r.RequestType), r.State, Label = RequestState.Label(r.State), r.ReceivedAt, r.DueAt, r.ClosedAt, Answer = r.AnswerEnc is { } a ? await ReadAsync(a, AnswerPlace(r), ct) : null, MayWithdraw = r.State == RequestState.Open });
        }

        return result;
    }

    public async Task<string?> WithdrawAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        return await db.DataRequests.AsNoTracking().SingleOrDefaultAsync(r => r.RecordKey == key && r.UserId == me.UserId, ct) is not { State: RequestState.Open } seen ? "not-found"
            : await ChangeAsync(me.UserId, seen, Convert.ToBase64String(seen.RowVersion), StepCode.Withdrawn, RequestState.Withdrawn, null, null, ct);
    }

    /// <summary>A copy of everything about the person, at once (GDPR Art. 15 and 20). It is logged as a closed request.</summary>
    public async Task<byte[]> CopyAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var data = await personal.ExportAsync(me.SubjectId, ct);
        await session.RunAsync(
            async t =>
            {
                await session.JoinAsync(db, t);
                db.ChangeTracker.Clear();
                var request = new DataRequest { Id = SequentialId.Create(clock.GetUtcNow()), RecordKey = await keys.NextAsync("PRV", t), SubjectId = me.SubjectId, UserId = me.UserId, RequestType = RequestType.Access, State = RequestState.Closed, ReceivedAt = Now, DueAt = Now, IdentityVerifiedAt = Now, ClosedAt = Now, TrackingTokenHash = RandomNumberGenerator.GetBytes(32) };
                db.DataRequests.Add(request);
                Step(request, StepCode.Received, me.UserId);
                Step(request, StepCode.Identity, me.UserId);
                Step(request, StepCode.Answered, me.UserId);
                await db.SaveChangesAsync(t);
                await audit.WriteAsync(new AuditEvent("privacy.copy", RecordType, request.Id) { ActorUserId = me.UserId, Purpose = RequestType.Access }, t);
            },
            ct);
        return JsonSerializer.SerializeToUtf8Bytes(new { CreatedAt = Now, Note = "All personal data that VMS holds about you. Audit entries hold no values and are not part of it.", Tables = data }, Indented);
    }

    /// <summary>The live status for the tracking link. It holds no personal data.</summary>
    public async Task<object?> TrackAsync(Guid id, string? token, CancellationToken ct)
    {
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String((token ?? string.Empty).Replace('-', '+').Replace('_', '/').PadRight(((token?.Length ?? 0) + 3) / 4 * 4, '='));
        }
        catch (FormatException)
        {
            return null;
        }

        if (await db.DataRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct) is not { } r || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes), r.TrackingTokenHash))
        {
            return null;
        }

        return new { Key = r.RecordKey, TypeName = RequestType.Name(r.RequestType), Label = RequestState.Label(r.State), r.ReceivedAt, r.DueAt, r.ClosedAt, Steps = await StepsAsync(r.Id, null, ct) };
    }

    public async Task<object> ListAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var rows = await db.DataRequests.AsNoTracking().Where(r => r.RequestType != RequestType.Access).OrderBy(r => r.State != RequestState.Open && r.State != RequestState.Verifying).ThenBy(r => r.DueAt).ToListAsync(ct);
        await AuditReadAsync(me, "privacy.list", null, ct);
        return new
        {
            Now,
            Kpis = await KpisAsync(ct),
            Requests = rows.Take(500).Select(r => new { Key = r.RecordKey, TypeName = RequestType.Name(r.RequestType), r.State, Label = RequestState.Label(r.State), r.ReceivedAt, r.DueAt, r.ClosedAt }),
        };
    }

    public async Task<object?> ReadAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await db.DataRequests.AsNoTracking().SingleOrDefaultAsync(r => r.RecordKey == key && r.RequestType != RequestType.Access, ct) is not { } r)
        {
            return null;
        }

        var process = await permissions.CanAsync(me.UserId, "privacy.process", ct);
        var verify = await permissions.CanAsync(me.UserId, "privacy.verify", ct);
        var deletion = r.RequestType == RequestType.Deletion;
        var vendor = await profiles.OfUserAsync(r.UserId, ct);
        var openJobs = vendor is null ? 0 : (await work.WorkingAsync([vendor.VendorId], ct)).Count;
        var openInvoices = vendor is null ? 0 : await invoices.OpenOfVendorAsync(vendor.VendorId, ct);
        var all = new HashSet<DataGroup>(Enum.GetValues<DataGroup>());
        var findings = deletion ? await personal.ScanAsync(r.SubjectId, all, ct) : [];
        var holds = await db.LegalHolds.AsNoTracking().Where(h => h.SubjectId == r.SubjectId).OrderBy(h => h.GroupCode).ToListAsync(ct);
        await AuditReadAsync(me, "privacy.view", r.Id, ct);
        return new
        {
            Key = r.RecordKey,
            r.RequestType,
            TypeName = RequestType.Name(r.RequestType),
            r.State,
            Label = RequestState.Label(r.State),
            r.ReceivedAt,
            r.DueAt,
            r.ClosedAt,
            Requester = vendor is null ? "Account " + r.UserId.ToString("N")[..8] : "Vendor",
            Details = r.DetailsEnc is { } d ? await ReadAsync(d, DetailsPlace(r), ct) : null,
            Answer = r.AnswerEnc is { } a ? await ReadAsync(a, AnswerPlace(r), ct) : null,
            Steps = await StepsAsync(r.Id, me.UserId, ct),
            OpenJobs = openJobs,
            OpenInvoices = openInvoices,
            Data = findings.GroupBy(f => f.Group).Select(g => new { Group = g.Key, Name = Groups.Name(g.Key), Rows = g.Sum(f => f.Rows), Kept = Groups.Kept.Contains(Enum.Parse<DataGroup>(g.Key)) }),
            Holds = holds.Select(h => new { Group = Groups.Name(h.GroupCode), h.HoldUntil }),
            Findings = r.State == RequestState.Verifying ? await personal.ScanAsync(r.SubjectId, Groups.Erased, ct) : null,
            May = new
            {
                Answer = process && !deletion && r.State == RequestState.Open,
                Refuse = process && r.State == RequestState.Open,
                Approve = process && deletion && r.State == RequestState.Open,
                Partners = process && r.State == RequestState.Verifying && !await db.DataRequestSteps.AnyAsync(s => s.DataRequestId == r.Id && s.StepCode == StepCode.Partners, ct),
                Verify = verify && r.State == RequestState.Verifying,
            },
            Version = Convert.ToBase64String(r.RowVersion),
        };
    }

    /// <summary>A correction or restriction is done by hand and answered. Problems: not-found, request-text, changed-elsewhere.</summary>
    public async Task<string?> AnswerAsync(ICurrentUser me, string key, AnswerBody b, bool refuse, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await db.DataRequests.AsNoTracking().SingleOrDefaultAsync(r => r.RecordKey == key, ct) is not { State: RequestState.Open } seen || (!refuse && seen.RequestType == RequestType.Deletion))
        {
            return "not-found";
        }

        var text = b.Text?.Trim() ?? string.Empty;
        return text.Length is < 3 or > 2000 ? "request-text"
            : await ChangeAsync(me.UserId, seen, b.Version, refuse ? StepCode.Refused : StepCode.Answered, refuse ? RequestState.Refused : RequestState.Closed, text, null, ct);
    }

    /// <summary>HR approves and VMS deletes. Groups the law keeps are held. Problems: not-found, privacy-open-items, changed-elsewhere.</summary>
    public async Task<string?> ApproveAsync(ICurrentUser me, string key, string? version, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await db.DataRequests.AsNoTracking().SingleOrDefaultAsync(r => r.RecordKey == key, ct) is not { State: RequestState.Open, RequestType: RequestType.Deletion } seen)
        {
            return "not-found";
        }

        if (version != Convert.ToBase64String(seen.RowVersion))
        {
            return "changed-elsewhere";
        }

        // Jobs and invoices are settled first (financial reconciliation).
        if (await profiles.OfUserAsync(seen.UserId, ct) is { } vendor && ((await work.WorkingAsync([vendor.VendorId], ct)).Count > 0 || await invoices.OpenOfVendorAsync(vendor.VendorId, ct) > 0))
        {
            return "privacy-open-items";
        }

        var address = await contacts.EmailOfAsync(seen.UserId, ct);
        var kept = (await personal.ScanAsync(seen.SubjectId, Groups.Kept, ct)).Select(f => Enum.Parse<DataGroup>(f.Group)).Distinct().ToList();
        var problem = await ChangeAsync(me.UserId, seen, version, StepCode.Approved, RequestState.Open, null, async (row, t) =>
        {
            row.ApprovedByUserId = me.UserId;
            Step(row, StepCode.Classified, me.UserId);
            Step(row, StepCode.Finance, me.UserId);
            foreach (var group in kept)
            {
                db.LegalHolds.Add(new LegalHold { Id = SequentialId.Create(clock.GetUtcNow()), SubjectId = row.SubjectId, GroupCode = group.ToString(), ReasonCode = "law", HoldUntil = DateOnly.FromDateTime(Now).AddMonths(await retention.MonthsAsync(group, t)), SetByUserId = me.UserId, CreatedAt = Now });
            }

            await Task.CompletedTask;
        }, ct);
        if (problem is not null)
        {
            return problem;
        }

        // The keys go first, so that an interrupted deletion leaves nothing readable.
        await EraseAsync(seen.SubjectId, seen.UserId, Groups.Erased, me.UserId, seen.Id, ct);
        var after = await db.DataRequests.AsNoTracking().SingleAsync(r => r.Id == seen.Id, ct);
        await ChangeAsync(me.UserId, after, Convert.ToBase64String(after.RowVersion), StepCode.Deleted, RequestState.Verifying, null, null, ct);
        if (address is not null)
        {
            await emails.SendAsync(new EmailMessage(address, "Your data was deleted", $"Your data was deleted ({seen.RecordKey}). Data that the law keeps, such as contracts and invoices, is kept until its date and then deleted. The final confirmation will be shown on your tracking link.\n\nRegards,\nCustomer Success Team"), ct);
        }

        return null;
    }

    /// <summary>Connected systems and other controllers were told to delete.</summary>
    public async Task<string?> PartnersAsync(ICurrentUser me, string key, StepBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        return await db.DataRequests.AsNoTracking().SingleOrDefaultAsync(r => r.RecordKey == key, ct) is not { State: RequestState.Verifying } seen ? "not-found"
            : await db.DataRequestSteps.AnyAsync(s => s.DataRequestId == seen.Id && s.StepCode == StepCode.Partners, ct) ? "changed-elsewhere"
            : await ChangeAsync(me.UserId, seen, b.Version, StepCode.Partners, RequestState.Verifying, null, null, ct);
    }

    /// <summary>A second person checks that nothing readable is left (PRV-06). Problems: not-found, privacy-same-person, privacy-findings, changed-elsewhere.</summary>
    public async Task<string?> VerifyAsync(ICurrentUser me, string key, string? version, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await db.DataRequests.AsNoTracking().SingleOrDefaultAsync(r => r.RecordKey == key, ct) is not { State: RequestState.Verifying } seen)
        {
            return "not-found";
        }

        if (seen.ApprovedByUserId == me.UserId)
        {
            return "privacy-same-person";
        }

        var findings = await personal.ScanAsync(seen.SubjectId, Groups.Erased, ct);
        foreach (var group in Groups.Erased)
        {
            if (await subjectKeys.FindAsync(seen.SubjectId, group, ct) is not null)
            {
                findings = [.. findings, new Finding("keys.SubjectKey", group.ToString(), 1)];
            }
        }

        if (findings.Count > 0)
        {
            await session.RunAsync(
                async t =>
                {
                    await session.JoinAsync(db, t);
                    db.ChangeTracker.Clear();
                    db.DataRequestSteps.Add(new DataRequestStep { Id = SequentialId.Create(clock.GetUtcNow()), DataRequestId = seen.Id, StepCode = StepCode.Verified, State = "Failed", DoneAt = Now, ByUserId = me.UserId, ResultCode = findings.Sum(f => f.Rows).ToString(System.Globalization.CultureInfo.InvariantCulture) });
                    await db.SaveChangesAsync(t);
                },
                ct);
            return "privacy-findings";
        }

        var held = await db.LegalHolds.AnyAsync(h => h.SubjectId == seen.SubjectId, ct);
        return await ChangeAsync(me.UserId, seen, version, StepCode.Verified, RequestState.Closed, null, async (row, t) =>
        {
            row.VerifiedByUserId = me.UserId;
            if (!held)
            {
                await db.Subjects.Where(s => s.Id == row.SubjectId).ExecuteUpdateAsync(u => u.SetProperty(s => s.ErasedAt, Now), t);
            }
        }, ct);
    }

    /// <summary>Keys first, then rows and files, then the account. Also used by the retention run.</summary>
    internal async Task EraseAsync(Guid subjectId, Guid? userId, IReadOnlySet<DataGroup> groups, Guid by, Guid? requestId, CancellationToken ct)
    {
        foreach (var group in groups)
        {
            await subjectKeys.DestroyAsync(subjectId, group, by, requestId, ct);
        }

        await personal.EraseAsync(subjectId, groups, ct);
        foreach (var step in steps)
        {
            await step.EraseAsync(subjectId, userId, groups, ct);
        }

        await session.RunAsync(t => audit.WriteAsync(new AuditEvent("privacy.erase", "privacy.Subject", subjectId) { ActorUserId = by, FieldGroups = string.Join(',', groups) }, t), ct);
    }

    private static readonly JsonSerializerOptions Indented = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private static PiiLocation DetailsPlace(DataRequest r) => new("privacy.DataRequest", "DetailsEnc", r.Id, r.SubjectId, DataGroup.Communication);

    private static PiiLocation AnswerPlace(DataRequest r) => new("privacy.DataRequest", "AnswerEnc", r.Id, r.SubjectId, DataGroup.Communication);

    private void Step(DataRequest r, string code, Guid? by, string? result = null) =>
        db.DataRequestSteps.Add(new DataRequestStep { Id = SequentialId.Create(clock.GetUtcNow()), DataRequestId = r.Id, StepCode = code, State = "Done", DoneAt = Now, ByUserId = by, ResultCode = result });

    private async Task<string> ReadAsync(EncryptedValue value, PiiLocation place, CancellationToken ct)
    {
        try
        {
            return value.Data.Length == 0 ? PersonalData.Deleted : await pii.UnprotectAsync(value, place, ct);
        }
        catch (PiiUnavailableException)
        {
            return PersonalData.Deleted;
        }
    }

    private async Task<List<object>> StepsAsync(Guid id, Guid? reader, CancellationToken ct)
    {
        var rows = await db.DataRequestSteps.AsNoTracking().Where(s => s.DataRequestId == id && s.State == "Done").OrderBy(s => s.DoneAt).ThenBy(s => s.Id).ToListAsync(ct);
        var names = reader is { } r ? await people.NamesAsync(r, [.. rows.Where(s => s.ByUserId is not null).Select(s => s.ByUserId!.Value).Distinct()], ct) : new Dictionary<Guid, string>();
        return [.. rows.Select(s => (object)new { Step = StepCode.Label(s.StepCode), s.DoneAt, By = s.ByUserId is { } u ? names.GetValueOrDefault(u) : null })];
    }

    private async Task<string?> ChangeAsync(Guid by, DataRequest seen, string? version, string step, string state, string? answer, Func<DataRequest, CancellationToken, Task>? change, CancellationToken ct)
    {
        string? problem = null;
        await session.RunAsync(
            async t =>
            {
                await session.JoinAsync(db, t);
                db.ChangeTracker.Clear();
                var row = await db.DataRequests.FromSql($"SELECT * FROM [privacy].[DataRequest] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {seen.Id}").SingleAsync(t);
                if (row.State != seen.State || version != Convert.ToBase64String(row.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                row.State = state;
                if (state is RequestState.Closed or RequestState.Refused or RequestState.Withdrawn)
                {
                    row.ClosedAt = Now;
                }

                if (answer is not null)
                {
                    row.AnswerEnc = await pii.ProtectAsync(answer, AnswerPlace(row), t);
                }

                // Steps that the change adds come first, so that the order reads as it happened.
                if (change is not null)
                {
                    await change(row, t);
                }

                Step(row, step, by);

                db.Entry(row).Property(x => x.State).IsModified = true;
                await db.SaveChangesAsync(t);
                await audit.WriteAsync(new AuditEvent("privacy." + step, RecordType, row.Id) { ActorUserId = by }, t);
            },
            ct);
        return problem;
    }

    /// <summary>The ten deletion KPIs of the document (PRV-05).</summary>
    private async Task<object> KpisAsync(CancellationToken ct)
    {
        var all = await db.DataRequests.AsNoTracking().Where(r => r.RequestType == RequestType.Deletion).Select(r => new { r.Id, r.State, r.ReceivedAt, r.DueAt, r.ClosedAt }).ToListAsync(ct);
        var ids = all.Select(r => r.Id).ToList();
        var stepRows = await db.DataRequestSteps.AsNoTracking().Where(s => ids.Contains(s.DataRequestId)).Select(s => new { s.DataRequestId, s.StepCode, s.State }).ToListAsync(ct);
        var closed = all.Where(r => r.State == RequestState.Closed).ToList();
        var deleted = all.Where(r => stepRows.Exists(s => s.DataRequestId == r.Id && s.StepCode == StepCode.Deleted)).ToList();
        double? Pct(int part, int whole) => whole == 0 ? null : Math.Round(part * 100.0 / whole, 1);
        var heldGroups = await db.LegalHolds.CountAsync(ct);
        var firstTime = closed.Count(r => !stepRows.Exists(s => s.DataRequestId == r.Id && s.StepCode == StepCode.Verified && s.State == "Failed"));
        return new object[]
        {
            new { Name = "Deletion request turnaround time", Value = closed.Count == 0 ? null : (double?)Math.Round(closed.Average(r => (r.ClosedAt!.Value - r.ReceivedAt).TotalDays), 1), Unit = "days" },
            new { Name = "SLA compliance rate (30 days)", Value = Pct(closed.Count(r => r.ClosedAt <= r.DueAt), closed.Count), Unit = "%" },
            new { Name = "Unauthorized deletion attempts detected (refused)", Value = (double?)all.Count(r => r.State == RequestState.Refused), Unit = "requests" },
            new { Name = "Data deletion accuracy rate (passed the first check)", Value = Pct(firstTime, closed.Count), Unit = "%" },
            new { Name = "Data retention exception rate (groups held by law)", Value = Pct(heldGroups, heldGroups + (deleted.Count * Groups.Erased.Count)), Unit = "%" },
            new { Name = "Backup deletion lag time", Value = (double?)30, Unit = "days until the key backups expire" },
            new { Name = "Third-party deletion compliance rate", Value = Pct(deleted.Count(r => stepRows.Exists(s => s.DataRequestId == r.Id && s.StepCode == StepCode.Partners)), deleted.Count), Unit = "%" },
            new { Name = "Anonymization effectiveness (no readable data left)", Value = Pct(closed.Count(r => deleted.Exists(d => d.Id == r.Id)), deleted.Count(r => r.State == RequestState.Closed || r.State == RequestState.Verifying)), Unit = "%" },
            new { Name = "Compliance audit pass rate (audit chain intact)", Value = (double?)((await audit.CheckAsync(ct)).IsIntact ? 100 : 0), Unit = "%" },
            new { Name = "Drop-off rate during exit", Value = Pct(all.Count(r => r.State == RequestState.Withdrawn), all.Count), Unit = "%" },
        };
    }

    private Task AuditReadAsync(ICurrentUser me, string action, Guid? id, CancellationToken ct) => session.RunAsync(t => audit.WriteAsync(new AuditEvent(action, RecordType, id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Communication) }, t), ct);
}
