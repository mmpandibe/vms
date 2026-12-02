using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security;
using Vms.Security.Data;
using Vms.Security.Keys;
using Vms.Shared;
using Vms.Vendors.Data;
using Vms.Vendors.Domain;

namespace Vms.Vendors.Application;

public sealed record FieldChange(string? Name, string? Value);

public sealed record SaveResult(string? Problem, IReadOnlyDictionary<string, string[]>? Errors);

/// <summary>The registration draft. A suggestion becomes a value only when the person accepts or changes it.</summary>
public sealed partial class Registration(VendorsDbContext db, DbSession session, IPiiProtector pii, IAuditLog audit, IDocuments documents, IAssistant assistant, IConsents consents, ISignUpDetails signUp, ICodeLists lists, IQuestionnaires questionnaires, IOnboarding onboarding, ISubjects subjects, IFingerprints fingerprints, RecordKeys keys, IContacts contacts, IEmails emails, Invitations invitations, TimeProvider clock)
{
    public const string RecordType = "vendors.RegistrationDraft";
    public const string ResumePurpose = "AI-01";
    public const string ResumeConsent = "ai-resume";
    private static readonly TimeSpan Keep = TimeSpan.FromDays(90);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<object> ViewAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var kind = await KindAsync(me, ct);
        var (row, draft) = await LoadAsync(me, ct);
        if (row is null && kind.CompanyName is { } firm)
        {
            draft = draft with { Fields = new Dictionary<string, DraftField> { ["companyName"] = new(firm, "typed") } };
        }

        var invited = await invitations.AcceptedAsync(me.UserId, ct);
        var shortForm = invited.Any(i => i.IsShortForm);
        if (row is null && invited.Count > 0 && !draft.Fields.ContainsKey("services"))
        {
            draft = draft with { Fields = new Dictionary<string, DraftField>(draft.Fields) { ["services"] = new(string.Join(", ", invited.Select(i => i.ServiceCode).Distinct()), "typed") } };
        }

        var resume = draft.ResumeId is { } id ? await documents.FindAsync(id, me.SubjectId, ct) : null;
        var answer = draft.SuggestionId is { } s ? await assistant.FindAsync(s, me.SubjectId, ct) : null;
        var open = Open(kind.Kind, draft, answer);
        var tax = row is null ? Tax.Empty : await TaxAsync(row, ct);
        var photo = draft.PhotoId is { } p ? await documents.FindAsync(p, me.SubjectId, ct) : null;
        var panPhoto = draft.PanPhotoId is { } pp ? await documents.FindAsync(pp, me.SubjectId, ct) : null;
        return new
        {
            Submitted = await db.Vendors.AnyAsync(v => v.UserId == me.UserId, ct),
            ShortForm = shortForm,
            Questions = (shortForm ? [] : questionnaires.For(kind.Kind)).Select(q => new { q.Code, q.Questionnaire, q.Number, q.Text, q.Answers, Answer = draft.Answers?.GetValueOrDefault(q.Code) ?? string.Empty }),
            Tax = kind.Country != "IN" ? null : new
            {
                Pan = tax.Pan.Length == 0 ? string.Empty : Masks.Pan(tax.Pan),
                Aadhaar = tax.AadhaarMasked,
                Gstin = tax.Gstin.Length == 0 ? string.Empty : Masks.LastFour(tax.Gstin),
                PanRequired = kind.Kind != "company" && !shortForm,
            },
            Photo = photo?.FileName,
            PanPhoto = panPhoto?.FileName,
            Kind = kind.Kind,
            kind.Country,
            Step = row?.StepCode ?? "resume",
            Version = row is null ? null : Convert.ToBase64String(row.RowVersion),
            Resume = resume is null ? null : new { resume.FileName, resume.SizeBytes },
            AiOn = assistant.IsOn(ResumePurpose),
            AiAllowed = await consents.HasAsync(me.SubjectId, ResumeConsent, ct),
            Reading = answer?.State,
            SuggestionCount = answer?.State is "Ready" ? Shown(kind.Kind, answer).Count() : 0,
            Fields = RegistrationFields.For(kind.Kind).Select(f => new
            {
                f.Name,
                f.IsRequired,
                f.MaxLength,
                f.Section,
                f.Kind,
                f.When,
                Value = draft.Fields.TryGetValue(f.Name, out var v) ? v.Value : string.Empty,
                State = draft.Fields.TryGetValue(f.Name, out var d) ? d.State : open.ContainsKey(f.Name) ? "suggested" : "empty",
                Suggestion = open.TryGetValue(f.Name, out var o) ? new { o.Value, o.Evidence, o.IsUnsure } : null,
                Options = f.List is { } list ? lists.Get(list) : null,
            }),
        };
    }

    /// <summary>Stores the resume. An earlier one is removed, together with its suggestions.</summary>
    public async Task<string?> UploadAsync(ICurrentUser me, string fileName, byte[] content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var (row, _) = await LoadAsync(me, ct);
        row ??= await CreateAsync(me, ct);
        var saved = await documents.SaveAsync(new NewDocument(RecordType, row.Id, me.SubjectId, DocumentKind.Resume, fileName, content, me.UserId), ct);
        if (saved.Problem is not null)
        {
            return saved.Problem;
        }

        Guid? old = null;
        Guid? reading = null;
        await ChangeAsync(
            me,
            null,
            d =>
            {
                (old, reading) = (d.ResumeId, d.SuggestionId);
                return d with { ResumeId = saved.Id, SuggestionId = null };
            },
            "resume",
            "registration.resume",
            ct);
        await DropAsync(me, old, reading, ct);
        return null;
    }

    public async Task RemoveResumeAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        Guid? old = null;
        Guid? reading = null;
        await ChangeAsync(
            me,
            null,
            d =>
            {
                (old, reading) = (d.ResumeId, d.SuggestionId);
                return d with { ResumeId = null, SuggestionId = null };
            },
            "resume",
            "registration.resume-remove",
            ct);
        await DropAsync(me, old, reading, ct);
    }

    public async Task<(string FileName, string ContentType, byte[] Content)?> DownloadAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var (_, draft) = await LoadAsync(me, ct);
        return draft.ResumeId is { } id && await documents.FindAsync(id, me.SubjectId, ct) is { } info && await documents.OpenAsync(id, me.SubjectId, me.UserId, "own-download", ct) is { } content
            ? (info.FileName, info.ContentType, content)
            : null;
    }

    /// <summary>Problems: no-resume, no-consent, no-text, ai-off, ai-limit, already.</summary>
    public async Task<string?> ReadAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var (row, draft) = await LoadAsync(me, ct);
        if (row is null || draft.ResumeId is not { } resume)
        {
            return "no-resume";
        }

        if (!await consents.HasAsync(me.SubjectId, ResumeConsent, ct))
        {
            return "no-consent";
        }

        if (!assistant.IsOn(ResumePurpose))
        {
            return "ai-off";
        }

        if (draft.SuggestionId is { } earlier && await assistant.FindAsync(earlier, me.SubjectId, ct) is { State: "Requested" })
        {
            return "already";
        }

        if (await documents.TextAsync(resume, me.SubjectId, me.UserId, ResumePurpose, ct) is not { } text)
        {
            return "no-text";
        }

        var start = await assistant.StartAsync(new AssistRequest(ResumePurpose, RecordType, row.Id, me.SubjectId, me.UserId, new Dictionary<string, string> { ["resumeText"] = text }), ct);
        if (start.Problem is not null)
        {
            return start.Problem;
        }

        await ChangeAsync(me, null, d => d with { SuggestionId = start.Id }, null, null, ct);
        return null;
    }

    public async Task StopAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var (_, draft) = await LoadAsync(me, ct);
        if (draft.SuggestionId is { } id)
        {
            await assistant.StopAsync(id, me.SubjectId, me.UserId, ct);
        }
    }

    /// <summary>Saves what the person decided. Only the named fields change.</summary>
    public async Task<SaveResult> SaveAsync(ICurrentUser me, string? version, IReadOnlyList<FieldChange> changes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(changes);
        var fields = RegistrationFields.For((await KindAsync(me, ct)).Kind);
        var errors = new Dictionary<string, string[]>();
        var clean = new Dictionary<string, string>();
        foreach (var c in changes)
        {
            var field = fields.SingleOrDefault(f => f.Name == c.Name);
            if (field is null || clean.ContainsKey(field.Name))
            {
                return new SaveResult("failed", null);
            }

            var value = (c.Value ?? string.Empty).Trim();
            clean[field.Name] = field.Kind != "multi" ? value : string.Join(", ", RegistrationFields.Parts(value).Distinct());
            if (RegistrationFields.Problem(field, value, Codes, DateOnly.FromDateTime(Now)) is { } problem)
            {
                errors[field.Name] = [problem];
            }
        }

        if (errors.Count > 0)
        {
            return new SaveResult(null, errors);
        }

        var (_, before) = await LoadAsync(me, ct);
        var answer = before.SuggestionId is { } s ? await assistant.FindAsync(s, me.SubjectId, ct) : null;
        var suggested = answer?.Values.ToDictionary(v => v.Field, v => v.Value) ?? [];
        var saved = await ChangeAsync(
            me,
            version,
            d =>
            {
                var all = new Dictionary<string, DraftField>(d.Fields);
                foreach (var (name, value) in clean)
                {
                    all[name] = new DraftField(value, State(value, d.SuggestionId is null ? null : suggested.GetValueOrDefault(name)));
                }

                return d with { Fields = all };
            },
            "review",
            "registration.save",
            ct);
        if (!saved)
        {
            return new SaveResult("changed-elsewhere", null);
        }

        await CloseSuggestionAsync(me, ct);
        return new SaveResult(null, null);
    }

    /// <summary>Goes on when every suggestion is reviewed and every mandatory field is filled.</summary>
    public async Task<SaveResult> FinishReviewAsync(ICurrentUser me, string? version, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var kind = await KindAsync(me, ct);
        var (_, draft) = await LoadAsync(me, ct);
        var answer = draft.SuggestionId is { } s ? await assistant.FindAsync(s, me.SubjectId, ct) : null;
        var errors = FieldErrors(kind.Kind, draft, answer);

        if (errors.Count > 0)
        {
            return new SaveResult(null, errors);
        }

        return await ChangeAsync(me, version, d => d, "questions", "registration.reviewed", ct) ? new SaveResult(null, null) : new SaveResult("changed-elsewhere", null);
    }

    /// <summary>Removes drafts after 90 days without activity, with their files.</summary>
    public async Task<int> RemoveExpiredAsync(CancellationToken ct)
    {
        var now = Now;
        var old = await db.Drafts.AsNoTracking().Where(d => d.ExpiresAt <= now).Take(100).ToListAsync(ct);
        foreach (var row in old)
        {
            var draft = Parse(await pii.UnprotectAsync(row.DraftEnc, Place(row), ct));
            foreach (var file in new[] { draft.ResumeId, draft.PhotoId, draft.PanPhotoId }.OfType<Guid>())
            {
                await documents.RemoveAsync(file, row.SubjectId, WellKnown.SystemUser, ct);
            }

            await session.RunAsync(
                async token =>
                {
                    await session.JoinAsync(db, token);
                    if (await db.Drafts.Where(d => d.Id == row.Id && d.ExpiresAt <= now).ExecuteDeleteAsync(token) > 0)
                    {
                        await audit.WriteAsync(new AuditEvent("registration.expire", RecordType, row.Id) { ActorUserId = WellKnown.SystemUser }, token);
                    }
                },
                ct);
        }

        return old.Count;
    }

    internal static string State(string value, string? suggested) =>
        suggested is null ? "typed" : value.Length == 0 ? "cleared" : value == suggested ? "accepted" : "changed";

    private static PiiLocation Place(RegistrationDraft row) => new(RecordType, "DraftEnc", row.Id, row.SubjectId, DataGroup.Profile);

    private static Draft Parse(string json) => JsonSerializer.Deserialize<Draft>(json) ?? Draft.Empty;

    /// <summary>Suggestions the person has not decided about. Their own earlier answers are never replaced.</summary>
    private static Dictionary<string, SuggestedValue> Open(string kind, Draft draft, AssistAnswer? answer) =>
        answer is { State: "Ready" } ? Shown(kind, answer).Where(v => !draft.Fields.ContainsKey(v.Field)).ToDictionary(v => v.Field) : [];

    /// <summary>Only suggestions for fields this kind of vendor has.</summary>
    private static IEnumerable<SuggestedValue> Shown(string kind, AssistAnswer answer) =>
        answer.Values.Where(v => RegistrationFields.For(kind).Any(f => f.Name == v.Field));

    private HashSet<string> Codes(string list) => [.. lists.Get(list).Select(i => i.Code)];

    private async Task<SignUpDetails> KindAsync(ICurrentUser me, CancellationToken ct) =>
        await signUp.FindAsync(me.UserId, ct) ?? throw new InvalidOperationException("The account has no sign-up details.");

    private async Task<(RegistrationDraft? Row, Draft Draft)> LoadAsync(ICurrentUser me, CancellationToken ct)
    {
        var row = await db.Drafts.AsNoTracking().SingleOrDefaultAsync(d => d.UserId == me.UserId, ct);
        return (row, row is null ? Draft.Empty : Parse(await pii.UnprotectAsync(row.DraftEnc, Place(row), ct)));
    }

    private async Task<RegistrationDraft> CreateAsync(ICurrentUser me, CancellationToken ct)
    {
        // The company name from sign-up is the first value, so nobody types it twice.
        var company = (await KindAsync(me, ct)).CompanyName;
        var first = Draft.Empty;
        if (company is not null)
        {
            first.Fields["companyName"] = new DraftField(company, "typed");
        }

        if (await invitations.AcceptedAsync(me.UserId, ct) is { Count: > 0 } invited)
        {
            first.Fields["services"] = new DraftField(string.Join(", ", invited.Select(i => i.ServiceCode).Distinct()), "typed");
        }

        var row = new RegistrationDraft { Id = SequentialId.Create(clock.GetUtcNow()), UserId = me.UserId, SubjectId = me.SubjectId, StepCode = "resume", DraftEnc = null!, UpdatedAt = Now, ExpiresAt = Now + Keep };
        row.DraftEnc = await pii.ProtectAsync(JsonSerializer.Serialize(first), Place(row), ct);
        try
        {
            await session.RunAsync(
                async token =>
                {
                    await session.JoinAsync(db, token);
                    db.Drafts.Add(row);
                    await db.SaveChangesAsync(token);
                    await audit.WriteAsync(new AuditEvent("registration.start", RecordType, row.Id) { ActorUserId = me.UserId }, token);
                },
                ct);
        }
        catch (DbUpdateException)
        {
            // The other tab was first.
            db.ChangeTracker.Clear();
            row = await db.Drafts.AsNoTracking().SingleAsync(d => d.UserId == me.UserId, ct);
        }

        db.ChangeTracker.Clear();
        return row;
    }

    /// <summary>One change at a time per draft. False when another tab saved something in between.</summary>
    private async Task<bool> ChangeAsync(ICurrentUser me, string? version, Func<Draft, Draft> change, string? step, string? action, CancellationToken ct)
    {
        if (await db.Vendors.AnyAsync(v => v.UserId == me.UserId, ct))
        {
            throw new InvalidOperationException("The registration was already sent.");
        }

        if (!await db.Drafts.AnyAsync(d => d.UserId == me.UserId, ct))
        {
            await CreateAsync(me, ct);
            version = null;
        }

        var ok = false;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var row = await db.Drafts.FromSql($"SELECT * FROM [vendors].[RegistrationDraft] WITH (UPDLOCK, ROWLOCK) WHERE [UserId] = {me.UserId}").SingleAsync(token);
                if (version is not null && version != Convert.ToBase64String(row.RowVersion))
                {
                    return;
                }

                var draft = change(Parse(await pii.UnprotectAsync(row.DraftEnc, Place(row), token)));
                row.DraftEnc = await pii.ProtectAsync(JsonSerializer.Serialize(draft), Place(row), token);
                row.StepCode = step ?? row.StepCode;
                row.UpdatedAt = Now;
                row.ExpiresAt = Now + Keep;
                await db.SaveChangesAsync(token);
                if (action is not null)
                {
                    await audit.WriteAsync(new AuditEvent(action, RecordType, row.Id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Profile) }, token);
                }

                ok = true;
            },
            ct);
        return ok;
    }

    /// <summary>When nothing is left to review, the decision is recorded with the suggestion.</summary>
    private async Task CloseSuggestionAsync(ICurrentUser me, CancellationToken ct)
    {
        var (_, draft) = await LoadAsync(me, ct);
        var kind = (await KindAsync(me, ct)).Kind;
        if (draft.SuggestionId is not { } id || await assistant.FindAsync(id, me.SubjectId, ct) is not { State: "Ready" } answer || Open(kind, draft, answer).Count > 0)
        {
            return;
        }

        var states = Shown(kind, answer).Select(v => (v.Field, draft.Fields[v.Field].State)).ToList();
        var changed = states.Where(s => s.State is not "accepted").Select(s => s.Field).ToList();
        var decision = changed.Count == 0 ? "Accepted" : states.All(s => s.State == "cleared") ? "Rejected" : "Changed";
        await assistant.DecideAsync(id, me.SubjectId, me.UserId, decision, changed, ct);
    }

    private async Task DropAsync(ICurrentUser me, Guid? resume, Guid? reading, CancellationToken ct)
    {
        if (reading is { } r)
        {
            await assistant.StopAsync(r, me.SubjectId, me.UserId, ct);
            await assistant.DecideAsync(r, me.SubjectId, me.UserId, "Rejected", [], ct);
        }

        if (resume is { } id)
        {
            await documents.RemoveAsync(id, me.SubjectId, me.UserId, ct);
        }
    }

    internal sealed record DraftField(string Value, string State);

    internal sealed record Tax(string Pan, string AadhaarMasked, string Gstin)
    {
        public static Tax Empty => new(string.Empty, string.Empty, string.Empty);
    }

    internal sealed record Draft(Dictionary<string, DraftField> Fields, Guid? ResumeId, Guid? SuggestionId, Dictionary<string, string>? Answers = null, Guid? PhotoId = null, Guid? PanPhotoId = null)
    {
        public static Draft Empty => new([], null, null);
    }
}
