using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Onboarding.Data;
using Vms.Onboarding.Domain;
using Vms.Security;
using Vms.Shared;

namespace Vms.Onboarding.Application;

/// <summary>Tests, results, ratings and the help of AI for reviewers.</summary>
public sealed partial class Applications
{
    public const string AiConsent = "ai-review";
    private const string AssessmentType = "onboarding.Assessment";
    private const string TestType = "onboarding.TestFile";
    private static readonly string[] AiPurposes = ["AI-02", "AI-03", "AI-04"];

    // ---------- test files ----------
    public async Task<object> TestsAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var mine = await units.OfAsync(me.UserId, "BuHead", ct);
        var all = await units.ListAsync(ct);
        var rows = await db.TestFiles.AsNoTracking().Where(t => mine.Contains(t.BusinessUnitId)).OrderBy(t => t.ServiceCode).ThenBy(t => t.Name).ToListAsync(ct);
        return new
        {
            Units = all.Where(u => mine.Contains(u.Id)),
            Services = lists.Get("services"),
            Tests = rows.Select(t => new { t.Id, t.Name, Service = ServiceName(t.ServiceCode), Unit = all.FirstOrDefault(u => u.Id == t.BusinessUnitId)?.Name, t.VersionNo, t.AttemptCount, t.ActiveFrom, t.RetiredAt }),
        };
    }

    /// <summary>Problems: name, choose, or a file problem.</summary>
    public async Task<string?> AddTestAsync(ICurrentUser me, string? name, string? service, Guid unit, string fileName, byte[] content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var clean = name?.Trim() ?? string.Empty;
        if (clean.Length is 0 or > 100)
        {
            return "name";
        }

        if (lists.Get("services").All(s => s.Code != service) || !(await units.OfAsync(me.UserId, "BuHead", ct)).Contains(unit))
        {
            return "choose";
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        var saved = await documents.SaveAsync(new NewDocument(TestType, id, WellKnown.OrganizationSubject, DocumentKind.TestFile, fileName, content, me.UserId), ct);
        if (saved.Problem is not null)
        {
            return saved.Problem == "file-type" ? "test-type" : saved.Problem;
        }

        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var version = await db.TestFiles.Where(t => t.BusinessUnitId == unit && t.ServiceCode == service && t.Name == clean).MaxAsync(t => (int?)t.VersionNo, token) ?? 0;
                db.TestFiles.Add(new TestFile { Id = id, ServiceCode = service!, BusinessUnitId = unit, Name = clean, DocumentId = saved.Id!.Value, VersionNo = version + 1, ActiveFrom = Now });
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("test.add", TestType, id) { ActorUserId = me.UserId, Purpose = service }, token);
            },
            ct);
        return null;
    }

    public async Task<bool> RetireTestAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var mine = await units.OfAsync(me.UserId, "BuHead", ct);
        var done = 0;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var now = Now;
                done = await db.TestFiles.Where(t => t.Id == id && mine.Contains(t.BusinessUnitId) && t.RetiredAt == null).ExecuteUpdateAsync(u => u.SetProperty(t => t.RetiredAt, now), token);
                if (done > 0)
                {
                    await audit.WriteAsync(new AuditEvent("test.retire", TestType, id) { ActorUserId = me.UserId }, token);
                }
            },
            ct);
        return done > 0;
    }

    public async Task<(string FileName, byte[] Content)?> TestAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var mine = await units.OfAsync(me.UserId, "BuHead", ct);
        return await db.TestFiles.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id && mine.Contains(t.BusinessUnitId), ct) is { } test ? await OpenAsync(me, test.DocumentId, WellKnown.OrganizationSubject, ct) : null;
    }

    // ---------- the vendor ----------
    public async Task<object> MyAssessmentsAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var rows = await (from s in db.Assessments.AsNoTracking()
                          join a in db.Applications.AsNoTracking() on s.ApplicationId equals a.Id
                          join t in db.TestFiles.AsNoTracking() on s.TestFileId equals t.Id
                          where a.UserId == me.UserId
                          orderby s.AssignedAt descending
                          select new { S = s, A = a, Test = t.Name }).ToListAsync(ct);
        var result = new List<object>();
        foreach (var r in rows)
        {
            var file = r.S.SubmissionDocumentId is { } d ? (await documents.FindAsync(d, me.SubjectId, ct))?.FileName : null;
            var open = r.S.SubmittedAt is null && r.A.State == AppState.AssessmentAssigned;
            result.Add(new
            {
                r.S.Id,
                Key = r.A.RecordKey,
                Service = ServiceName(r.A.ServiceCode),
                r.Test,
                r.S.AssignedAt,
                Due = r.S.DueAt,
                Open = open,
                Late = open && r.S.DueAt < Now,
                File = file,

                // Only the status (VM-036).
                Status = r.S.ResultCode switch { "pass" => "Passed", "fail" => "Not passed", _ => r.S.SubmittedAt is not null ? "Sent, in review" : open ? "To do" : "Closed" },
                Corrections = r.S.CorrectionsDocumentId is not null && r.S.ResultCode == "fail",
            });
        }

        return result;
    }

    public async Task<(string FileName, byte[] Content)?> MyFileAsync(ICurrentUser me, Guid id, string kind, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await MineAsync(me, id, ct) is not { } s)
        {
            return null;
        }

        return kind switch
        {
            DocumentKind.TestFile => await OpenAsync(me, await db.TestFiles.Where(t => t.Id == s.TestFileId).Select(t => t.DocumentId).SingleAsync(ct), WellKnown.OrganizationSubject, ct),
            DocumentKind.TestResult when s.SubmissionDocumentId is { } d => await OpenAsync(me, d, me.SubjectId, ct),
            DocumentKind.Corrections when s is { CorrectionsDocumentId: { } c, ResultCode: "fail" } => await OpenAsync(me, c, me.SubjectId, ct),
            _ => null,
        };
    }

    /// <summary>Stores the result. It can be replaced until it is sent.</summary>
    public async Task<string?> UploadResultAsync(ICurrentUser me, Guid id, string fileName, byte[] content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (!await IsOpenAsync(me, id, ct))
        {
            return "not-found";
        }

        var saved = await documents.SaveAsync(new NewDocument(AssessmentType, id, me.SubjectId, DocumentKind.TestResult, fileName, content, me.UserId), ct);
        if (saved.Problem is not null)
        {
            return saved.Problem == "file-type" ? "test-type" : saved.Problem;
        }

        Guid? remove = saved.Id;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var row = await LockAssessmentAsync(id, token);
                if (row is { SubmittedAt: null, ResultCode: null })
                {
                    remove = row.SubmissionDocumentId;
                    row.SubmissionDocumentId = saved.Id;
                    await db.SaveChangesAsync(token);
                }
            },
            ct);
        if (remove is { } old)
        {
            // The earlier file, or this one when the result was sent in the meantime.
            await documents.RemoveAsync(old, me.SubjectId, me.UserId, ct);
        }

        return remove == saved.Id ? "not-found" : null;
    }

    public async Task<string?> SendResultAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        string? problem = "not-found";
        if (await MineAsync(me, id, ct) is not { } seen)
        {
            return problem;
        }

        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var row = await LockAsync(seen.ApplicationId, token);
                var s = await LockAssessmentAsync(id, token);
                if (row is null || s is not { SubmittedAt: null, ResultCode: null } || Flow.Find(row.State, "submit-test") is null)
                {
                    return;
                }

                if (s.SubmissionDocumentId is null)
                {
                    problem = "no-result";
                    return;
                }

                s.SubmittedAt = Now;
                await MoveAsync(row, "submit-test", me.UserId, token);
                problem = null;
            },
            ct);
        if (problem is null && (await db.Applications.AsNoTracking().SingleAsync(a => a.Id == seen.ApplicationId, ct)) is { BusinessUnitId: { } unit } done)
        {
            foreach (var email in await units.EmailsAsync(unit, "BuHead", ct))
            {
                await emails.SendAsync(new EmailMessage(email, "Assessment submitted", $"An assessment for {ServiceName(done.ServiceCode)} was submitted. Please review it: {contacts.WebAddress}/applications/{done.RecordKey}\n\nVendor Management Team"), ct);
            }
        }

        return problem;
    }

    // ---------- the BU Head ----------
    /// <summary>Gives a test to an application that has none, or moves the due date.</summary>
    public async Task<string?> ChangeTestAsync(ICurrentUser me, string key, Guid? testFileId, DateOnly? dueOn, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await VisibleAsync(me, key, ct) is not { } seen || !await IsMyBuAsync(me, seen, ct))
        {
            return "not-found";
        }

        if (dueOn is not { } day || day <= DateOnly.FromDateTime(Now) || day > DateOnly.FromDateTime(Now).AddDays(90))
        {
            return "due";
        }

        string? problem = "not-found";
        var due = day.ToDateTime(new TimeOnly(18, 29, 59), DateTimeKind.Utc);
        ApplicationRecord? done = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var row = await LockAsync(seen.Id, token);
                if (row is not { State: AppState.AssessmentAssigned })
                {
                    return;
                }

                if (await db.Assessments.SingleOrDefaultAsync(s => s.ApplicationId == row.Id && s.ResultCode == null, token) is { } s)
                {
                    s.DueAt = due;
                }
                else if (!await AssignAsync(me, row, testFileId, due, token))
                {
                    problem = "test-choose";
                    return;
                }

                row.DueAt = due;
                await db.SaveChangesAsync(token);
                await reminders.CancelAsync(RecordType, row.Id, token);
                await reminders.PlanAsync(ReminderTest, RecordType, row.Id, due, token);
                await audit.WriteAsync(new AuditEvent("application.test-date", RecordType, row.Id) { ActorUserId = me.UserId }, token);
                problem = null;
                done = row;
            },
            ct);
        if (done is not null)
        {
            await TellAsync(done, "bu-assess", string.Empty, ct);
        }

        return problem;
    }

    /// <summary>An Excel list of corrections for a test that is not passed.</summary>
    public async Task<string?> AddCorrectionsAsync(ICurrentUser me, string key, string fileName, byte[] content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await VisibleAsync(me, key, ct) is not { State: AppState.AssessmentReview } row || !await IsMyBuAsync(me, row, ct) || await CurrentAsync(row.Id, ct) is not { } s)
        {
            return "not-found";
        }

        var saved = await documents.SaveAsync(new NewDocument(AssessmentType, s.Id, row.SubjectId, DocumentKind.Corrections, fileName, content, me.UserId), ct);
        if (saved.Problem is not null)
        {
            return saved.Problem == "file-type" ? "excel-type" : saved.Problem;
        }

        Guid? old = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var locked = (await LockAssessmentAsync(s.Id, token))!;
                old = locked.CorrectionsDocumentId;
                locked.CorrectionsDocumentId = saved.Id;
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("application.corrections", AssessmentType, s.Id) { ActorUserId = me.UserId }, token);
            },
            ct);
        if (old is { } o)
        {
            await documents.RemoveAsync(o, row.SubjectId, me.UserId, ct);
        }

        return null;
    }

    // ---------- AI ----------
    /// <summary>Problems: not-found, not-allowed, no-consent, ai-off, ai-limit, already, no-text.</summary>
    public async Task<string?> AskAiAsync(ICurrentUser me, string key, string purpose, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (!AiPurposes.Contains(purpose) || await VisibleAsync(me, key, ct) is not { } row)
        {
            return "not-found";
        }

        if (!await MayAskAsync(me, row, purpose, ct))
        {
            return "not-allowed";
        }

        if (!await consents.HasAsync(row.SubjectId, AiConsent, ct))
        {
            return "ai-not-allowed";
        }

        if (await assistant.LatestAsync(RecordType, row.Id, purpose, ct) is { Answer.State: "Requested" })
        {
            return "already";
        }

        var input = new Dictionary<string, string>();
        if (purpose == "AI-04")
        {
            if (await CurrentAsync(row.Id, ct) is not { SubmissionDocumentId: { } result } s)
            {
                return "no-text";
            }

            var test = await db.TestFiles.Where(t => t.Id == s.TestFileId).Select(t => t.DocumentId).SingleAsync(ct);
            var testText = await documents.TextAsync(test, WellKnown.OrganizationSubject, me.UserId, purpose, ct);
            var resultText = await documents.TextAsync(result, row.SubjectId, me.UserId, purpose, ct);
            var rated = parameters.For(row.ServiceCode).SelectMany(p => p.Parameters).ToList();
            if (testText is null || resultText is null)
            {
                return "no-text";
            }

            input["testText"] = testText;
            input["resultText"] = await details.WithoutIdentityAsync(row.VendorId, resultText, ct);
            input["parameters"] = string.Join("; ", rated.Select(p => p.Code + "=" + p.Name.Replace(';', ',')));
        }
        else
        {
            input["professional"] = await details.ProfessionalAsync(row.VendorId, ct);
            if (purpose == "AI-03")
            {
                input["service"] = ServiceName(row.ServiceCode);
            }
        }

        return (await assistant.StartAsync(new AssistRequest(purpose, RecordType, row.Id, row.SubjectId, me.UserId, input), ct)).Problem;
    }

    /// <summary>The reviewer says whether the suggestion was of use. It changes nothing about the application.</summary>
    public async Task<string?> JudgeAiAsync(ICurrentUser me, string key, string purpose, bool useful, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (!AiPurposes.Contains(purpose) || await VisibleAsync(me, key, ct) is not { } row || !await MayAskAsync(me, row, purpose, ct) || await assistant.LatestAsync(RecordType, row.Id, purpose, ct) is not { Answer.State: "Ready" } latest)
        {
            return "not-found";
        }

        await assistant.DecideAsync(latest.Id, row.SubjectId, me.UserId, useful ? "Accepted" : "Rejected", [], ct);
        return null;
    }

    private static PiiLocation RemarksPlace(Assessment s) => new(AssessmentType, "RemarksEnc", s.Id, s.SubjectId, DataGroup.Communication);

    private static Dictionary<string, int> Ratings(string? text) =>
        (text ?? string.Empty).Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=')).Where(p => p.Length == 2 && p[1].Trim() is "1" or "2" or "3" or "4" or "5")
            .GroupBy(p => p[0].Trim()).ToDictionary(g => g.Key, g => int.Parse(g.First()[1], CultureInfo.InvariantCulture));

    private async Task<(string FileName, byte[] Content)?> OpenAsync(ICurrentUser me, Guid document, Guid subject, CancellationToken ct) =>
        await documents.FindAsync(document, subject, ct) is { } info && await documents.OpenAsync(document, subject, me.UserId, "assessment", ct) is { } content ? (info.FileName, content) : null;

    private Task<Assessment?> MineAsync(ICurrentUser me, Guid id, CancellationToken ct) =>
        (from s in db.Assessments.AsNoTracking() join a in db.Applications.AsNoTracking() on s.ApplicationId equals a.Id where s.Id == id && a.UserId == me.UserId select s).SingleOrDefaultAsync(ct);

    private async Task<bool> IsOpenAsync(ICurrentUser me, Guid id, CancellationToken ct) =>
        await MineAsync(me, id, ct) is { SubmittedAt: null, ResultCode: null } s && await db.Applications.AnyAsync(a => a.Id == s.ApplicationId && a.State == AppState.AssessmentAssigned, ct);

    private Task<Assessment?> LockAssessmentAsync(Guid id, CancellationToken ct) => db.Assessments.FromSql($"SELECT * FROM [onboarding].[Assessment] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}").SingleOrDefaultAsync(ct);

    private Task<Assessment?> CurrentAsync(Guid application, CancellationToken ct) => db.Assessments.AsNoTracking().Where(s => s.ApplicationId == application).OrderByDescending(s => s.AssignedAt).FirstOrDefaultAsync(ct);

    private async Task<bool> IsMyBuAsync(ICurrentUser me, ApplicationRecord row, CancellationToken ct) =>
        await MayAsync(me, "applications.bu", ct) && row.BusinessUnitId is { } unit && (await units.OfAsync(me.UserId, "BuHead", ct)).Contains(unit);

    private async Task<bool> MayAskAsync(ICurrentUser me, ApplicationRecord row, string purpose, CancellationToken ct) =>
        await IsMyBuAsync(me, row, ct) || (purpose == "AI-02" && await MayAsync(me, "applications.hr", ct));

    private async Task<object> TestsForAsync(ApplicationRecord row, CancellationToken ct) =>
        await db.TestFiles.AsNoTracking().Where(t => t.BusinessUnitId == row.BusinessUnitId && t.ServiceCode == row.ServiceCode && t.RetiredAt == null).OrderBy(t => t.Name).Select(t => new { t.Id, t.Name, t.VersionNo }).ToListAsync(ct);

    private async Task<bool> AssignAsync(ICurrentUser me, ApplicationRecord row, Guid? testFileId, DateTime due, CancellationToken ct)
    {
        var test = await db.TestFiles.SingleOrDefaultAsync(t => t.Id == testFileId && t.BusinessUnitId == row.BusinessUnitId && t.ServiceCode == row.ServiceCode && t.RetiredAt == null, ct);
        if (test is null)
        {
            return false;
        }

        test.AttemptCount++;
        db.Assessments.Add(new Assessment { Id = SequentialId.Create(clock.GetUtcNow()), ApplicationId = row.Id, SubjectId = row.SubjectId, TestFileId = test.Id, AssignedByUserId = me.UserId, AssignedAt = Now, DueAt = due });
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Ratings and remarks with the decision. To pass, every parameter of one process is rated.</summary>
    private async Task<string?> SaveResultAsync(ICurrentUser me, ApplicationRecord row, Decision d, string reason, CancellationToken ct)
    {
        var s = await CurrentAsync(row.Id, ct) is { } seen ? await LockAssessmentAsync(seen.Id, ct) : null;
        if (s is not { ResultCode: null })
        {
            return "not-found";
        }

        var processes = parameters.For(row.ServiceCode);
        var process = processes.FirstOrDefault(p => p.Code == d.Process) ?? (processes.Count == 1 ? processes[0] : null);
        var ratings = d.Ratings ?? new Dictionary<string, int>();
        var known = process?.Parameters.Select(p => p.Code).ToHashSet() ?? [];
        if (ratings.Any(r => !known.Contains(r.Key) || r.Value is < 1 or > 5) || (d.Action == "bu-pass" && processes.Count > 0 && (process is null || ratings.Count != known.Count)))
        {
            return "ratings";
        }

        var remarks = d.Remarks?.Trim() ?? string.Empty;
        if (remarks.Length > 2000)
        {
            return "note";
        }

        s.ResultCode = d.Action == "bu-pass" ? "pass" : "fail";
        s.DecidedByUserId = me.UserId;
        s.DecidedAt = Now;
        var text = remarks.Length > 0 ? remarks : reason;
        s.RemarksEnc = text.Length == 0 ? null : await pii.ProtectAsync(text, RemarksPlace(s), ct);
        db.Ratings.AddRange(ratings.Select(r => new AssessmentRating { Id = SequentialId.Create(clock.GetUtcNow()), AssessmentId = s.Id, SubjectId = s.SubjectId, ParameterCode = r.Key, Rating = (byte)r.Value }));
        await db.SaveChangesAsync(ct);

        // What became of the suggested ratings is written down with the suggestion.
        if (await assistant.LatestAsync(RecordType, row.Id, "AI-04", ct) is { Answer.State: "Ready" } ai)
        {
            var suggested = Ratings(ai.Answer.Values.FirstOrDefault(v => v.Field == "ratings")?.Value);
            var changed = ratings.Where(r => suggested.GetValueOrDefault(r.Key) != r.Value).Select(r => r.Key).ToList();
            await assistant.DecideAsync(ai.Id, row.SubjectId, me.UserId, ratings.Count == 0 ? "Rejected" : changed.Count == 0 ? "Accepted" : "Changed", changed, ct);
        }

        return null;
    }

    private async Task<object?> AssessmentAsync(ICurrentUser me, ApplicationRecord row, CancellationToken ct)
    {
        if (await CurrentAsync(row.Id, ct) is not { } s)
        {
            return row.State == AppState.AssessmentAssigned && await IsMyBuAsync(me, row, ct) ? new { Missing = true, Tests = await TestsForAsync(row, ct) } : null;
        }

        var result = await permissions.FieldAsync(me.UserId, "VM-036", ct) is 'F' or 'E' or 'V';
        var files = await permissions.FieldAsync(me.UserId, "VM-035", ct) is 'F' or 'E' or 'V';
        var ratings = result ? await db.Ratings.AsNoTracking().Where(r => r.AssessmentId == s.Id).ToListAsync(ct) : [];
        var names = parameters.For(row.ServiceCode).SelectMany(p => p.Parameters).ToDictionary(p => p.Code, p => p.Name);
        return new
        {
            Missing = false,
            Test = await db.TestFiles.Where(t => t.Id == s.TestFileId).Select(t => t.Name).SingleAsync(ct),
            s.AssignedAt,
            Due = s.DueAt,
            s.SubmittedAt,
            Files = files ? new[] { (DocumentKind.TestFile, "Test file", true), (DocumentKind.TestResult, "Result of the vendor", s.SubmittedAt is not null), (DocumentKind.Corrections, "Corrections", s.CorrectionsDocumentId is not null) }.Where(f => f.Item3).Select(f => new { Kind = f.Item1, Label = f.Item2 }) : [],
            Result = result ? s.ResultCode : null,
            Remarks = result && s.RemarksEnc is not null ? await pii.UnprotectAsync(s.RemarksEnc, RemarksPlace(s), ct) : null,
            Ratings = ratings.OrderBy(r => r.ParameterCode, StringComparer.Ordinal).Select(r => new { Name = names.GetValueOrDefault(r.ParameterCode, r.ParameterCode), r.Rating }),
            Processes = row.State == AppState.AssessmentReview && await IsMyBuAsync(me, row, ct) ? parameters.For(row.ServiceCode) : null,
            MayExtend = row.State == AppState.AssessmentAssigned && await IsMyBuAsync(me, row, ct),
        };
    }

    private async Task<(string FileName, byte[] Content)?> AssessmentFileAsync(ICurrentUser me, ApplicationRecord row, string kind, CancellationToken ct)
    {
        if (await permissions.FieldAsync(me.UserId, "VM-035", ct) is not ('F' or 'E' or 'V') || await CurrentAsync(row.Id, ct) is not { } s)
        {
            return null;
        }

        return kind switch
        {
            DocumentKind.TestFile => await OpenAsync(me, await db.TestFiles.Where(t => t.Id == s.TestFileId).Select(t => t.DocumentId).SingleAsync(ct), WellKnown.OrganizationSubject, ct),
            DocumentKind.TestResult when s is { SubmissionDocumentId: { } d, SubmittedAt: not null } => await OpenAsync(me, d, row.SubjectId, ct),
            DocumentKind.Corrections when s.CorrectionsDocumentId is { } c => await OpenAsync(me, c, row.SubjectId, ct),
            _ => null,
        };
    }

    /// <summary>Suggestions are shown to the people who may ask for them.</summary>
    private async Task<object?> AiAsync(ICurrentUser me, ApplicationRecord row, CancellationToken ct)
    {
        var mine = new List<object>();
        foreach (var purpose in AiPurposes)
        {
            if (!assistant.IsOn(purpose) || !await MayAskAsync(me, row, purpose, ct) || (purpose == "AI-04" && (await CurrentAsync(row.Id, ct))?.SubmittedAt is null))
            {
                continue;
            }

            var latest = await assistant.LatestAsync(RecordType, row.Id, purpose, ct);
            mine.Add(new
            {
                Purpose = purpose,
                State = latest?.Answer.State,
                Values = latest?.Answer.Values.Where(v => v.Field != "ratings").Select(v => new { v.Field, Value = v.Field == "otherServices" ? string.Join(", ", v.Value.Split(", ").Select(ServiceName)) : v.Value, v.Evidence, v.IsUnsure }),
                Ratings = Ratings(latest?.Answer.Values.FirstOrDefault(v => v.Field == "ratings")?.Value),
            });
        }

        return mine.Count == 0 ? null : new { Allowed = await consents.HasAsync(row.SubjectId, AiConsent, ct), Items = mine };
    }
}
