using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Vms.Support.Application;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Help requests, the help assistant, the start page, reports and daily emails.</summary>
public sealed class SupportTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private static int articles;

    [Fact]
    public async Task A_help_request_is_answered_by_the_right_team()
    {
        var (email, vendor) = await VendorAsync();
        var (hr, _, hrEmail) = await app.StaffAsync("HrTeam");
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");
        var (pm, _, _) = await app.StaffAsync("ProjectManager", await app.UnitAsync());
        Assert.Equal("choose", await Browser.CodeAsync(await vendor.PostAsync("/api/my-help", new { category = "X", text = "My question" })));
        Assert.Equal("help-text", await Browser.CodeAsync(await vendor.PostAsync("/api/my-help", new { category = "HR", text = " a " })));
        var key = (await Browser.JsonAsync(await vendor.PostAsync("/api/my-help", new { category = "HR", text = "When does my contract end?" }))).GetProperty("key").GetString()!;
        Assert.StartsWith("HLP-", key, StringComparison.Ordinal);
        Assert.Contains("/help/requests/" + key, app.Mail(hrEmail), StringComparison.Ordinal);
        Assert.DoesNotContain("contract end", app.Mail(hrEmail), StringComparison.Ordinal);
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT BodyEnc FROM [support].[TicketMessage]"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("contract"u8)));

        // HR answers. Technology Admin and others do not see it.
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/help/requests/" + key)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pm.GetAsync("/api/help/requests/" + key)).StatusCode);
        Assert.Equal("not-found", await CodeAsync(await admin.PostAsync("/api/help/requests/" + key, new { text = "Mine", version = "AAAA" })));
        Assert.Equal(HttpStatusCode.Forbidden, (await pm.PostAsync("/api/my-help", new { category = "HR", text = "From staff" })).StatusCode);
        Assert.Contains((await Browser.JsonAsync(await hr.GetAsync("/api/help/requests"))).EnumerateArray(), t => t.GetProperty("key").GetString() == key);
        Assert.Equal(HttpStatusCode.Forbidden, (await vendor.GetAsync("/api/help/requests/" + key)).StatusCode);
        var view = await Browser.JsonAsync(await hr.GetAsync("/api/help/requests/" + key));
        Assert.Equal("When does my contract end?", view.GetProperty("messages")[0].GetProperty("text").GetString());
        Assert.Equal("changed-elsewhere", await CodeAsync(await hr.PostAsync("/api/help/requests/" + key, new { text = "In May.", version = "AAAA" })));
        Assert.Null(await CodeAsync(await hr.PostAsync("/api/help/requests/" + key, new { text = "In May.", version = Version(view) })));
        Assert.Contains("Answer to your help request", app.Mail(email), StringComparison.Ordinal);
        Assert.DoesNotContain("In May", app.Mail(email), StringComparison.Ordinal);
        Assert.Equal(1, Count(await TilesAsync(vendor), "Answered help requests"));
        view = await Browser.JsonAsync(await vendor.GetAsync("/api/my-help/" + key));
        Assert.Equal("Answered", view.GetProperty("state").GetString());
        Assert.Null(await CodeAsync(await vendor.PostAsync("/api/my-help/" + key, new { text = "Thank you.", close = true, version = Version(view) })));
        view = await Browser.JsonAsync(await vendor.GetAsync("/api/my-help/" + key));
        Assert.Equal(3, view.GetProperty("messages").GetArrayLength());
        Assert.False(view.GetProperty("mayWrite").GetBoolean());
        Assert.Equal("changed-elsewhere", await CodeAsync(await hr.PostAsync("/api/help/requests/" + key, new { text = "More", version = Version(view) })));

        // Technical queries go to the Technology Admin, and other vendors see nothing.
        var tech = (await Browser.JsonAsync(await vendor.PostAsync("/api/my-help", new { category = "TECH", text = "The upload stops." }))).GetProperty("key").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/help/requests/" + tech)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await hr.GetAsync("/api/help/requests/" + tech)).StatusCode);
        var (_, other) = await VendorAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/my-help/" + tech)).StatusCode);
        Assert.Empty((await Browser.JsonAsync(await other.GetAsync("/api/my-help"))).EnumerateArray());
    }

    [Fact]
    public async Task The_help_assistant_answers_from_the_help_texts()
    {
        var (_, vendor) = await VendorAsync();
        var help = await Browser.JsonAsync(await vendor.GetAsync("/api/help"));
        Assert.Contains(help.GetProperty("topics").EnumerateArray(), t => t.GetProperty("code").GetString() == "bank");
        Assert.DoesNotContain(help.GetProperty("topics").EnumerateArray(), t => t.GetProperty("code").GetString() == "reports");
        Assert.Equal("question", await CodeAsync(await vendor.PostAsync("/api/help/ai", new { question = "x" })));
        Assert.Equal("sensitive-ai", await CodeAsync(await vendor.PostAsync("/api/help/ai", new { question = "I was in hospital, what now?" })));
        Assert.Null(await CodeAsync(await vendor.PostAsync("/api/help/ai", new { question = "Where do I enter my bank account? Call +44 20 7946 0000" })));
        JsonElement ai = default;
        for (var i = 0; i < 100; i++)
        {
            app.Clock.Advance(TimeSpan.FromMilliseconds(500));
            await Task.Delay(100, TestContext.Current.CancellationToken);
            ai = (await Browser.JsonAsync(await vendor.GetAsync("/api/help"))).GetProperty("ai");
            if (ai.GetProperty("state").GetString() != "Requested")
            {
                break;
            }
        }

        Assert.Equal("Ready", ai.GetProperty("state").GetString());
        Assert.Contains("account that pays you", ai.GetProperty("answer").GetString(), StringComparison.Ordinal);
        Assert.Equal("/bank", ai.GetProperty("path").GetString());
        Assert.Null(await CodeAsync(await vendor.PutAsync("/api/help/ai", new { useful = true })));
        Assert.Equal("not-found", await CodeAsync(await vendor.PutAsync("/api/help/ai", new { useful = true })));
    }

    [Fact]
    public async Task The_start_page_and_the_reports_follow_the_role()
    {
        var c = await CaseAsync();
        await FileAsync(c, false);
        await FileAsync(c, true);
        Assert.Equal(1, Count(await TilesAsync(c.Vendor), "New jobs"));
        Assert.Equal(0, Count(await TilesAsync(c.Vendor), "Invoices to check"));
        Assert.Equal(0, Count(await TilesAsync(c.Pm), "Jobs that need a person"));
        var (colleague, _, _) = await app.StaffAsync("ProjectManager", c.Unit);
        Assert.Equal(1, (await Browser.JsonAsync(await c.Pm.PostAsync("/api/invoices/prepare", new { running = true }))).GetProperty("made").GetInt32());
        Assert.Equal(1, Count(await TilesAsync(c.Pm), "Invoices to check"));
        Assert.Equal(0, Count(await TilesAsync(colleague), "Invoices to check"));
        var (finance, _, _) = await app.StaffAsync("FinancialTeam");
        Assert.DoesNotContain(await TilesAsync(finance), t => t.GetProperty("label").GetString() == "Jobs past their date");

        // Reports: only those of the role, counts of the own titles, no names of people.
        Assert.Equal(["applications", "feedback", "invoices", "jobs"], (await ReportsAsync(c.Bu)).Order(StringComparer.Ordinal));
        Assert.Equal(["invoices"], await ReportsAsync(finance));
        var jobs = await Browser.JsonAsync(await c.Pm.PostAsync("/api/reports/jobs", new { }));
        var row = Assert.Single(jobs.GetProperty("rows").EnumerateArray()).EnumerateArray().Select(x => x.GetString()!).ToList();
        Assert.Equal("2", row[3]);
        Assert.DoesNotContain(c.VendorName, jobs.GetRawText(), StringComparison.Ordinal);
        Assert.Empty((await Browser.JsonAsync(await colleague.PostAsync("/api/reports/jobs", new { }))).GetProperty("rows").EnumerateArray());
        Assert.Empty((await Browser.JsonAsync(await c.Pm.PostAsync("/api/reports/jobs", new { from = "2020-01-01", to = "2020-02-01" }))).GetProperty("rows").EnumerateArray());
        Assert.Equal("period", await Browser.CodeAsync(await c.Pm.PostAsync("/api/reports/jobs", new { from = "2026-12-02", to = "2026-12-01" })));
        Assert.Equal(HttpStatusCode.NotFound, (await finance.PostAsync("/api/reports/jobs", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.Pm.PostAsync("/api/reports/none", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Vendor.PostAsync("/api/reports/jobs", new { })).StatusCode);
        Assert.Single((await Browser.JsonAsync(await c.Bu.PostAsync("/api/reports/applications", new { }))).GetProperty("rows").EnumerateArray());
        Assert.Single((await Browser.JsonAsync(await c.Bu.PostAsync("/api/reports/invoices", new { }))).GetProperty("rows").EnumerateArray());
        var csv = Encoding.UTF8.GetString(await (await c.Pm.PostAsync("/api/reports/jobs/csv", new { })).Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Contains("\"'=Sample Journal\"", csv, StringComparison.Ordinal);
        Assert.NotEmpty(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT 1 FROM [audit].[Entry] WHERE ActionCode='report.export'"));
    }

    [Fact]
    public async Task Daily_emails_go_out_once_and_name_no_vendor()
    {
        var c = await CaseAsync("CE", "MSPAGE");
        await FileAsync(c, false, "CE", "MSPAGE");
        var (_, _, financeEmail) = await app.StaffAsync("FinancialTeam");
        var day = NextDay(DayOfWeek.Tuesday, true);

        // The next working day, 8:30 in India.
        app.Clock.Advance(day - app.Clock.GetUtcNow());
        await RunTwiceAsync();
        for (var i = 0; i < 50 && !app.Mails(c.PmEmail).Exists(m => m.Contains("files allocated", StringComparison.Ordinal)); i++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        var mail = Assert.Single(app.Mails(c.PmEmail), m => m.Contains("files allocated", StringComparison.Ordinal));
        Assert.Contains("/jobs/JOB-", mail, StringComparison.Ordinal);
        Assert.DoesNotContain(c.VendorName, mail, StringComparison.Ordinal);
        app.Clock.Advance(NextDay(DayOfWeek.Monday, false) - app.Clock.GetUtcNow());
        await RunTwiceAsync();
        Assert.True(app.Mails(financeEmail).Count(m => m.Contains("Payment Status", StringComparison.Ordinal)) <= 1);
        Assert.NotEmpty(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT 1 FROM [support].[ReportRun] WHERE Code='open-items'"));
    }

    private DateTimeOffset NextDay(DayOfWeek wanted, bool anyWorkingDay)
    {
        var now = app.Clock.GetUtcNow();
        var day = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).AddHours(3);
        do
        {
            day = day.AddDays(1);
        }
        while (anyWorkingDay ? day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday : day.DayOfWeek != wanted);
        return day;
    }

    private async Task RunTwiceAsync()
    {
        for (var i = 0; i < 2; i++)
        {
            await using var scope = app.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<DailyMails>().RunAsync(CancellationToken.None);
        }
    }

    private static string? Version(JsonElement view) => view.GetProperty("version").GetString();

    private static async Task<List<JsonElement>> TilesAsync(Browser b) => [.. (await Browser.JsonAsync(await b.GetAsync("/api/start"))).EnumerateArray()];

    private static int Count(List<JsonElement> tiles, string label) => tiles.Single(t => t.GetProperty("label").GetString() == label).GetProperty("count").GetInt32();

    private static async Task<List<string>> ReportsAsync(Browser b) => [.. (await Browser.JsonAsync(await b.GetAsync("/api/reports"))).GetProperty("reports").EnumerateArray().Select(r => r.GetProperty("code").GetString()!)];

    private static async Task<string?> CodeAsync(HttpResponseMessage answer) => answer.StatusCode == HttpStatusCode.NoContent ? null : await Browser.CodeAsync(answer);

    private async Task<(string Email, Browser Vendor)> VendorAsync()
    {
        var (email, password) = await app.NewAccountAsync(country: "GB");
        return (email, await app.SignedInAsync(email, password));
    }

    private async Task FileAsync(Case c, bool send, string service = "GR", string unitCode = "IMAGE")
    {
        var article = "SUP-" + Interlocked.Increment(ref articles).ToString(CultureInfo.InvariantCulture);
        var due = DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime).AddDays(30);
        var answer = await c.Pm.PutAsync(string.Create(CultureInfo.InvariantCulture, $"/api/jobs?title={c.Title}&service={service}&article={article}&units=2&unit={unitCode}&due={due:yyyy-MM-dd}&priority=Medium"), Encoding.ASCII.GetBytes("%PDF-1.7 in"), "in.pdf");
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var key = (await Browser.JsonAsync(answer)).GetProperty("key").GetString()!;
        if (send)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PutAsync($"/api/assignments/{key}/result", Encoding.ASCII.GetBytes("%PDF-1.7 result"), article + ".pdf")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PostAsync($"/api/assignments/{key}/send", new { amount = 2 })).StatusCode);
        }
    }

    private async Task<Case> CaseAsync(string service = "GR", string unitCode = "IMAGE")
    {
        var unit = await app.UnitAsync();
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var (pm, pmId, pmEmail) = await app.StaffAsync("ProjectManager", unit);
        var customer = (await Browser.JsonAsync(await bu.PostAsync("/api/customers", new { code = "C-" + Guid.NewGuid().ToString("N")[..12], name = "Sample Press", unitId = unit }))).GetProperty("id").GetGuid();
        var title = (await Browser.JsonAsync(await bu.PostAsync($"/api/customers/{customer}/titles", new { activity = "JOURNAL", code = "T-1", name = "=Sample Journal", complexity = 2, pm = pmId, isActive = true, cycle = "MONTH", alertDays = 1 }))).GetProperty("id").GetGuid();
        var v = await app.RosterVendorAsync(bu, unit, service, 500);
        Assert.NotEmpty(unitCode);
        Assert.Equal(HttpStatusCode.NoContent, (await bu.PostAsync($"/api/customers/{customer}/vendors", new { vendorId = v.VendorId, service })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await pm.PutAsync($"/api/titles/{title}/rules/{service}", new { mode = "auto", pool = "dedicated", method = "primary-secondary", qc = "none", vendors = new List<Guid> { v.VendorId }, version = 0 })).StatusCode);
        return new Case(bu, pm, pmEmail, unit, title, v.Vendor, v.Name);
    }

    private sealed record Case(Browser Bu, Browser Pm, string PmEmail, Guid Unit, Guid Title, Browser Vendor, string VendorName);
}
