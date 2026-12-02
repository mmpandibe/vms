using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security;
using Vms.Security.Keys;
using Vms.Shared;
using Vms.Vendors.Data;
using Vms.Vendors.Domain;

namespace Vms.Vendors.Application;

public sealed record TaxChange(string? Pan, string? Aadhaar, string? Gstin);

public sealed record SubmitResult(string? Problem, IReadOnlyDictionary<string, string[]>? Errors, bool Held);

/// <summary>Questions, tax details, pictures and sending.</summary>
public sealed partial class Registration
{
    public Task<bool> IsSubmittedAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        return db.Vendors.AnyAsync(v => v.UserId == me.UserId, ct);
    }

    public async Task<SaveResult> AnswerAsync(ICurrentUser me, string? version, IReadOnlyDictionary<string, string> answers, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(answers);
        var known = questionnaires.For((await KindAsync(me, ct)).Kind).ToDictionary(q => q.Code);
        if (answers.Any(a => !known.TryGetValue(a.Key, out var q) || (a.Value.Length > 0 && q.Answers.All(x => x.Code != a.Value))))
        {
            return new SaveResult("failed", null);
        }

        var ok = await ChangeAsync(
            me,
            version,
            d =>
            {
                var all = new Dictionary<string, string>(d.Answers ?? []);
                foreach (var (code, value) in answers)
                {
                    all[code] = value;
                }

                return d with { Answers = all };
            },
            "questions",
            "registration.answers",
            ct);
        return new SaveResult(ok ? null : "changed-elsewhere", null);
    }

    /// <summary>Null leaves a value as it is, empty text removes it. Of Aadhaar only the masked form is kept.</summary>
    public async Task<SaveResult> SaveTaxAsync(ICurrentUser me, TaxChange change, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(change);
        var kind = await KindAsync(me, ct);
        if (kind.Country != "IN")
        {
            return new SaveResult("failed", null);
        }

        var (row, _) = await LoadAsync(me, ct);
        row ??= await CreateAsync(me, ct);
        var now = await TaxAsync(row, ct);
        var pan = change.Pan is null ? now.Pan : TaxRules.Clean(change.Pan);
        var gstin = change.Gstin is null ? now.Gstin : TaxRules.Clean(change.Gstin);
        var aadhaar = change.Aadhaar is null ? null : TaxRules.Clean(change.Aadhaar);
        var errors = new Dictionary<string, string[]>();
        Add("pan", pan.Length > 0 && change.Pan is not null ? TaxRules.PanProblem(pan, kind.Kind) : null);
        Add("aadhaar", aadhaar is { Length: > 0 } ? TaxRules.AadhaarProblem(aadhaar) : null);
        Add("gstin", gstin.Length > 0 ? TaxRules.GstinProblem(gstin, pan) : null);
        if (errors.Count > 0)
        {
            return new SaveResult(null, errors);
        }

        var tax = new Tax(pan, aadhaar is null ? now.AadhaarMasked : aadhaar.Length == 0 ? string.Empty : Masks.Aadhaar(aadhaar), gstin);
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var content = await pii.ProtectAsync(JsonSerializer.Serialize(tax), TaxPlace(row), token);
                var at = Now;
                await db.Drafts.Where(d => d.Id == row.Id).ExecuteUpdateAsync(u => u.SetProperty(d => d.TaxEnc, content).SetProperty(d => d.UpdatedAt, at).SetProperty(d => d.ExpiresAt, at + Keep), token);
                await audit.WriteAsync(new AuditEvent("registration.tax", RecordType, row.Id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.IdentityDocuments) }, token);
            },
            ct);
        return new SaveResult(null, null);

        void Add(string field, string? problem)
        {
            if (problem is not null)
            {
                errors[field] = [problem];
            }
        }
    }

    /// <summary>The photo or the picture of the PAN card. Both are optional.</summary>
    public async Task<string?> SavePictureAsync(ICurrentUser me, string kind, string fileName, byte[]? content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var isPan = kind == DocumentKind.PanPhoto;
        if (kind is not (DocumentKind.Photo or DocumentKind.PanPhoto) || (isPan && (await KindAsync(me, ct)).Country != "IN"))
        {
            return "failed";
        }

        var (row, _) = await LoadAsync(me, ct);
        row ??= await CreateAsync(me, ct);
        Guid? id = null;
        if (content is not null)
        {
            var saved = await documents.SaveAsync(new NewDocument(RecordType, row.Id, me.SubjectId, kind, fileName, content, me.UserId), ct);
            if (saved.Problem is not null)
            {
                return saved.Problem == "file-type" ? "picture-type" : saved.Problem == "file-too-large" ? "picture-too-large" : saved.Problem;
            }

            id = saved.Id;
        }

        Guid? old = null;
        await ChangeAsync(
            me,
            null,
            d =>
            {
                old = isPan ? d.PanPhotoId : d.PhotoId;
                return isPan ? d with { PanPhotoId = id } : d with { PhotoId = id };
            },
            null,
            "registration.picture",
            ct);
        if (old is { } o)
        {
            await documents.RemoveAsync(o, me.SubjectId, me.UserId, ct);
        }

        return null;
    }

    /// <summary>Checks everything, stores the vendor, and starts one application per service.</summary>
    public async Task<SubmitResult> SubmitAsync(ICurrentUser me, string? version, bool declared, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await IsSubmittedAsync(me, ct))
        {
            return new SubmitResult("already-sent", null, false);
        }

        var kind = await KindAsync(me, ct);
        var (row, draft) = await LoadAsync(me, ct);
        var tax = row is null ? Tax.Empty : await TaxAsync(row, ct);
        var answer = draft.SuggestionId is { } s ? await assistant.FindAsync(s, me.SubjectId, ct) : null;
        var errors = FieldErrors(kind.Kind, draft, answer);
        var invited = await invitations.AcceptedAsync(me.UserId, ct);
        var shortForm = invited.Any(i => i.IsShortForm);
        var questions = shortForm ? [] : questionnaires.For(kind.Kind);
        foreach (var q in questions.Where(q => string.IsNullOrEmpty(draft.Answers?.GetValueOrDefault(q.Code))))
        {
            errors[q.Code] = ["required"];
        }

        if (!shortForm && kind is { Country: "IN", Kind: not "company" } && tax.Pan.Length == 0)
        {
            errors["pan"] = ["required"];
        }

        if (!declared)
        {
            errors["declared"] = ["required"];
        }

        var panFp = tax.Pan.Length == 0 ? null : await fingerprints.ComputeAsync(FingerprintField.Pan, tax.Pan, ct);
        if (panFp is not null && await db.TaxIdentities.AnyAsync(t => t.PanFp == panFp, ct))
        {
            errors["pan"] = ["pan-used"];
        }

        if (errors.Count > 0)
        {
            return new SubmitResult(null, errors, false);
        }

        var held = questions.Any(q => q.HoldsOnNo && draft.Answers![q.Code] == "no");
        var sent = false;
        try
        {
            await session.RunAsync(
                async token =>
                {
                    await session.JoinAsync(db, token);
                    db.ChangeTracker.Clear();
                    var locked = await db.Drafts.FromSql($"SELECT * FROM [vendors].[RegistrationDraft] WITH (UPDLOCK, ROWLOCK) WHERE [UserId] = {me.UserId}").SingleOrDefaultAsync(token);
                    if (locked is null || !locked.RowVersion.AsSpan().SequenceEqual(row!.RowVersion) || (version is not null && version != Convert.ToBase64String(locked.RowVersion)))
                    {
                        return;
                    }

                    var vendor = await StoreAsync(me, kind, draft, tax, panFp, invited.Count > 0 ? invited[0].Route : "adhoc", token);
                    db.Drafts.Remove(locked);
                    await db.SaveChangesAsync(token);
                    await audit.WriteAsync(new AuditEvent("registration.submit", "vendors.Vendor", vendor) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Profile), Result = held ? "held" : "ok" }, token);
                    var chosen = RegistrationFields.Parts(Value(draft, "services")).ToList();
                    var started = chosen.Select(c => invited.FirstOrDefault(i => i.ServiceCode == c) is { } i
                        ? new NewApplication(c, i.Route, i.BusinessUnitId, i.IsShortForm, i.NeedsContract, i.NeedsBank)
                        : new NewApplication(c, "adhoc", null, false, true, true)).ToList();
                    await onboarding.StartAsync(new NewApplications(vendor, me.SubjectId, me.UserId, started, held), token);
                    await invitations.UseAsync([.. invited.Select(i => i.Id)], token);
                    sent = true;
                },
                ct);
        }
        catch (DbUpdateException)
        {
            // Another tab was first, or the PAN was registered a moment ago.
            return new SubmitResult("changed-elsewhere", null, false);
        }

        if (!sent)
        {
            return new SubmitResult("changed-elsewhere", null, false);
        }

        if (draft.SuggestionId is { } suggestion)
        {
            await assistant.ForgetAsync(suggestion, me.SubjectId, ct);
        }

        await SendEmailsAsync(me, kind, draft, held, ct);
        return new SubmitResult(null, null, held);
    }

    internal static string Value(Draft draft, string name) => draft.Fields.GetValueOrDefault(name)?.Value ?? string.Empty;

    private static PiiLocation TaxPlace(RegistrationDraft row) => new(RecordType, "TaxEnc", row.Id, row.SubjectId, DataGroup.IdentityDocuments);

    private static Dictionary<string, string[]> FieldErrors(string kind, Draft draft, AssistAnswer? answer)
    {
        var open = Open(kind, draft, answer);
        var errors = new Dictionary<string, string[]>();
        foreach (var f in RegistrationFields.For(kind))
        {
            if (open.ContainsKey(f.Name))
            {
                errors[f.Name] = ["review"];
            }
            else if (f.IsRequired && Value(draft, f.Name).Length == 0 && RegistrationFields.IsAsked(f, n => Value(draft, n)))
            {
                errors[f.Name] = ["required"];
            }
        }

        return errors;
    }

    private async Task<Tax> TaxAsync(RegistrationDraft row, CancellationToken ct) =>
        row.TaxEnc is null ? Tax.Empty : JsonSerializer.Deserialize<Tax>(await pii.UnprotectAsync(row.TaxEnc, TaxPlace(row), ct)) ?? Tax.Empty;

    private async Task<Guid> StoreAsync(ICurrentUser me, SignUpDetails kind, Draft draft, Tax tax, byte[]? panFp, string route, CancellationToken ct)
    {
        // Answers to questions that were not asked any more are dropped.
        var asked = RegistrationFields.For(kind.Kind).Where(f => RegistrationFields.IsAsked(f, n => Value(draft, n))).Select(f => f.Name).ToHashSet();
        string Get(string name) => asked.Contains(name) ? Value(draft, name) : string.Empty;
        var id = SequentialId.Create(clock.GetUtcNow());
        var mobile = Get("mobile");
        db.Vendors.Add(new Vendor
        {
            Id = id,
            RecordKey = await keys.NextAsync("VEN", ct),
            SubjectId = me.SubjectId,
            UserId = me.UserId,
            VendorKind = kind.Kind,
            CountryCode = kind.Country,
            Route = route,
            State = "Registered",
            WorkTypeCode = Get("workType") is { Length: > 0 } w ? w : null,
            ExperienceYears = decimal.Parse(Get("experienceYears"), CultureInfo.InvariantCulture),
            IsAdultConfirmed = Get("adult") == "yes",
            RegisteredAt = Now,
            CreatedAt = Now,
        });
        await db.SaveChangesAsync(ct);
        async Task<EncryptedValue?> Enc(string name, string column) => Get(name) is { Length: > 0 } v ? await pii.ProtectAsync(v, new PiiLocation("vendors.Profile", column, id, me.SubjectId, DataGroup.Profile), ct) : null;
        db.Profiles.Add(new Profile
        {
            VendorId = id,
            SubjectId = me.SubjectId,
            FirstNameEnc = await Enc("firstName", "FirstNameEnc"),
            MiddleNameEnc = await Enc("middleName", "MiddleNameEnc"),
            LastNameEnc = await Enc("lastName", "LastNameEnc"),
            CompanyNameEnc = await Enc("companyName", "CompanyNameEnc"),
            WebsiteEnc = await Enc("website", "WebsiteEnc"),
            AlternateEmailEnc = await Enc("alternateEmail", "AlternateEmailEnc"),
            MobileEnc = await Enc("mobile", "MobileEnc"),
            MobileFp = mobile.Length == 0 ? null : await fingerprints.ComputeAsync(FingerprintField.Phone, mobile, ct),
            AddressEnc = await Enc("street", "AddressEnc"),
            StateEnc = await Enc("state", "StateEnc"),
            CityEnc = await Enc("city", "CityEnc"),
            PinCodeEnc = await Enc("pinCode", "PinCodeEnc"),
            BirthDateEnc = await Enc("birthDate", "BirthDateEnc"),
            GenderEnc = await Enc("gender", "GenderEnc"),
            GenderSelfEnc = await Enc("genderSelf", "GenderSelfEnc"),
            PhotoDocumentId = draft.PhotoId,
            EducationEnc = await Enc("education", "EducationEnc"),
            SummaryEnc = await Enc("summary", "SummaryEnc"),
            AdditionalInfoEnc = await Enc("additionalInfo", "AdditionalInfoEnc"),
            UpdatedAt = Now,
        });
        if (kind.Kind == "company")
        {
            await AddContactAsync(id, "primary", Get, ct);
            await AddContactAsync(id, "secondary", Get, ct);
        }

        if (tax != Tax.Empty || draft.PanPhotoId is not null)
        {
            async Task<EncryptedValue?> Secret(string value, string column) => value.Length == 0 ? null : await pii.ProtectAsync(value, new PiiLocation("vendors.TaxIdentity", column, id, me.SubjectId, DataGroup.IdentityDocuments), ct);
            db.TaxIdentities.Add(new TaxIdentity
            {
                VendorId = id,
                SubjectId = me.SubjectId,
                PanEnc = await Secret(tax.Pan, "PanEnc"),
                PanFp = panFp,
                PanTypeCode = tax.Pan.Length == 0 ? null : tax.Pan[3].ToString(),
                PanDocumentId = draft.PanPhotoId,
                AadhaarMaskedEnc = await Secret(tax.AadhaarMasked, "AadhaarMaskedEnc"),
                GstinEnc = await Secret(tax.Gstin, "GstinEnc"),
            });
        }

        foreach (var service in RegistrationFields.Parts(Get("services")))
        {
            db.Services.Add(new VendorService { Id = SequentialId.Create(clock.GetUtcNow()), VendorId = id, ServiceCode = service, State = "Applied" });
        }

        foreach (var list in new[] { "services", "platforms", "specializations", "styleManuals", "languages" })
        {
            foreach (var item in list == "languages" ? Get(list).Length > 0 ? ["OTHER"] : [] : RegistrationFields.Parts(Get(list)).Where(i => list != "services" || i == "OTHER"))
            {
                var skill = new VendorSkill { Id = SequentialId.Create(clock.GetUtcNow()), VendorId = id, SubjectId = me.SubjectId, ListCode = list, ItemCode = item };
                if (item == "OTHER")
                {
                    skill.OtherTextEnc = await pii.ProtectAsync(Get(list == "languages" ? list : list + "Other"), new PiiLocation("vendors.VendorSkill", "OtherTextEnc", skill.Id, me.SubjectId, DataGroup.Profile), ct);
                }

                db.Skills.Add(skill);
            }
        }

        foreach (var (code, value) in draft.Answers ?? [])
        {
            db.Answers.Add(new QuestionnaireAnswer { Id = SequentialId.Create(clock.GetUtcNow()), VendorId = id, QuestionCode = code, AnswerCode = value, AnsweredAt = Now });
        }

        foreach (var file in new[] { draft.ResumeId, draft.PhotoId, draft.PanPhotoId }.OfType<Guid>())
        {
            await documents.MoveAsync(file, me.SubjectId, "vendors.Vendor", id, ct);
        }

        await db.SaveChangesAsync(ct);
        return id;
    }

    private async Task AddContactAsync(Guid vendor, string position, Func<string, string> get, CancellationToken ct)
    {
        var id = SequentialId.Create(clock.GetUtcNow());
        var subject = await subjects.CreateAsync(SubjectType.Contact, ct);
        await session.JoinAsync(db, ct);
        Task<EncryptedValue> Enc(string part, string column) => pii.ProtectAsync(get(position + part), new PiiLocation("vendors.Contact", column, id, subject, DataGroup.Profile), ct);
        db.Contacts.Add(new Contact
        {
            Id = id,
            VendorId = vendor,
            SubjectId = subject,
            PositionCode = position,
            NameEnc = await Enc("Name", "NameEnc"),
            EmailEnc = await Enc("Email", "EmailEnc"),
            EmailFp = await fingerprints.ComputeAsync(FingerprintField.Email, get(position + "Email"), ct),
            MobileEnc = await Enc("Mobile", "MobileEnc"),
        });
    }

    private async Task SendEmailsAsync(ICurrentUser me, SignUpDetails kind, Draft draft, bool held, CancellationToken ct)
    {
        if (!held && await contacts.EmailOfAsync(me.UserId, ct) is { } email)
        {
            var name = kind.Kind == "company" ? Value(draft, "companyName") : Value(draft, "firstName");
            await emails.SendAsync(
                new EmailMessage(email, "Acknowledgement of your expression of interest", $"Dear {name},\n\nThank you for your interest in collaborating with the company as a vendor for production services.\n\nOur team will review the information supplied and aim to provide an update within 15 working days. The next step is shown here: {contacts.WebAddress}/onboarding\n\nBest regards,\nVendor Management Team"),
                ct);
        }

        foreach (var hr in await contacts.EmailsOfRoleAsync("HrTeam", ct))
        {
            // No details of the person, only where to look.
            await emails.SendAsync(
                new EmailMessage(hr, "New vendor registration", $"A new registration {(held ? "was held because of a security answer" : "was received")}. Open it in VMS: {contacts.WebAddress}/applications"),
                ct);
        }
    }
}
