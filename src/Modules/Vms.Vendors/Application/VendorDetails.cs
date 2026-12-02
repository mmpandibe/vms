using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security;
using Vms.Security.Keys;
using Vms.Vendors.Data;

namespace Vms.Vendors.Application;

/// <summary>Every value is opened only when the reader's role may see it.</summary>
internal sealed partial class VendorDetails(VendorsDbContext db, IPiiProtector pii, ISubjectKeys keys, IPermissions permissions, IContacts contacts, IDocuments documents, ICodeLists lists, IQuestionnaires questionnaires) : IVendorDetails
{
    /// <summary>File kinds with the rule of Appendix A and their label.</summary>
    private static readonly (string Kind, string Item, string Label)[] Files =
    [
        (DocumentKind.Resume, "VM-016", "Resume"), (DocumentKind.Photo, "VM-007", "Photo"), (DocumentKind.PanPhoto, "VM-011", "Picture of the PAN card"),
    ];

    public async Task<IReadOnlyDictionary<Guid, VendorLine>> LinesAsync(Guid reader, IReadOnlyCollection<Guid> vendorIds, CancellationToken ct)
    {
        var sees = await permissions.FieldAsync(reader, "VM-001", ct) is 'F' or 'E' or 'V';
        var result = new Dictionary<Guid, VendorLine>();
        foreach (var part in vendorIds.Chunk(1000))
        {
            var rows = await (from v in db.Vendors.AsNoTracking() join p in db.Profiles.AsNoTracking() on v.Id equals p.VendorId where part.Contains(v.Id) select new { V = v, P = p }).ToListAsync(ct);
            if (sees)
            {
                await keys.PreloadAsync([.. rows.Select(r => r.V.SubjectId)], DataGroup.Profile, ct);
            }

            foreach (var r in rows)
            {
                result[r.V.Id] = new VendorLine(sees ? await NameAsync(r.V, r.P, ct) : null, r.V.VendorKind, r.V.CountryCode, r.V.RegisteredAt);
            }
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, string>> MaskedEmailsAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken ct)
    {
        var result = new Dictionary<Guid, string>();
        foreach (var part in vendorIds.Chunk(1000))
        {
            foreach (var v in await db.Vendors.AsNoTracking().Where(v => part.Contains(v.Id) && v.UserId != null).Select(v => new { v.Id, v.UserId }).ToListAsync(ct))
            {
                if (await contacts.EmailOfAsync(v.UserId!.Value, ct) is { } email)
                {
                    result[v.Id] = Masks.Email(email);
                }
            }
        }

        return result;
    }

    public async Task<(Guid UserId, string Name)?> ContactAsync(Guid vendorId, CancellationToken ct)
    {
        var r = await (from v in db.Vendors.AsNoTracking() join p in db.Profiles.AsNoTracking() on v.Id equals p.VendorId where v.Id == vendorId select new { V = v, P = p }).SingleOrDefaultAsync(ct);
        return r?.V.UserId is { } user ? (user, await NameAsync(r.V, r.P, ct) ?? string.Empty) : null;
    }

    public Task<Guid> SubjectAsync(Guid vendorId, CancellationToken ct) => db.Vendors.AsNoTracking().Where(v => v.Id == vendorId).Select(v => v.SubjectId).SingleAsync(ct);

    public async Task<VendorDetail?> ReadAsync(Guid reader, Guid vendorId, CancellationToken ct)
    {
        var r = await (from v in db.Vendors.AsNoTracking() join p in db.Profiles.AsNoTracking() on v.Id equals p.VendorId where v.Id == vendorId select new { V = v, P = p }).SingleOrDefaultAsync(ct);
        if (r is null)
        {
            return null;
        }

        var (v1, profile) = (r.V, r.P);
        var hidden = new List<string>();
        var sections = new List<DetailSection>();
        async Task<char> Access(string item) => await permissions.FieldAsync(reader, item, ct);
        Task<string?> Open(EncryptedValue? value, string column) => OpenAsync(value, "vendors.Profile", column, profile.VendorId, profile.SubjectId, DataGroup.Profile, ct);

        // Adds one value by its rule; what is hidden is named once at the end.
        async Task Add(List<DetailItem> to, string item, string label, Func<Task<string?>> open, Func<string, string>? mask = null)
        {
            var access = await Access(item);
            if (access is not ('F' or 'E' or 'V' or 'M') || (access == 'M' && mask is null))
            {
                hidden.Add(label);
                return;
            }

            if (await open() is { Length: > 0 } value)
            {
                to.Add(new DetailItem(label, access == 'M' ? mask!(value) : value));
            }
        }

        var person = new List<DetailItem>();
        await Add(person, v1.VendorKind == "company" ? "VM-013" : "VM-001", "Name", () => NameAsync(v1, profile, ct));
        await Add(person, "VM-013", "Website", () => Open(profile.WebsiteEnc, "WebsiteEnc"));
        await Add(person, "VM-002", "Email", async () => v1.UserId is { } user ? await contacts.EmailOfAsync(user, ct) : null, Masks.Email);
        await Add(person, "VM-002", "Alternate email", () => Open(profile.AlternateEmailEnc, "AlternateEmailEnc"), Masks.Email);
        await Add(person, "VM-003", "Mobile", () => Open(profile.MobileEnc, "MobileEnc"), Masks.LastFour);
        var address = await Access("VM-004");
        if (address is 'F' or 'E' or 'V')
        {
            person.Add(new DetailItem("Address", Join(await Open(profile.AddressEnc, "AddressEnc"), await Open(profile.CityEnc, "CityEnc"), await Open(profile.StateEnc, "StateEnc"), await Open(profile.PinCodeEnc, "PinCodeEnc"), v1.CountryCode)));
        }
        else if (address == 'M')
        {
            person.Add(new DetailItem("City and country", Join(await Open(profile.CityEnc, "CityEnc"), v1.CountryCode)));
        }
        else
        {
            hidden.Add("Address");
        }

        await Add(person, "VM-005", "Date of birth", () => Open(profile.BirthDateEnc, "BirthDateEnc"));
        if (v1.VendorKind != "company")
        {
            person.Add(new DetailItem("Age", v1.IsAdultConfirmed ? "Confirmed 18 or older" : "Not confirmed"));
        }

        await Add(person, "VM-006", "Gender", async () => await Open(profile.GenderSelfEnc, "GenderSelfEnc") ?? Name("genders", await Open(profile.GenderEnc, "GenderEnc")));
        sections.Add(new DetailSection(v1.VendorKind == "company" ? "Company" : "Person", person));

        if (v1.VendorKind == "company")
        {
            var people = new List<DetailItem>();
            foreach (var c in await db.Contacts.AsNoTracking().Where(c => c.VendorId == vendorId).OrderBy(c => c.PositionCode).ToListAsync(ct))
            {
                var label = c.PositionCode == "primary" ? "Primary contact" : "Secondary contact";
                Task<string?> Of(EncryptedValue value, string column) => OpenAsync(value, "vendors.Contact", column, c.Id, c.SubjectId, DataGroup.Profile, ct);
                await Add(people, "VM-014", label, () => Of(c.NameEnc, "NameEnc"), _ => "***");
                await Add(people, "VM-014", label + " email", () => Of(c.EmailEnc, "EmailEnc"), Masks.Email);
                await Add(people, "VM-014", label + " mobile", () => Of(c.MobileEnc, "MobileEnc"), Masks.LastFour);
            }

            sections.Add(new DetailSection("Contact people", people));
        }

        var work = new List<DetailItem>();
        if (await Access("VM-018") is 'F' or 'E' or 'V')
        {
            work.Add(new DetailItem("Experience", (v1.ExperienceYears ?? 0).ToString("0.#", CultureInfo.InvariantCulture) + " years"));
            work.Add(new DetailItem("Services", string.Join(", ", (await db.Services.AsNoTracking().Where(s => s.VendorId == vendorId).Select(s => s.ServiceCode).ToListAsync(ct)).Select(c => Name("services", c)))));
            foreach (var group in (await db.Skills.AsNoTracking().Where(s => s.VendorId == vendorId).ToListAsync(ct)).GroupBy(s => s.ListCode).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var parts = new List<string?>();
                foreach (var s in group)
                {
                    parts.Add(s.ItemCode == "OTHER" ? await OpenAsync(s.OtherTextEnc, "vendors.VendorSkill", "OtherTextEnc", s.Id, s.SubjectId, DataGroup.Profile, ct) : Name(group.Key, s.ItemCode));
                }

                work.Add(new DetailItem(SkillLabel(group.Key), Join([.. parts])));
            }

            if (v1.WorkTypeCode is { } type)
            {
                work.Add(new DetailItem("Work type", Name("workTypes", type)!));
            }

            await Add(work, "VM-018", "Education", () => Open(profile.EducationEnc, "EducationEnc"));
            await Add(work, "VM-018", "Summary", () => Open(profile.SummaryEnc, "SummaryEnc"));
        }
        else
        {
            hidden.Add("Work details");
        }

        await Add(work, "VM-021", "Additional information", () => Open(profile.AdditionalInfoEnc, "AdditionalInfoEnc"));
        sections.Add(new DetailSection("Work", work));

        if (await db.TaxIdentities.AsNoTracking().SingleOrDefaultAsync(t => t.VendorId == vendorId, ct) is { } tax)
        {
            var items = new List<DetailItem>();
            Task<string?> Of(EncryptedValue? value, string column) => OpenAsync(value, "vendors.TaxIdentity", column, vendorId, tax.SubjectId, DataGroup.IdentityDocuments, ct);
            await Add(items, "VM-010", "PAN", () => Of(tax.PanEnc, "PanEnc"), Masks.Pan);
            await Add(items, "VM-008", "Aadhaar", () => Of(tax.AadhaarMaskedEnc, "AadhaarMaskedEnc"), x => x);
            await Add(items, "VM-012", "GSTIN", () => Of(tax.GstinEnc, "GstinEnc"));
            if (items.Count > 0)
            {
                sections.Add(new DetailSection("Tax details", items));
            }
        }

        var answers = await db.Answers.AsNoTracking().Where(a => a.VendorId == vendorId).ToDictionaryAsync(a => a.QuestionCode, a => a.AnswerCode, ct);
        var security = questionnaires.For(v1.VendorKind).Where(q => q.Questionnaire == "security" && answers.ContainsKey(q.Code)).ToList();
        if (await permissions.ScreenAsync(reader, "UI-03", ct) is 'F' or 'E' or 'V')
        {
            var all = questionnaires.For(v1.VendorKind).Where(q => answers.ContainsKey(q.Code)).Select(q => new DetailItem(q.Text, q.Answers.FirstOrDefault(a => a.Code == answers[q.Code])?.Name ?? string.Empty)).ToList();
            sections.Add(new DetailSection("Answers", all.Count > 0 ? all : [new DetailItem("Questions", "Not asked")]));
        }
        else if (security.Count > 0)
        {
            var no = security.Count(q => answers[q.Code] == "no");
            sections.Add(new DetailSection("Answers", [new DetailItem("Security questions", no == 0 ? "All answered Yes" : $"{no} answered No")]));
        }

        // Downloads follow both the rule of the field and the rule of the download icon (UI-15).
        var files = new List<DetailFile>();
        if (await permissions.ScreenAsync(reader, "UI-15", ct) is 'F' or 'E' or 'V')
        {
            var stored = await FilesAsync(vendorId, ct);
            foreach (var f in Files.Where(f => stored.ContainsKey(f.Kind)))
            {
                if (await Access(f.Item) is 'F' or 'E' or 'V')
                {
                    files.Add(new DetailFile(f.Kind, f.Label));
                }
            }
        }

        if (await Access("VM-024") is 'F' or 'E' or 'V')
        {
            files.Add(new DetailFile("nda", "Signed NDA"));
        }

        return new VendorDetail(sections, files, [.. hidden.Distinct()]);
    }

    public async Task<(string FileName, byte[] Content)?> FileAsync(Guid reader, Guid vendorId, string kind, CancellationToken ct)
    {
        var file = Files.FirstOrDefault(f => f.Kind == kind);
        if (file.Kind is null
            || await permissions.ScreenAsync(reader, "UI-15", ct) is not ('F' or 'E' or 'V')
            || await permissions.FieldAsync(reader, file.Item, ct) is not ('F' or 'E' or 'V')
            || !(await FilesAsync(vendorId, ct)).TryGetValue(kind, out var id))
        {
            return null;
        }

        var subject = await db.Vendors.AsNoTracking().Where(v => v.Id == vendorId).Select(v => v.SubjectId).SingleAsync(ct);
        return await documents.FindAsync(id, subject, ct) is { } info && await documents.OpenAsync(id, subject, reader, "review", ct) is { } content ? (info.FileName, content) : null;
    }

    public async Task<string> ProfessionalAsync(Guid vendorId, CancellationToken ct)
    {
        var r = await (from v in db.Vendors.AsNoTracking() join p in db.Profiles.AsNoTracking() on v.Id equals p.VendorId where v.Id == vendorId select new { V = v, P = p }).SingleAsync(ct);
        Task<string?> Open(EncryptedValue? value, string column) => OpenAsync(value, "vendors.Profile", column, r.P.VendorId, r.P.SubjectId, DataGroup.Profile, ct);
        var lines = new List<string>
        {
            "Experience: " + (r.V.ExperienceYears ?? 0).ToString("0.#", CultureInfo.InvariantCulture) + " years",
            "Services: " + string.Join(", ", (await db.Services.AsNoTracking().Where(s => s.VendorId == vendorId).Select(s => s.ServiceCode).ToListAsync(ct)).Select(c => Name("services", c))),
        };
        foreach (var group in (await db.Skills.AsNoTracking().Where(s => s.VendorId == vendorId).ToListAsync(ct)).GroupBy(s => s.ListCode).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var parts = new List<string?>();
            foreach (var s in group)
            {
                parts.Add(s.ItemCode == "OTHER" ? await OpenAsync(s.OtherTextEnc, "vendors.VendorSkill", "OtherTextEnc", s.Id, s.SubjectId, DataGroup.Profile, ct) : Name(group.Key, s.ItemCode));
            }

            lines.Add(SkillLabel(group.Key) + ": " + Join([.. parts]));
        }

        foreach (var (label, value) in new[] { ("Education", await Open(r.P.EducationEnc, "EducationEnc")), ("Summary", await Open(r.P.SummaryEnc, "SummaryEnc")) })
        {
            if (!string.IsNullOrEmpty(value))
            {
                lines.Add(label + ": " + value.ReplaceLineEndings(" "));
            }
        }

        return await WithoutIdentityAsync(vendorId, string.Join('\n', lines), ct);
    }

    public async Task<string> WithoutIdentityAsync(Guid vendorId, string text, CancellationToken ct)
    {
        var r = await (from v in db.Vendors.AsNoTracking() join p in db.Profiles.AsNoTracking() on v.Id equals p.VendorId where v.Id == vendorId select new { V = v, P = p }).SingleAsync(ct);
        Task<string?> Open(EncryptedValue? value, string column) => OpenAsync(value, "vendors.Profile", column, r.P.VendorId, r.P.SubjectId, DataGroup.Profile, ct);
        string?[] names = [await Open(r.P.FirstNameEnc, "FirstNameEnc"), await Open(r.P.MiddleNameEnc, "MiddleNameEnc"), await Open(r.P.LastNameEnc, "LastNameEnc"), await Open(r.P.CompanyNameEnc, "CompanyNameEnc")];
        var clean = Contact().Replace(text, "[removed]");
        foreach (var name in names.OfType<string>().Where(n => n.Trim().Length > 1).OrderByDescending(n => n.Length))
        {
            clean = Regex.Replace(clean, @"(?<![\p{L}\p{M}])" + Regex.Escape(name.Trim()) + @"(?![\p{L}\p{M}])", "[removed]", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(2));
        }

        return clean;
    }

    private static string SkillLabel(string list) => list switch { "platforms" => "Platforms", "specializations" => "Specialization", "styleManuals" => "Style manuals", "languages" => "Languages", _ => "Other service" };

    /// <summary>Email addresses, web addresses and phone numbers.</summary>
    [GeneratedRegex(@"[\w.+-]+@[\w-]+\.[\w.]+|\b(?:https?://|www\.)\S+|(?<![\w.])\+?[0-9][0-9 ()-]{7,}[0-9]")]
    private static partial Regex Contact();

    private static string Join(params string?[] parts) => string.Join(", ", parts.Where(p => !string.IsNullOrEmpty(p)));

    private async Task<Dictionary<string, Guid>> FilesAsync(Guid vendorId, CancellationToken ct)
    {
        var result = new Dictionary<string, Guid>();
        foreach (var f in await documents.ListAsync("vendors.Vendor", vendorId, ct))
        {
            result[f.Kind] = f.Id;
        }

        return result;
    }

    private async Task<string?> NameAsync(Vendor v, Profile p, CancellationToken ct)
    {
        Task<string?> Open(EncryptedValue? value, string column) => OpenAsync(value, "vendors.Profile", column, p.VendorId, p.SubjectId, DataGroup.Profile, ct);
        if (v.State == "Erased")
        {
            return PersonalData.Deleted;
        }

        return v.VendorKind == "company"
            ? await Open(p.CompanyNameEnc, "CompanyNameEnc")
            : string.Join(' ', new[] { await Open(p.FirstNameEnc, "FirstNameEnc"), await Open(p.MiddleNameEnc, "MiddleNameEnc"), await Open(p.LastNameEnc, "LastNameEnc") }.Where(x => !string.IsNullOrEmpty(x)));
    }

    private async Task<string?> OpenAsync(EncryptedValue? value, string table, string column, Guid row, Guid subject, DataGroup group, CancellationToken ct)
    {
        if (value is null)
        {
            return null;
        }

        try
        {
            return await pii.UnprotectAsync(value, new PiiLocation(table, column, row, subject, group), ct);
        }
        catch (PiiUnavailableException)
        {
            return null;
        }
    }

    private string? Name(string list, string? code) => code is null ? null : lists.Name(list, code);
}
