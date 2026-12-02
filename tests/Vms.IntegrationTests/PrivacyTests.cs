using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vms.Onboarding.Data;
using Vms.Privacy.Application;
using Vms.Privacy.Data;
using Vms.Security;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Copies, requests, deletion with two people, and retention.</summary>
public sealed partial class PrivacyTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private static int articles;

    [Fact]
    public async Task A_person_gets_a_copy_of_all_their_data()
    {
        var unit = await app.UnitAsync();
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var v = await app.RosterVendorAsync(bu, unit);
        var file = await v.Vendor.PostAsync("/api/privacy/my-data");
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        var json = JsonDocument.Parse(await file.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).RootElement.GetProperty("tables");
        Assert.Equal(v.Name, json.GetProperty("vendors.Profile")[0].GetProperty("LastNameEnc").GetString());
        Assert.True(json.TryGetProperty("identity.User", out _), string.Join(", ", json.EnumerateObject().Select(p => p.Name)));
        Assert.Equal(v.Email, json.GetProperty("identity.User")[0].GetProperty("EmailEnc").GetString());
        Assert.Contains("onboarding.Application", json.EnumerateObject().Select(p => p.Name));
        Assert.DoesNotContain("PasswordHash", json.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("EmailFp", json.GetRawText(), StringComparison.Ordinal);
        Assert.Contains((await Browser.JsonAsync(await v.Vendor.GetAsync("/api/privacy/my-requests"))).EnumerateArray(), r => r.GetProperty("type").GetString() == "access" && r.GetProperty("state").GetString() == "Closed");
        app.Clock.Advance(TimeSpan.FromMinutes(11));
        Assert.Equal("prove-again", await Browser.CodeAsync(await v.Vendor.PostAsync("/api/privacy/my-data")));
    }

    [Fact]
    public async Task Deletion_is_approved_by_one_person_and_checked_by_another()
    {
        var c = await CaseAsync();
        await SowAsync(c.VendorId);
        var (key, track) = await AskAsync(c.Vendor, c.Email, "deletion", "Please delete my account.");
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");

        // An open job stops the deletion until it is settled.
        var job = await JobAsync(c);
        var view = await ViewAsync(hr, key);
        Assert.Equal(1, view.GetProperty("openJobs").GetInt32());
        Assert.Contains(view.GetProperty("data").EnumerateArray(), d => d.GetProperty("group").GetString() == "Contracts" && d.GetProperty("kept").GetBoolean());
        Assert.Equal("privacy-open-items", await CodeAsync(await hr.PostAsync($"/api/privacy/requests/{key}/approve", new { version = Version(view) })));
        await SendAsync(c, job);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync($"/api/privacy/requests/{key}/approve", new { version = Version(view) })).StatusCode);
        Assert.Null(await CodeAsync(await hr.PostAsync($"/api/privacy/requests/{key}/approve", new { version = Version(view) })));
        Assert.Contains("Your data was deleted", app.Mail(c.Email), StringComparison.Ordinal);

        // Nothing of the deleted groups can be read, the account is closed, the roster is left, and the law keeps the contract.
        var subject = (Guid)(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT SubjectId FROM [vendors].[Vendor] WHERE Id='{c.VendorId}'"))[0][0]!;
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [vendors].[Profile] WHERE SubjectId='{subject}' AND (FirstNameEnc IS NOT NULL OR LastNameEnc IS NOT NULL OR MobileEnc IS NOT NULL)"));
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Keys, $"SELECT 1 FROM [keys].[SubjectKey] WHERE SubjectId='{subject}' AND GroupCode IN ('Profile','Communication')"));
        Assert.Single(await SqlFixture.QueryAsync(app.Sql.Keys, $"SELECT 1 FROM [keys].[SubjectKey] WHERE SubjectId='{subject}' AND GroupCode='Contracts'"));
        Assert.Equal("Erased", (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT State FROM [identity].[User] WHERE SubjectId='{subject}'"))[0][0]);
        Assert.Equal("Withdrawn", (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT State FROM [onboarding].[Application] WHERE VendorId='{c.VendorId}'"))[0][0]);
        Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [privacy].[LegalHold] WHERE SubjectId='{subject}' AND GroupCode='Contracts'"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.Vendor.GetAsync("/api/privacy/my-requests")).StatusCode);
        // Lists and pages of others still work, and show a mark instead of the person.
        var (hrList, _, _) = await app.StaffAsync("HrTeam");
        Assert.Equal(HttpStatusCode.OK, (await hrList.PostAsync("/api/applications/search", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await hrList.PostAsync("/api/applications/export", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.Bu.PostAsync("/api/roster/search", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.Bu.PostAsync("/api/jobs/search", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.Bu.PostAsync("/api/performance/search", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.Bu.PostAsync("/api/invoices/search", new { })).StatusCode);
        var detail = await Browser.JsonAsync(await c.Bu.GetAsync("/api/jobs/" + job));
        Assert.Equal(PersonalData.Deleted, detail.GetProperty("vendor").GetString());

        // The approver cannot verify. The other person verifies after the partners were told.
        view = await ViewAsync(hr, key);
        Assert.Empty(view.GetProperty("findings").EnumerateArray());
        Assert.Equal(HttpStatusCode.Forbidden, (await hr.PostAsync($"/api/privacy/requests/{key}/verify", new { version = Version(view) })).StatusCode);
        Assert.Null(await CodeAsync(await hr.PostAsync($"/api/privacy/requests/{key}/partners", new { version = Version(view) })));
        view = await ViewAsync(admin, key);
        Assert.Null(await CodeAsync(await admin.PostAsync($"/api/privacy/requests/{key}/verify", new { version = Version(view) })));
        var status = await Browser.JsonAsync(await app.NewBrowser().GetAsync(track));
        Assert.Equal("Done", status.GetProperty("label").GetString());
        Assert.Contains(status.GetProperty("steps").EnumerateArray(), s => s.GetProperty("step").GetString()!.StartsWith("Checked by a second person", StringComparison.Ordinal));
        Assert.DoesNotContain("@", status.GetRawText(), StringComparison.Ordinal);
        var kpis = (await Browser.JsonAsync(await admin.GetAsync("/api/privacy/requests"))).GetProperty("kpis");
        Assert.Equal(10, kpis.GetArrayLength());
    }

    [Fact]
    public async Task Other_requests_are_answered_refused_or_withdrawn()
    {
        var (email, password) = await app.NewAccountAsync(country: "GB");
        var person = await app.SignedInAsync(email, password);
        Assert.Equal("choose", await Browser.CodeAsync(await person.PostAsync("/api/privacy/my-requests", new { type = "access" })));
        Assert.Equal("request-text", await Browser.CodeAsync(await person.PostAsync("/api/privacy/my-requests", new { type = "correction" })));
        var (key, track) = await AskAsync(person, email, "correction", "My city is Pune, not London.");
        Assert.Equal("request-open", await Browser.CodeAsync(await person.PostAsync("/api/privacy/my-requests", new { type = "correction", details = "Again" })));
        Assert.Equal(HttpStatusCode.NotFound, (await app.NewBrowser().GetAsync(track[..^4] + "AAAA")).StatusCode);
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        var (pm, _, _) = await app.StaffAsync("ProjectManager", await app.UnitAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await pm.GetAsync("/api/privacy/requests/" + key)).StatusCode);
        var view = await ViewAsync(hr, key);
        Assert.Equal("My city is Pune, not London.", view.GetProperty("details").GetString());
        Assert.Null(await CodeAsync(await hr.PostAsync($"/api/privacy/requests/{key}/answer", new { text = "Corrected to Pune.", version = Version(view) })));
        var mine = (await Browser.JsonAsync(await person.GetAsync("/api/privacy/my-requests"))).EnumerateArray().Single(r => r.GetProperty("key").GetString() == key);
        Assert.Equal("Corrected to Pune.", mine.GetProperty("answer").GetString());
        var (other, _) = await AskAsync(person, email, "restriction", "Please do not use AI for me.");
        view = await ViewAsync(hr, other);
        Assert.Null(await CodeAsync(await hr.PostAsync($"/api/privacy/requests/{other}/refuse", new { text = "This is already so.", version = Version(view) })));
        var (gone, _) = await AskAsync(person, email, "deletion", null);
        Assert.Null(await CodeAsync(await person.PostAsync($"/api/privacy/my-requests/{gone}/withdraw")));
        Assert.Equal("not-found", await CodeAsync(await person.PostAsync($"/api/privacy/my-requests/{gone}/withdraw")));
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT DetailsEnc FROM [privacy].[DataRequest] WHERE DetailsEnc IS NOT NULL"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("Pune"u8)));
    }

    [Fact]
    public async Task Retention_needs_an_approval_and_then_deletes_by_itself()
    {
        var (admin, adminId, _) = await app.StaffAsync("TechnologyAdmin");
        var (ceo, _, _) = await app.StaffAsync("CEO");
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        var rules = await Browser.JsonAsync(await admin.GetAsync("/api/privacy/retention"));
        Assert.True(rules.GetProperty("mayChange").GetBoolean());
        Assert.Contains(rules.GetProperty("rules").EnumerateArray(), r => r.GetProperty("code").GetString() == "R-01R");
        Assert.Equal("retention-months", await CodeAsync(await admin.PutAsync("/api/privacy/retention/R-01R", new { months = 0 })));
        Assert.Equal(HttpStatusCode.Forbidden, (await hr.PutAsync("/api/privacy/retention/R-01R", new { months = 6 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync("/api/privacy/retention/R-01R/approve")).StatusCode);
        Assert.Null(await CodeAsync(await admin.PutAsync("/api/privacy/retention/R-01R", new { months = 6 })));

        // A rejected applicant older than six months, and an ended hold.
        var unit = await app.UnitAsync();
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var old = await app.RosterVendorAsync(bu, unit);
        var held = await app.RosterVendorAsync(bu, unit);
        await SqlFixture.QueryAsync(app.Sql.Data, $"UPDATE [onboarding].[Application] SET State='NotAccepted', StateSince=DATEADD(month, -7, SYSUTCDATETIME()) WHERE VendorId='{old.VendorId}'");
        var heldSubject = (Guid)(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT SubjectId FROM [vendors].[Vendor] WHERE Id='{held.VendorId}'"))[0][0]!;
        await SowAsync(held.VendorId);
        await SqlFixture.QueryAsync(app.Sql.Data, $"INSERT INTO [privacy].[LegalHold] (Id, SubjectId, GroupCode, ReasonCode, HoldUntil, SetByUserId, CreatedAt) VALUES (NEWID(), '{heldSubject}', 'Contracts', 'law', '2020-01-01', '{adminId}', SYSUTCDATETIME())");
        Assert.Equal(0, await RunAsync());
        Assert.Null(await CodeAsync(await ceo.PostAsync("/api/privacy/retention/R-01R/approve")));
        Assert.Null(await CodeAsync(await ceo.PostAsync("/api/privacy/retention/R-05/approve")));
        Assert.True(await RunAsync() >= 2);
        var oldSubject = (Guid)(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT SubjectId FROM [vendors].[Vendor] WHERE Id='{old.VendorId}'"))[0][0]!;
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Keys, $"SELECT 1 FROM [keys].[SubjectKey] WHERE SubjectId='{oldSubject}'"));
        Assert.Equal("Erased", (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT State FROM [identity].[User] WHERE SubjectId='{oldSubject}'"))[0][0]);
        Assert.NotNull((await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT ErasedAt FROM [privacy].[Subject] WHERE Id='{oldSubject}'"))[0][0]);
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Keys, $"SELECT 1 FROM [keys].[SubjectKey] WHERE SubjectId='{heldSubject}' AND GroupCode='Contracts'"));
        Assert.Single(await SqlFixture.QueryAsync(app.Sql.Keys, $"SELECT 1 FROM [keys].[SubjectKey] WHERE SubjectId='{heldSubject}' AND GroupCode='Profile'"));
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [privacy].[LegalHold] WHERE SubjectId='{heldSubject}'"));
        Assert.Equal(HttpStatusCode.OK, (await held.Vendor.GetAsync("/api/privacy/my-requests")).StatusCode);

        // A changed rule needs a new approval.
        Assert.Null(await CodeAsync(await admin.PutAsync("/api/privacy/retention/R-01R", new { months = 9 })));
        var rule = (await Browser.JsonAsync(await ceo.GetAsync("/api/privacy/retention"))).GetProperty("rules").EnumerateArray().Single(r => r.GetProperty("code").GetString() == "R-01R");
        Assert.Equal(JsonValueKind.Null, rule.GetProperty("approvedAt").ValueKind);
    }

    private static string? Version(JsonElement view) => view.GetProperty("version").GetString();

    private static async Task<JsonElement> ViewAsync(Browser b, string key) => await Browser.JsonAsync(await b.GetAsync("/api/privacy/requests/" + key));

    private static async Task<string?> CodeAsync(HttpResponseMessage answer) => answer.StatusCode == HttpStatusCode.NoContent ? null : await Browser.CodeAsync(answer);

    private async Task<int> RunAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<RetentionRun>().RunAsync(CancellationToken.None);
    }

    /// <summary>Gives the key and the tracking address from the email.</summary>
    private async Task<(string Key, string Track)> AskAsync(Browser b, string email, string type, string? details)
    {
        var answer = await b.PostAsync("/api/privacy/my-requests", new { type, details });
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var key = (await Browser.JsonAsync(answer)).GetProperty("key").GetString()!;
        var m = Link().Match(app.Mails(email).Last(x => x.Contains(key, StringComparison.Ordinal)));
        Assert.True(m.Success);
        return (key, $"/api/privacy/track/{m.Groups[1].Value}?token={m.Groups[2].Value}");
    }

    private async Task SowAsync(Guid vendor)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OnboardingDbContext>();
        var pii = scope.ServiceProvider.GetRequiredService<IPiiProtector>();
        var application = await db.Applications.FirstAsync(a => a.VendorId == vendor);
        var id = Guid.NewGuid();
        var contract = new Contract { Id = Guid.NewGuid(), VendorId = vendor, SubjectId = application.SubjectId, Kind = "sow", TemplateVersion = "test", ApplicationId = application.Id, State = "Signed", SignedAt = app.Clock.GetUtcNow().UtcDateTime };
        db.Contracts.Add(contract);
        db.Terms.Add(new CommercialTerm
        {
            Id = id,
            ContractId = contract.Id,
            SubjectId = application.SubjectId,
            UnitCode = "IMAGE",
            RateEnc = await pii.ProtectAsync("2", new PiiLocation("onboarding.CommercialTerm", "RateEnc", id, application.SubjectId, DataGroup.Contracts), CancellationToken.None),
            CurrencyCode = "GBP",
            PaymentTermEnc = await pii.ProtectAsync("NET30", new PiiLocation("onboarding.CommercialTerm", "PaymentTermEnc", id, application.SubjectId, DataGroup.Contracts), CancellationToken.None),
            ProposedByUserId = Guid.NewGuid(),
            ProposedAt = app.Clock.GetUtcNow().UtcDateTime,
        });
        await db.SaveChangesAsync();
    }

    private async Task<string> JobAsync(Case c)
    {
        var article = "PRV-A" + Interlocked.Increment(ref articles).ToString(CultureInfo.InvariantCulture);
        var due = DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime).AddDays(30);
        var answer = await c.Pm.PutAsync(string.Create(CultureInfo.InvariantCulture, $"/api/jobs?title={c.Title}&service=GR&article={article}&units=2&unit=IMAGE&due={due:yyyy-MM-dd}&priority=Medium"), Encoding.ASCII.GetBytes("%PDF-1.7 in"), "in.pdf");
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return (await Browser.JsonAsync(answer)).GetProperty("key").GetString()!;
    }

    private static async Task SendAsync(Case c, string key)
    {
        var article = (await Browser.JsonAsync(await c.Pm.GetAsync("/api/jobs/" + key))).GetProperty("article").GetString();
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PutAsync($"/api/assignments/{key}/result", Encoding.ASCII.GetBytes("%PDF-1.7 result"), article + ".pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PostAsync($"/api/assignments/{key}/send", new { amount = 2 })).StatusCode);
    }

    private async Task<Case> CaseAsync()
    {
        var unit = await app.UnitAsync();
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var (pm, pmId, _) = await app.StaffAsync("ProjectManager", unit);
        var customer = (await Browser.JsonAsync(await bu.PostAsync("/api/customers", new { code = "C-" + Guid.NewGuid().ToString("N")[..12], name = "Sample Press", unitId = unit }))).GetProperty("id").GetGuid();
        var title = (await Browser.JsonAsync(await bu.PostAsync($"/api/customers/{customer}/titles", new { activity = "JOURNAL", code = "T-1", name = "Sample Journal", complexity = 2, pm = pmId, isActive = true, cycle = "MONTH", alertDays = 1 }))).GetProperty("id").GetGuid();
        var v = await app.RosterVendorAsync(bu, unit, perDay: 500);
        Assert.Equal(HttpStatusCode.NoContent, (await bu.PostAsync($"/api/customers/{customer}/vendors", new { vendorId = v.VendorId, service = "GR" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await pm.PutAsync($"/api/titles/{title}/rules/GR", new { mode = "auto", pool = "dedicated", method = "primary-secondary", qc = "none", vendors = new List<Guid> { v.VendorId }, version = 0 })).StatusCode);
        return new Case(bu, pm, title, v.VendorId, v.Vendor, v.Email);
    }

    [GeneratedRegex("/privacy-request#id=([0-9a-f]{32})&token=([A-Za-z0-9_-]+)")]
    private static partial Regex Link();

    private sealed record Case(Browser Bu, Browser Pm, Guid Title, Guid VendorId, Browser Vendor, string Email);
}
