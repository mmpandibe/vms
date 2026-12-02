using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Vms.Billing.Application;
using Vms.Notifications.Application;
using Vms.Onboarding.Data;
using Vms.Security;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Invoices from completed files to payment.</summary>
public sealed class InvoiceTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private static int articles;

    [Fact]
    public async Task An_invoice_goes_from_the_files_to_the_payment()
    {
        var c = await CaseAsync();
        await SowAsync(c.VendorId, 2.5m);
        await FileAsync(c, 10);
        await FileAsync(c, 4);

        // The running month is only prepared when a person wants it.
        Assert.Equal(0, await PrepareAsync(c.Pm, false));
        Assert.Equal(1, await PrepareAsync(c.Pm, true));
        Assert.Equal(0, await PrepareAsync(c.Pm, true));
        var key = await KeyAsync(c.Pm);
        Assert.Contains("Ready for Review", app.Mail(c.PmEmail), StringComparison.Ordinal);
        Assert.Contains("/invoices/" + key, app.Mail(c.BuEmail), StringComparison.Ordinal);
        var view = await ViewAsync(c.Pm, key);
        Assert.Equal(35m, view.GetProperty("total").GetDecimal());
        Assert.Equal("sow", view.GetProperty("rateSource").GetString());
        Assert.Equal(2, view.GetProperty("lines").GetArrayLength());

        // Not visible before the approval, and not for Finance before the vendor accepted.
        Assert.Equal(HttpStatusCode.NotFound, (await c.Vendor.GetAsync("/api/my-invoices/" + key)).StatusCode);
        var (first, _, _) = await app.StaffAsync("FinancialTeam");
        Assert.Equal(HttpStatusCode.NotFound, (await first.GetAsync("/api/invoices/" + key)).StatusCode);

        // The amount is corrected with a reason.
        var line = view.GetProperty("lines").EnumerateArray().Single(l => l.GetProperty("units").GetDecimal() == 10).GetProperty("id").GetGuid();
        Assert.Equal("invoice-units", await CodeAsync(await c.Pm.PutAsync($"/api/invoices/{key}/lines/{line}", new { units = -1, reason = "Wrong", version = Version(view) })));
        Assert.Equal("reason", await CodeAsync(await c.Pm.PutAsync($"/api/invoices/{key}/lines/{line}", new { units = 8, version = Version(view) })));
        Assert.Equal("not-found", await CodeAsync(await c.Pm.PutAsync($"/api/invoices/{key}/lines/{Guid.NewGuid()}", new { units = 8, reason = "Two pages were empty.", version = Version(view) })));
        Assert.Null(await CodeAsync(await c.Pm.PutAsync($"/api/invoices/{key}/lines/{line}", new { units = 8, reason = "Two pages were empty.", version = Version(view) })));
        Assert.Equal("changed-elsewhere", await CodeAsync(await c.Pm.PostAsync($"/api/invoices/{key}/approve", new { version = Version(view) })));
        view = await ViewAsync(c.Pm, key);
        Assert.Equal(30m, view.GetProperty("total").GetDecimal());
        Assert.Null(await CodeAsync(await c.Pm.PostAsync($"/api/invoices/{key}/approve", new { version = Version(view) })));

        // The vendor rejects, the Project Manager approves again, the vendor accepts.
        Assert.Contains("/my-invoices/" + key, app.Mail(c.VendorEmail), StringComparison.Ordinal);
        Assert.DoesNotContain("30.00", app.Mail(c.VendorEmail), StringComparison.Ordinal);
        var mine = await Browser.JsonAsync(await c.Vendor.GetAsync("/api/my-invoices/" + key));
        Assert.Equal(30m, mine.GetProperty("total").GetDecimal());
        Assert.True(mine.GetProperty("may").GetProperty("answer").GetBoolean());
        Assert.Equal("choose", await AnswerAsync(c.Vendor, key, new { version = Version(mine) }));
        Assert.Equal("reason", await AnswerAsync(c.Vendor, key, new { accept = false, version = Version(mine) }));
        Assert.Null(await AnswerAsync(c.Vendor, key, new { accept = false, reason = "Please count all ten.", version = Version(mine) }));
        Assert.Contains("rejected by the vendor", app.Mail(c.PmEmail), StringComparison.Ordinal);
        Assert.DoesNotContain("count all ten", app.Mail(c.PmEmail), StringComparison.Ordinal);
        view = await ViewAsync(c.Pm, key);
        Assert.Equal("Please count all ten.", view.GetProperty("activity")[0].GetProperty("reason").GetString());
        Assert.Null(await CodeAsync(await c.Bu.PostAsync($"/api/invoices/{key}/approve", new { version = Version(view) })));
        mine = await Browser.JsonAsync(await c.Vendor.GetAsync("/api/my-invoices/" + key));
        Assert.Null(await AnswerAsync(c.Vendor, key, new { accept = true, version = Version(mine) }));
        Assert.Equal("not-found", await AnswerAsync(c.Vendor, key, new { accept = true, version = Version(mine) }));

        // Finance returns it once, then one person approves and another one pays.
        view = await ViewAsync(first, key);
        Assert.Equal(30m, view.GetProperty("total").GetDecimal());
        Assert.Null(await CodeAsync(await first.PostAsync($"/api/invoices/{key}/finance", new { accept = false, reason = "Please check line one.", version = Version(view) })));
        view = await ViewAsync(c.Pm, key);
        Assert.Null(await CodeAsync(await c.Pm.PostAsync($"/api/invoices/{key}/approve", new { version = Version(view) })));
        mine = await Browser.JsonAsync(await c.Vendor.GetAsync("/api/my-invoices/" + key));
        Assert.Null(await AnswerAsync(c.Vendor, key, new { accept = true, version = Version(mine) }));
        view = await ViewAsync(first, key);
        Assert.Null(await CodeAsync(await first.PostAsync($"/api/invoices/{key}/finance", new { accept = true, version = Version(view) })));
        view = await ViewAsync(first, key);
        Assert.False(view.GetProperty("may").GetProperty("pay").GetBoolean());
        Assert.Equal("invoice-own", await CodeAsync(await first.PostAsync($"/api/invoices/{key}/paid", new { paidOn = Today(), version = Version(view) })));
        var (second, _, _) = await app.StaffAsync("FinancialTeam");
        view = await ViewAsync(second, key);
        Assert.Equal("invoice-paid-on", await CodeAsync(await second.PostAsync($"/api/invoices/{key}/paid", new { paidOn = Today().AddDays(1), version = Version(view) })));
        Assert.Equal("invoice-paid-on", await CodeAsync(await second.PostAsync($"/api/invoices/{key}/paid", new { paidOn = Today().AddDays(-1), version = Version(view) })));
        Assert.Null(await CodeAsync(await second.PostAsync($"/api/invoices/{key}/paid", new { paidOn = Today(), reference = "SAMPLE-REF-1", version = Version(view) })));
        mine = await Browser.JsonAsync(await c.Vendor.GetAsync("/api/my-invoices/" + key));
        Assert.Equal("Paid", mine.GetProperty("state").GetString());
        Assert.Equal("SAMPLE-REF-1", mine.GetProperty("payment").GetProperty("reference").GetString());
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT ReferenceEnc FROM [billing].[Payment] WHERE ReferenceEnc IS NOT NULL"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("SAMPLE"u8)));
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT ReasonEnc FROM [billing].[InvoiceStateChange] WHERE ReasonEnc IS NOT NULL"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("pages"u8)));
    }

    [Fact]
    public async Task Without_a_contract_the_BU_Head_enters_the_rate()
    {
        var c = await CaseAsync();
        await FileAsync(c, 10);
        Assert.Equal(1, await PrepareAsync(c.Pm, true));
        var key = await KeyAsync(c.Pm);
        var view = await ViewAsync(c.Pm, key);
        Assert.Equal(JsonValueKind.Null, view.GetProperty("total").ValueKind);
        Assert.Equal("invoice-no-rate", await CodeAsync(await c.Pm.PostAsync($"/api/invoices/{key}/approve", new { version = Version(view) })));
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Pm.PutAsync($"/api/invoices/{key}/rate", new { rate = 2, currency = "GBP", paymentTerm = "NET30", reason = "Agreed", version = Version(view) })).StatusCode);
        Assert.Equal("invoice-rate", await CodeAsync(await c.Bu.PutAsync($"/api/invoices/{key}/rate", new { rate = 0, currency = "GBP", paymentTerm = "NET30", reason = "Agreed", version = Version(view) })));
        Assert.Equal("invoice-rate", await CodeAsync(await c.Bu.PutAsync($"/api/invoices/{key}/rate", new { rate = 2, currency = "XXX", paymentTerm = "NET30", reason = "Agreed", version = Version(view) })));
        Assert.Equal("reason", await CodeAsync(await c.Bu.PutAsync($"/api/invoices/{key}/rate", new { rate = 2, currency = "GBP", paymentTerm = "NET30", version = Version(view) })));
        Assert.Null(await CodeAsync(await c.Bu.PutAsync($"/api/invoices/{key}/rate", new { rate = 1.5, currency = "GBP", paymentTerm = "NET15", reason = "Agreed by phone", version = Version(view) })));
        Assert.Equal(15m, (await ViewAsync(c.Pm, key)).GetProperty("total").GetDecimal());

        // A rate in another unit is no rate, and a rate of the contract is not changed here.
        var d = await CaseAsync();
        await SowAsync(d.VendorId, 2m, "PDFPAGE");
        await FileAsync(d, 1);
        Assert.Equal(1, await PrepareAsync(d.Bu, true));
        Assert.Equal(JsonValueKind.Null, (await ViewAsync(d.Pm, await KeyAsync(d.Pm))).GetProperty("rateSource").ValueKind);
        var e = await CaseAsync();
        await SowAsync(e.VendorId, 2m);
        await FileAsync(e, 1);
        await PrepareAsync(e.Pm, true);
        var withSow = await KeyAsync(e.Pm);
        Assert.Equal("not-found", await CodeAsync(await e.Bu.PutAsync($"/api/invoices/{withSow}/rate", new { rate = 9, currency = "GBP", paymentTerm = "NET30", reason = "More", version = Version(await ViewAsync(e.Bu, withSow)) })));
    }

    [Fact]
    public async Task Only_the_right_people_see_and_decide()
    {
        var c = await CaseAsync();
        await SowAsync(c.VendorId, 2m);
        await FileAsync(c, 3);
        await PrepareAsync(c.Pm, true);
        var key = await KeyAsync(c.Pm);
        var version = Version(await ViewAsync(c.Pm, key));
        var (colleague, _, _) = await app.StaffAsync("ProjectManager", c.Unit);
        var (elsewhere, _, _) = await app.StaffAsync("BuHead", await app.UnitAsync());
        var (manager, _, _) = await app.StaffAsync("Manager", c.Unit);
        var (leader, _, _) = await app.StaffAsync("TeamLeader", c.Unit);
        foreach (var other in new List<Browser> { colleague, elsewhere })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/invoices/" + key)).StatusCode);
            Assert.Equal("not-found", await CodeAsync(await other.PostAsync($"/api/invoices/{key}/approve", new { version })));
            Assert.Equal("not-found", await CodeAsync(await other.PostAsync($"/api/invoices/{key}/ai")));
            Assert.Equal(0, (await Browser.JsonAsync(await other.PostAsync("/api/invoices/search", new { }))).GetProperty("total").GetInt32());
            Assert.Equal(0, await PrepareAsync(other, true));
        }

        Assert.Equal(6m, (await ViewAsync(manager, key)).GetProperty("total").GetDecimal());
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsync($"/api/invoices/{key}/approve", new { version })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.GetAsync("/api/invoices/" + key)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Pm.PostAsync($"/api/invoices/{key}/finance", new { accept = true, version })).StatusCode);
        Assert.Null(await CodeAsync(await c.Pm.PostAsync($"/api/invoices/{key}/approve", new { version })));
        var stranger = await CaseAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Vendor.GetAsync("/api/my-invoices/" + key)).StatusCode);
        Assert.Equal("not-found", await AnswerAsync(stranger.Vendor, key, new { accept = true, version }));
        var mine = await Browser.JsonAsync(await c.Vendor.GetAsync("/api/my-invoices/" + key));
        Assert.Null(await AnswerAsync(c.Vendor, key, new { accept = true, version = Version(mine) }));

        // Finance proves again who decides.
        var (finance, _, _) = await app.StaffAsync("FinancialTeam");
        app.Clock.Advance(TimeSpan.FromMinutes(11));
        Assert.Equal("prove-again", await CodeAsync(await finance.PostAsync($"/api/invoices/{key}/finance", new { accept = true })));
    }

    [Fact]
    public async Task Time_reminds_and_escalates_but_never_approves()
    {
        var c = await CaseAsync();
        await SowAsync(c.VendorId, 2m);
        await FileAsync(c, 3);
        await SqlFixture.QueryAsync(app.Sql.Data, $"UPDATE c SET ChangedAt = DATEADD(day, -40, c.ChangedAt) FROM [work].[JobStateChange] c JOIN [work].[Job] j ON j.Id = c.JobId WHERE j.VendorId = '{c.VendorId}'");
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<Invoices>().PrepareAsync(null, false, CancellationToken.None);
        }

        Assert.Equal(1, app.Mails(c.PmEmail).Count(m => m.Contains("Ready for Review and Approval\n", StringComparison.Ordinal) || m.Contains("Ready for Review and Approval\r", StringComparison.Ordinal)));
        await SqlFixture.QueryAsync(app.Sql.Data, $"UPDATE r SET DueAt = DATEADD(day, -15, r.DueAt) FROM [notifications].[Chaser] r JOIN [billing].[Invoice] i ON i.Id = r.RecordId WHERE i.VendorId = '{c.VendorId}'");
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<Reminders>().SendDueAsync(CancellationToken.None);
        }

        for (var i = 0; i < 50 && !app.Mails(c.BuEmail).Exists(m => m.Contains("escalation", StringComparison.Ordinal)); i++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Contains(app.Mails(c.BuEmail), m => m.Contains("escalation", StringComparison.Ordinal));
        Assert.Contains(app.Mails(c.PmEmail), m => m.Contains("(reminder)", StringComparison.Ordinal));
        Assert.Equal("PmReview", (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT State FROM [billing].[Invoice] WHERE VendorId='{c.VendorId}'"))[0][0]);
    }

    [Fact]
    public async Task Two_decisions_at_once_count_once_and_AI_gets_no_names()
    {
        var c = await CaseAsync();
        await SowAsync(c.VendorId, 2m);
        await FileAsync(c, 3, 9);
        var made = await Task.WhenAll(PrepareAsync(c.Pm, true), PrepareAsync(c.Bu, true));
        Assert.Equal(1, made.Sum());
        var key = await KeyAsync(c.Pm);
        Assert.Null(await CodeAsync(await c.Pm.PostAsync($"/api/invoices/{key}/ai")));
        JsonElement ai = default;
        for (var i = 0; i < 100; i++)
        {
            app.Clock.Advance(TimeSpan.FromMilliseconds(500));
            await Task.Delay(100, TestContext.Current.CancellationToken);
            ai = (await ViewAsync(c.Pm, key)).GetProperty("ai");
            if (ai.GetProperty("state").GetString() != "Requested")
            {
                break;
            }
        }

        Assert.Equal("Ready", ai.GetProperty("state").GetString());
        Assert.Contains("Line 1 bills 9", ai.GetProperty("items").GetString(), StringComparison.Ordinal);
        Assert.Equal("lines,rate", Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT r.FieldsSent FROM [assistant].[AgentRun] r JOIN [billing].[Invoice] i ON i.Id=r.RecordId WHERE i.RecordKey='{key}'"))[0]);
        Assert.Null(await CodeAsync(await c.Pm.PutAsync($"/api/invoices/{key}/ai", new { useful = true })));
        Assert.Equal("PmReview", (await ViewAsync(c.Pm, key)).GetProperty("state").GetString());
        var version = Version(await ViewAsync(c.Pm, key));
        var codes = await Task.WhenAll(ApproveAsync(c.Pm, key, version), ApproveAsync(c.Bu, key, version));
        Assert.Single(codes, code => code is null);
    }

    private static string? Version(JsonElement view) => view.GetProperty("version").GetString();

    private static async Task<JsonElement> ViewAsync(Browser b, string key) => await Browser.JsonAsync(await b.GetAsync("/api/invoices/" + key));

    private static async Task<string?> ApproveAsync(Browser b, string key, string? version) => await CodeAsync(await b.PostAsync($"/api/invoices/{key}/approve", new { version }));

    private static async Task<string?> AnswerAsync(Browser b, string key, object body) => await CodeAsync(await b.PostAsync($"/api/my-invoices/{key}/answer", body));

    private static async Task<int> PrepareAsync(Browser b, bool running) => (await Browser.JsonAsync(await b.PostAsync("/api/invoices/prepare", new { running }))).GetProperty("made").GetInt32();

    private static async Task<string> KeyAsync(Browser b) => Assert.Single((await Browser.JsonAsync(await b.PostAsync("/api/invoices/search", new { }))).GetProperty("invoices").EnumerateArray()).GetProperty("key").GetString()!;

    private static async Task<string?> CodeAsync(HttpResponseMessage answer) => answer.StatusCode == HttpStatusCode.NoContent ? null : await Browser.CodeAsync(answer);

    private DateOnly Today() => DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime.AddHours(5.5));

    /// <summary>A signed SOW, as the steps of onboarding leave it.</summary>
    private async Task SowAsync(Guid vendor, decimal rate, string unit = "IMAGE")
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OnboardingDbContext>();
        var pii = scope.ServiceProvider.GetRequiredService<IPiiProtector>();
        var application = db.Applications.Single(a => a.VendorId == vendor);
        var now = app.Clock.GetUtcNow().UtcDateTime;
        var contract = new Contract { Id = Guid.NewGuid(), VendorId = vendor, SubjectId = application.SubjectId, Kind = "sow", TemplateVersion = "test", ApplicationId = application.Id, State = "Signed", SignedAt = now };
        var id = Guid.NewGuid();
        db.Contracts.Add(contract);
        db.Terms.Add(new CommercialTerm
        {
            Id = id,
            ContractId = contract.Id,
            SubjectId = application.SubjectId,
            UnitCode = unit,
            RateEnc = await pii.ProtectAsync(rate.ToString(CultureInfo.InvariantCulture), new PiiLocation("onboarding.CommercialTerm", "RateEnc", id, application.SubjectId, DataGroup.Contracts), CancellationToken.None),
            CurrencyCode = "GBP",
            PaymentTermEnc = await pii.ProtectAsync("NET30", new PiiLocation("onboarding.CommercialTerm", "PaymentTermEnc", id, application.SubjectId, DataGroup.Contracts), CancellationToken.None),
            ProposedByUserId = Guid.NewGuid(),
            ProposedAt = now,
        });
        await db.SaveChangesAsync();
    }

    /// <summary>A job that is completed.</summary>
    private async Task FileAsync(Case c, int units, int? sent = null)
    {
        var article = "INV-A" + Interlocked.Increment(ref articles).ToString(CultureInfo.InvariantCulture);
        var due = DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime).AddDays(30);
        var answer = await c.Pm.PutAsync(string.Create(CultureInfo.InvariantCulture, $"/api/jobs?title={c.Title}&service=GR&article={article}&units={units}&unit=IMAGE&due={due:yyyy-MM-dd}&priority=Medium"), Encoding.ASCII.GetBytes("%PDF-1.7 in"), "in.pdf");
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var key = (await Browser.JsonAsync(answer)).GetProperty("key").GetString()!;
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PutAsync($"/api/assignments/{key}/result", Encoding.ASCII.GetBytes("%PDF-1.7 result"), article + ".pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PostAsync($"/api/assignments/{key}/send", new { amount = sent ?? units, reason = "As agreed" })).StatusCode);
    }

    private async Task<Case> CaseAsync()
    {
        var unit = await app.UnitAsync();
        var (bu, _, buEmail) = await app.StaffAsync("BuHead", unit);
        var (pm, pmId, pmEmail) = await app.StaffAsync("ProjectManager", unit);
        var customer = (await Browser.JsonAsync(await bu.PostAsync("/api/customers", new { code = "C-" + Guid.NewGuid().ToString("N")[..12], name = "Sample Press", unitId = unit }))).GetProperty("id").GetGuid();
        var title = (await Browser.JsonAsync(await bu.PostAsync($"/api/customers/{customer}/titles", new { activity = "JOURNAL", code = "T-1", name = "Sample Journal", complexity = 2, pm = pmId, isActive = true, cycle = "MONTH", alertDays = 1 }))).GetProperty("id").GetGuid();
        var v = await app.RosterVendorAsync(bu, unit, perDay: 500);
        Assert.Equal(HttpStatusCode.NoContent, (await bu.PostAsync($"/api/customers/{customer}/vendors", new { vendorId = v.VendorId, service = "GR" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await pm.PutAsync($"/api/titles/{title}/rules/GR", new { mode = "auto", pool = "dedicated", method = "primary-secondary", qc = "none", vendors = new List<Guid> { v.VendorId }, version = 0 })).StatusCode);
        return new Case(bu, buEmail, pm, pmEmail, unit, title, v.VendorId, v.Vendor, v.Email);
    }

    private sealed record Case(Browser Bu, string BuEmail, Browser Pm, string PmEmail, Guid Unit, Guid Title, Guid VendorId, Browser Vendor, string VendorEmail);
}
