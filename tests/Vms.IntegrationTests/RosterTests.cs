using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Vms.Notifications.Application;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Contracts, bank details, capacity and the active roster.</summary>
public sealed partial class RosterTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private static readonly object Terms = new { unit = "IMAGE", rate = 4.25m, currency = "GBP", budgetHours = 120m, paymentTerm = "NET30" };

    [Fact]
    public async Task From_the_rate_to_the_active_roster()
    {
        var c = await AcceptedAsync();
        Assert.Equal("BU Head", (await DetailAsync(c.Bu, c.Key)).GetProperty("assignee").GetString());
        Assert.Contains("enter the agreed rate", app.Mail(c.BuEmail), StringComparison.Ordinal);
        Assert.Null(await StepAsync(c.Bu, c.Key, new { action = "propose", terms = Terms }));
        Assert.Equal("HR Team", (await DetailAsync(c.Hr, c.Key)).GetProperty("assignee").GetString());
        Assert.Equal("4.25 GBP", (await ContractAsync(c.Hr, c.Key)).GetProperty("terms")[0].GetProperty("value").GetString());
        Assert.Empty((await MineAsync(c.Vendor)).EnumerateArray());
        Assert.Null(await StepAsync(c.Hr, c.Key, new { action = "send" }));
        Assert.Contains("/contracts", app.Mail(c.Email), StringComparison.Ordinal);

        // MSA first, then the SOW with the rate.
        var mine = (await MineAsync(c.Vendor)).EnumerateArray().ToDictionary(x => x.GetProperty("kind").GetString()!);
        Assert.Contains("4.25 GBP", mine["sow"].GetProperty("text").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain("120", mine["sow"].GetProperty("text").GetString(), StringComparison.Ordinal);
        Assert.Equal("msa-first", await SignAsync(c.Vendor, mine["sow"]));
        Assert.Equal("agree", await SignAsync(c.Vendor, mine["msa"], false));
        Assert.Null(await SignAsync(c.Vendor, mine["msa"]));
        Assert.Null(await SignAsync(c.Vendor, mine["sow"]));
        Assert.Equal("nothing-to-sign", await SignAsync(c.Vendor, mine["sow"]));
        var status = (await StatusAsync(c.Vendor))[0];
        Assert.Equal("Onboarding", status.GetProperty("state").GetString());
        Assert.Equal(["bank", "capacity"], status.GetProperty("todo").EnumerateArray().Select(t => t.GetString()));
        var signed = Encoding.UTF8.GetString(await (await c.Vendor.GetAsync($"/api/contracts/{mine["sow"].GetProperty("id").GetGuid()}/file")).Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Contains("Signed by: Asha Sample", signed, StringComparison.Ordinal);

        Assert.Null(await BankAsync(c.Vendor));
        Assert.Equal("Onboarding", (await StatusAsync(c.Vendor))[0].GetProperty("state").GetString());
        Assert.Equal("capacity", await Browser.CodeAsync(await c.Vendor.PutAsync("/api/capacity/GR", new { unit = "WORD", perDay = 30 })));
        Assert.Equal("capacity", await Browser.CodeAsync(await c.Vendor.PutAsync("/api/capacity/GR", new { unit = "IMAGE", perDay = 0 })));
        Assert.Equal("not-found", await Browser.CodeAsync(await c.Vendor.PutAsync("/api/capacity/CE", new { unit = "WORD", perDay = 30 })));
        var (_, _, financeEmail) = await app.StaffAsync("FinancialTeam");
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PutAsync("/api/capacity/GR", new { unit = "IMAGE", perDay = 30 })).StatusCode);
        Assert.Equal("Active", (await StatusAsync(c.Vendor))[0].GetProperty("state").GetString());
        Assert.Contains("/finance", app.Mail(financeEmail), StringComparison.Ordinal);
        Assert.Contains("active roster", app.Mail(c.BuEmail), StringComparison.Ordinal);
        Assert.Contains("active roster", app.Mail(c.Email), StringComparison.Ordinal);

        // Rates and signers are never readable in the database.
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT RateEnc FROM [onboarding].[CommercialTerm]"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("4.25"u8)));
    }

    [Fact]
    public async Task Only_the_right_people_act_on_a_contract_and_nobody_sends_the_own_rate()
    {
        var c = await AcceptedAsync();
        var (otherBu, _, _) = await app.StaffAsync("BuHead", await app.UnitAsync());
        var (manager, _, _) = await app.StaffAsync("Manager", c.Unit);
        var (leader, _, _) = await app.StaffAsync("TeamLeader", c.Unit);
        Assert.Equal("not-found", await PostStepAsync(otherBu, c.Key, new { action = "propose", terms = Terms }));
        Assert.Equal("not-allowed", await StepAsync(c.Hr, c.Key, new { action = "propose", terms = Terms }));
        Assert.Equal("not-allowed", await StepAsync(c.Bu, c.Key, new { action = "send" }));
        foreach (var (terms, problem) in new (object, string)[]
        {
            (new { unit = "IMAGE", rate = 0m, currency = "GBP", paymentTerm = "NET30" }, "rate"), (new { unit = "IMAGE", rate = 1.23456m, currency = "GBP", paymentTerm = "NET30" }, "rate"),
            (new { unit = "PDFPAGE", rate = 1m, currency = "GBP", paymentTerm = "NET30" }, "terms"), (new { unit = "IMAGE", rate = 1m, currency = "XXX", paymentTerm = "NET30" }, "terms"),
            (new { unit = "IMAGE", rate = 1m, currency = "GBP", paymentTerm = "NET1" }, "terms"), (new { unit = "IMAGE", rate = 1m, currency = "GBP", paymentTerm = "NET30", budgetHours = -1m }, "hours"),
        })
        {
            Assert.Equal(problem, await StepAsync(c.Bu, c.Key, new { action = "propose", terms }));
        }

        Assert.Null(await StepAsync(c.Bu, c.Key, new { action = "propose", terms = Terms }));
        Assert.Equal(3 + 1, (await ContractAsync(manager, c.Key)).GetProperty("terms").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, (await ContractAsync(leader, c.Key)).GetProperty("terms").ValueKind);
        Assert.Equal("not-allowed", await StepAsync(manager, c.Key, new { action = "propose", terms = Terms }));

        // HR saw an older rate.
        var old = (await ContractAsync(c.Hr, c.Key)).GetProperty("termId").GetGuid();
        Assert.Null(await StepAsync(c.Bu, c.Key, new { action = "propose", terms = new { unit = "IMAGE", rate = 9m, currency = "GBP", paymentTerm = "NET30" } }));
        Assert.Equal("changed-elsewhere", await PostStepAsync(c.Hr, c.Key, new { action = "send", termId = old }));

        // A person with both roles is still not a second person.
        var proposer = (Guid)(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT k.ProposedByUserId FROM [onboarding].[Contract] k JOIN [onboarding].[Application] a ON a.Id=k.ApplicationId WHERE a.RecordKey='{c.Key}'"))[0][0]!;
        Assert.Equal(c.BuId, proposer);
        await SqlFixture.QueryAsync(app.Sql.Data, $"UPDATE t SET ProposedByUserId='{c.HrId}' FROM [onboarding].[CommercialTerm] t JOIN [onboarding].[Contract] k ON k.Id=t.ContractId JOIN [onboarding].[Application] a ON a.Id=k.ApplicationId WHERE a.RecordKey='{c.Key}'");
        Assert.Equal("second-person", await StepAsync(c.Hr, c.Key, new { action = "send" }));
    }

    [Fact]
    public async Task A_contract_can_go_back_from_HR_and_from_the_vendor()
    {
        var c = await AcceptedAsync();
        Assert.Null(await StepAsync(c.Bu, c.Key, new { action = "propose", terms = Terms }));
        Assert.Equal("reason", await StepAsync(c.Hr, c.Key, new { action = "return" }));
        Assert.Null(await StepAsync(c.Hr, c.Key, new { action = "return", reason = "The rate is above the budget." }));
        Assert.Equal("BU Head", (await DetailAsync(c.Bu, c.Key)).GetProperty("assignee").GetString());
        Assert.Contains("sent back", app.Mail(c.BuEmail), StringComparison.Ordinal);
        Assert.Contains("above the budget", (await DetailAsync(c.Bu, c.Key)).GetProperty("activity").GetRawText(), StringComparison.Ordinal);
        Assert.Null(await StepAsync(c.Bu, c.Key, new { action = "propose", terms = Terms }));
        Assert.Null(await StepAsync(c.Hr, c.Key, new { action = "send" }));
        var sow = await SowAsync(c.Vendor);
        Assert.Equal("reason", await Browser.CodeAsync(await c.Vendor.PostAsync($"/api/contracts/{sow.GetProperty("id").GetGuid()}/return", new { termId = sow.GetProperty("termId").GetGuid() })));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PostAsync($"/api/contracts/{sow.GetProperty("id").GetGuid()}/return", new { reason = "Please pay 5 GBP.", termId = sow.GetProperty("termId").GetGuid() })).StatusCode);

        // An old window cannot sign a contract that went back, and later not an older rate.
        Assert.Equal("nothing-to-sign", await SignAsync(c.Vendor, sow));
        Assert.Null(await StepAsync(c.Bu, c.Key, new { action = "propose", terms = new { unit = "IMAGE", rate = 5m, currency = "GBP", paymentTerm = "NET30" } }));
        Assert.Null(await StepAsync(c.Hr, c.Key, new { action = "send" }));
        Assert.Equal("changed-elsewhere", await SignAsync(c.Vendor, sow));
        Assert.Null(await SignAllAsync(c.Vendor));
        Assert.Equal(3L, Convert.ToInt64((await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT COUNT(*) FROM [onboarding].[CommercialTerm] t JOIN [onboarding].[Contract] k ON k.Id=t.ContractId JOIN [onboarding].[Application] a ON a.Id=k.ApplicationId WHERE a.RecordKey='{c.Key}'"))[0][0], System.Globalization.CultureInfo.InvariantCulture));

        // What the vendor sees has no entries of the steps inside, and no reasons.
        Assert.DoesNotContain("budget", (await Browser.JsonAsync(await c.Vendor.GetAsync("/api/onboarding"))).GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Signed_contracts_open_only_for_HR_Finance_and_the_vendor()
    {
        var c = await ActiveAsync();
        var (finance, _, _) = await app.StaffAsync("FinancialTeam");
        var (ceo, _, _) = await app.StaffAsync("CEO");
        var other = await AcceptedAsync();
        var sow = await SowAsync(c.Vendor);
        var id = sow.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await other.Vendor.GetAsync($"/api/contracts/{id}/file")).StatusCode);
        Assert.Equal("nothing-to-sign", await Browser.CodeAsync(await other.Vendor.PostAsync($"/api/contracts/{id}/sign", new { way = "typed", name = "Other Person", agree = true, termId = sow.GetProperty("termId").GetGuid() })));
        Assert.Equal(HttpStatusCode.NotFound, (await c.Bu.GetAsync($"/api/applications/{c.Key}/files/sow")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ceo.GetAsync($"/api/applications/{c.Key}/files/msa")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.Hr.GetAsync($"/api/applications/{c.Key}/files/msa")).StatusCode);
        Assert.Equal(2, (await ContractAsync(c.Hr, c.Key)).GetProperty("files").GetArrayLength());
        Assert.Equal(0, (await ContractAsync(c.Bu, c.Key)).GetProperty("files").GetArrayLength());
        var list = (await Browser.JsonAsync(await finance.GetAsync("/api/finance/contracts"))).EnumerateArray().Where(x => x.GetProperty("name").GetString()!.EndsWith(c.Name, StringComparison.Ordinal)).ToList();
        Assert.Equal(["msa", "sow"], list.Select(x => x.GetProperty("kind").GetString()).Order());
        Assert.Equal(HttpStatusCode.OK, (await finance.GetAsync($"/api/finance/contracts/{id}/file")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Bu.GetAsync($"/api/finance/contracts/{id}/file")).StatusCode);
        var nda = (Guid)(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT TOP 1 Id FROM [onboarding].[Contract] WHERE Kind='nda'"))[0][0]!;
        Assert.Equal(HttpStatusCode.NotFound, (await finance.GetAsync($"/api/finance/contracts/{nda}/file")).StatusCode);
    }

    [Fact]
    public async Task Bank_details_are_checked_by_Finance_and_the_old_ones_stay_until_then()
    {
        var c = await ActiveAsync();
        var (finance, _, financeEmail) = await app.StaffAsync("FinancialTeam");
        var first = await OfAsync(finance, c.Name, "Waiting");
        Assert.Equal("****6819", first.GetProperty("number").GetString());
        Assert.False(first.GetProperty("sameName").GetBoolean());
        Assert.DoesNotContain("31926819", await (await finance.GetAsync("/api/finance/bank")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        var id = first.GetProperty("id").GetGuid();
        Assert.Equal("reason", await Browser.CodeAsync(await finance.PostAsync($"/api/finance/bank/{id}/decision", new { approve = false })));
        Assert.Equal(HttpStatusCode.NoContent, (await finance.PostAsync($"/api/finance/bank/{id}/decision", new { approve = true })).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await finance.PostAsync($"/api/finance/bank/{id}/decision", new { approve = true })));
        Assert.Contains("now used for payments", app.Mails(c.Email).Single(m => m.Contains("were checked", StringComparison.Ordinal)), StringComparison.Ordinal);

        // A change waits, and the old account stays in use.
        Assert.Null(await BankAsync(c.Vendor, account: "55779911"));
        Assert.Contains("changed the bank details", app.Mail(financeEmail), StringComparison.Ordinal);
        var second = await OfAsync(finance, c.Name, "Waiting");
        Assert.Equal("****6819", second.GetProperty("before").GetString());
        Assert.Equal("****9911", second.GetProperty("number").GetString());
        Assert.Equal(id, (await OfAsync(finance, c.Name, "Active")).GetProperty("id").GetGuid());

        // The payee file has the whole values and is logged.
        var file = await finance.PostAsync($"/api/finance/bank/{second.GetProperty("id").GetGuid()}/file");
        var text = await file.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("55779911", text, StringComparison.Ordinal);
        Assert.Contains("601613", text, StringComparison.Ordinal);
        Assert.Contains("Not checked yet", text, StringComparison.Ordinal);
        Assert.Contains("1 Sample Street", text, StringComparison.Ordinal);
        Assert.NotEmpty(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [audit].[Entry] WHERE ActionCode='bank.payee-file' AND RecordId='{second.GetProperty("id").GetGuid()}'"));
        Assert.Equal(HttpStatusCode.NoContent, (await finance.PostAsync($"/api/finance/bank/{second.GetProperty("id").GetGuid()}/decision", new { approve = false, reason = "The name is different." })).StatusCode);
        var mine = (await Browser.JsonAsync(await c.Vendor.GetAsync("/api/bank"))).GetProperty("accounts").EnumerateArray().ToList();
        Assert.Equal(["Active", "Rejected"], mine.Select(m => m.GetProperty("state").GetString()).Order());
        Assert.Equal("The name is different.", mine.Single(m => m.GetProperty("state").GetString() == "Rejected").GetProperty("reason").GetString());

        // Two changes in a row: only the newest waits.
        Assert.Null(await BankAsync(c.Vendor, account: "11111112"));
        Assert.Null(await BankAsync(c.Vendor, account: "11111113"));
        var waiting = await OfAsync(finance, c.Name, "Waiting");
        Assert.Equal("****1113", waiting.GetProperty("number").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await finance.PostAsync($"/api/finance/bank/{waiting.GetProperty("id").GetGuid()}/decision", new { approve = true })).StatusCode);
        Assert.Equal("****1113", (await OfAsync(finance, c.Name, "Active")).GetProperty("number").GetString());
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT AccountNoEnc, SortCodeEnc FROM [vendors].[BankAccount]"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("11111113"u8)));
    }

    [Fact]
    public async Task Bank_details_need_a_fresh_sign_in_and_every_field_is_checked()
    {
        var c = await AcceptedAsync();
        Assert.Equal(new Dictionary<string, string> { ["account"] = "account", ["sortCode"] = "sortCode", ["holder"] = "holder", ["bankName"] = "bank-name", ["currency"] = "choose" }, await ErrorsAsync(c.Vendor, new { account = "12", sortCode = "x" }));
        var bare = await app.SignedInAsync((await app.NewAccountAsync()).Email, "river stone lamp seven");
        Assert.Equal("bank-not-needed", await Browser.CodeAsync(await bare.PostAsync("/api/bank", new { holder = "A B" })));
        app.Clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal("prove-again", await Browser.CodeAsync(await c.Vendor.PostAsync("/api/bank", new { holder = "A B" })));
    }

    [Fact]
    public async Task The_direct_route_needs_only_a_capacity_that_the_BU_Head_may_enter()
    {
        var unit = await app.UnitAsync();
        var (bu, _, buEmail) = await app.StaffAsync("BuHead", unit);
        var (other, _, _) = await app.StaffAsync("BuHead", await app.UnitAsync());
        var v = await VendorAsync(bu, unit, "direct");
        Assert.Null(await DecideAsync(bu, v.Key, new { action = "bu-accept" }));
        Assert.Contains("agree the capacity", app.Mail(buEmail), StringComparison.Ordinal);
        Assert.Equal(["capacity"], (await StatusAsync(v.Vendor))[0].GetProperty("todo").EnumerateArray().Select(t => t.GetString()));
        Assert.Equal(JsonValueKind.Null, (await DetailAsync(bu, v.Key)).GetProperty("contract").ValueKind);
        Assert.Equal("bank-not-needed", await Browser.CodeAsync(await v.Vendor.PostAsync("/api/bank", new { holder = "A B" })));
        Assert.Equal("not-found", await Browser.CodeAsync(await other.PutAsync($"/api/applications/{v.Key}/capacity", new { unit = "IMAGE", perDay = 12 })));
        Assert.Equal(HttpStatusCode.NoContent, (await bu.PutAsync($"/api/applications/{v.Key}/capacity", new { unit = "IMAGE", perDay = 12.5 })).StatusCode);
        var detail = await DetailAsync(bu, v.Key);
        Assert.Equal("Active", detail.GetProperty("state").GetString());
        Assert.Equal(12.5m, detail.GetProperty("lastStep").GetProperty("capacity").GetProperty("perDay").GetDecimal());

        // A later change keeps the old value with its end.
        app.Clock.Advance(TimeSpan.FromDays(1));
        var again = await app.SignedInAsync(v.Email, "river stone lamp seven");
        Assert.Equal(HttpStatusCode.NoContent, (await again.PutAsync("/api/capacity/GR", new { unit = "IMAGE", perDay = 20 })).StatusCode);
        Assert.Equal(2, (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT c.Id FROM [vendors].[Capacity] c JOIN [vendors].[VendorService] s ON s.Id=c.VendorServiceId JOIN [onboarding].[Application] a ON a.VendorId=s.VendorId WHERE a.RecordKey='{v.Key}'")).Count);
    }

    [Fact]
    public async Task The_roster_shows_status_and_absences_by_the_table()
    {
        var c = await ActiveAsync();
        var (manager, _, _) = await app.StaffAsync("Manager", c.Unit);
        var (project, _, _) = await app.StaffAsync("ProjectManager", c.Unit);
        var (elsewhere, _, _) = await app.StaffAsync("Manager", await app.UnitAsync());
        var (ceo, _, _) = await app.StaffAsync("CEO");
        Assert.Equal(0, (await RosterAsync(elsewhere, c.Name)).GetProperty("total").GetInt32());
        var row = (await RosterAsync(manager, c.Name)).GetProperty("vendors")[0];
        Assert.Equal("standby", row.GetProperty("status").GetString());
        Assert.Equal("Images", row.GetProperty("capacity").GetProperty("unitName").GetString());

        Assert.Equal("choose", await Browser.CodeAsync(await c.Vendor.PostAsync("/api/absences", new { from = Day(0), to = Day(3) })));
        Assert.Equal("choose", await Browser.CodeAsync(await c.Vendor.PostAsync("/api/absences", new { from = Day(0), to = Day(3), reason = "SICK" })));
        Assert.Equal("absence", await Browser.CodeAsync(await c.Vendor.PostAsync("/api/absences", new { from = Day(-1), to = Day(3), reason = "HOLIDAY" })));
        Assert.Equal("absence", await Browser.CodeAsync(await c.Vendor.PostAsync("/api/absences", new { from = Day(3), to = Day(1), reason = "HOLIDAY" })));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PostAsync("/api/absences", new { from = Day(0), to = Day(3), reason = "HOLIDAY" })).StatusCode);
        Assert.Equal("absence-overlap", await Browser.CodeAsync(await project.PostAsync($"/api/roster/{c.Key}/absences", new { from = Day(3), to = Day(5) })));
        Assert.Equal(HttpStatusCode.NoContent, (await project.PostAsync($"/api/roster/{c.Key}/absences", new { from = Day(10), to = Day(11) })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsync($"/api/roster/{c.Key}/absences", new { from = Day(20), to = Day(21) })).StatusCode);

        row = (await RosterAsync(manager, c.Name)).GetProperty("vendors")[0];
        Assert.Equal("unavailable", row.GetProperty("status").GetString());
        Assert.Equal(2, row.GetProperty("absences").GetArrayLength());
        Assert.DoesNotContain("Holiday", row.GetRawText(), StringComparison.Ordinal);
        Assert.Contains("Holiday", (await RosterAsync(c.Hr, c.Name)).GetRawText(), StringComparison.Ordinal);
        row = (await RosterAsync(ceo, c.Name)).GetProperty("vendors")[0];
        Assert.Equal("unavailable", row.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("absences").ValueKind);
        Assert.Equal(0, (await RosterAsync(manager, c.Name, "standby")).GetProperty("total").GetInt32());
        Assert.Equal(1, (await RosterAsync(manager, c.Name, "unavailable")).GetProperty("total").GetInt32());

        var mine = (await Browser.JsonAsync(await c.Vendor.GetAsync("/api/capacity"))).GetProperty("absences").EnumerateArray().ToList();
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.DeleteAsync($"/api/absences/{mine[0].GetProperty("id").GetGuid()}")).StatusCode);
        var stranger = await ActiveAsync();
        Assert.Equal("not-found", await Browser.CodeAsync(await stranger.Vendor.DeleteAsync($"/api/absences/{mine[1].GetProperty("id").GetGuid()}")));
        Assert.Equal(HttpStatusCode.NoContent, (await project.DeleteAsync($"/api/roster/{c.Key}/absences/{mine[1].GetProperty("id").GetGuid()}")).StatusCode);
        Assert.Equal("standby", (await RosterAsync(manager, c.Name)).GetProperty("vendors")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task The_one_who_must_act_is_reminded()
    {
        var c = await AcceptedAsync();
        app.Clock.Advance(TimeSpan.FromDays(5));
        await RemindAsync();
        await MailAsync(c.BuEmail, "waits for the rate");
        var bu = await AgainAsync(c);
        Assert.Null(await StepAsync(bu.Bu, c.Key, new { action = "propose", terms = Terms }));
        Assert.Null(await StepAsync(bu.Hr, c.Key, new { action = "send" }));
        app.Clock.Advance(TimeSpan.FromDays(5));
        await RemindAsync();
        await MailAsync(c.Email, "Chaser: onboarding process");
        Assert.DoesNotContain(app.Mails(c.BuEmail), m => m.Contains("capacity of a vendor", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_withdrawn_application_leaves_nothing_to_sign()
    {
        var c = await AcceptedAsync();
        Assert.Null(await StepAsync(c.Bu, c.Key, new { action = "propose", terms = Terms }));
        Assert.Null(await StepAsync(c.Hr, c.Key, new { action = "send" }));
        var sow = await SowAsync(c.Vendor);
        var application = (await StatusAsync(c.Vendor))[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PostAsync($"/api/onboarding/{application}/withdraw")).StatusCode);
        Assert.Empty((await MineAsync(c.Vendor)).EnumerateArray());
        Assert.Equal("nothing-to-sign", await SignAsync(c.Vendor, sow));
    }

    [Fact]
    public async Task Signing_twice_at_the_same_time_gives_one_signature()
    {
        var c = await AcceptedAsync();
        Assert.Null(await StepAsync(c.Bu, c.Key, new { action = "propose", terms = Terms }));
        Assert.Null(await StepAsync(c.Hr, c.Key, new { action = "send" }));
        var msa = (await MineAsync(c.Vendor)).EnumerateArray().Single(x => x.GetProperty("kind").GetString() == "msa");
        Assert.Null(await SignAsync(c.Vendor, msa));
        var sow = await SowAsync(c.Vendor);
        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => SignAsync(c.Vendor, sow)));
        Assert.Single(answers, a => a is null);
        Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [documents].[Document] WHERE OwnerRecordId='{sow.GetProperty("id").GetGuid()}'"));
    }

    private static async Task<JsonElement> DetailAsync(Browser b, string key) => await Browser.JsonAsync(await b.GetAsync("/api/applications/" + key));

    private static async Task<JsonElement> ContractAsync(Browser b, string key) => (await DetailAsync(b, key)).GetProperty("contract");

    private static async Task<JsonElement> MineAsync(Browser b) => await Browser.JsonAsync(await b.GetAsync("/api/contracts"));

    private static async Task<JsonElement> SowAsync(Browser b) => (await MineAsync(b)).EnumerateArray().Single(x => x.GetProperty("kind").GetString() == "sow");

    private static async Task<List<JsonElement>> StatusAsync(Browser b) => [.. (await Browser.JsonAsync(await b.GetAsync("/api/onboarding"))).GetProperty("applications").EnumerateArray()];

    private static async Task<JsonElement> RosterAsync(Browser b, string name, string? status = null) => await Browser.JsonAsync(await b.PostAsync("/api/roster/search", new { text = name, status }));

    private static async Task<JsonElement> OfAsync(Browser finance, string name, string state) =>
        (await Browser.JsonAsync(await finance.GetAsync("/api/finance/bank"))).EnumerateArray().Single(x => x.GetProperty("name").GetString()!.EndsWith(name, StringComparison.Ordinal) && x.GetProperty("state").GetString() == state);

    private static async Task<string?> DecideAsync(Browser b, string key, object decision)
    {
        var body = JsonSerializer.SerializeToNode(decision)!.AsObject();
        body["version"] = (await DetailAsync(b, key)).GetProperty("version").GetString();
        var answer = await b.PostAsync($"/api/applications/{key}/decision", body);
        return answer.StatusCode == HttpStatusCode.NoContent ? null : await Browser.CodeAsync(answer);
    }

    /// <summary>A step on the newest terms.</summary>
    private static async Task<string?> StepAsync(Browser b, string key, object step)
    {
        var body = JsonSerializer.SerializeToNode(step)!.AsObject();
        var term = (await ContractAsync(b, key)).GetProperty("termId");
        body["termId"] = term.ValueKind == JsonValueKind.Null ? null : term.GetString();
        return await PostStepAsync(b, key, body);
    }

    private static async Task<string?> PostStepAsync(Browser b, string key, object body)
    {
        var answer = await b.PostAsync($"/api/applications/{key}/contract", body);
        return answer.StatusCode == HttpStatusCode.NoContent ? null : await Browser.CodeAsync(answer);
    }

    private static async Task<string?> SignAsync(Browser b, JsonElement contract, bool agree = true)
    {
        var term = contract.GetProperty("termId");
        var answer = await b.PostAsync($"/api/contracts/{contract.GetProperty("id").GetGuid()}/sign", new { way = "typed", name = "Asha Sample", agree, termId = term.ValueKind == JsonValueKind.Null ? null : term.GetString() });
        return answer.StatusCode == HttpStatusCode.NoContent ? null : await Browser.CodeAsync(answer);
    }

    private static async Task<string?> SignAllAsync(Browser b)
    {
        foreach (var contract in (await MineAsync(b)).EnumerateArray().Where(x => x.GetProperty("state").GetString() == "Sent").OrderBy(x => x.GetProperty("kind").GetString(), StringComparer.Ordinal))
        {
            if (await SignAsync(b, contract) is { } problem)
            {
                return problem;
            }
        }

        return null;
    }

    private static async Task<string?> BankAsync(Browser b, string account = "31926819")
    {
        var answer = await b.PostAsync("/api/bank", new { holder = "Asha Sample", bankName = "Sample Bank", currency = "GBP", account, sortCode = "60-16-13" });
        return answer.StatusCode == HttpStatusCode.NoContent ? null : await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<Dictionary<string, string>> ErrorsAsync(Browser b, object body) =>
        (await Browser.JsonAsync(await b.PostAsync("/api/bank", body))).GetProperty("errors").EnumerateObject().ToDictionary(p => p.Name, p => p.Value[0].GetString()!);

    [GeneratedRegex("/invitation#id=([0-9a-f-]{36})&key=([0-9a-f]+)")]
    private static partial Regex Link();

    private DateOnly Day(int days) => DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime).AddDays(days);

    private async Task RemindAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<Reminders>().SendDueAsync(CancellationToken.None);
    }

    private async Task MailAsync(string to, string text)
    {
        for (var i = 0; i < 50 && !app.Mails(to).Any(m => m.Contains(text, StringComparison.Ordinal)); i++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Single(app.Mails(to), m => m.Contains(text, StringComparison.Ordinal));
    }

    /// <summary>Sessions end while the clock moves, so new colleagues of the same unit go on.</summary>
    private async Task<(Browser Bu, Browser Hr)> AgainAsync(Case c)
    {
        var (bu, _, _) = await app.StaffAsync("BuHead", c.Unit);
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        return (bu, hr);
    }

    /// <summary>An invited person who registered and signed the NDA.</summary>
    private async Task<(string Key, Browser Vendor, string Email, string Name)> VendorAsync(Browser bu, Guid unit, string route)
    {
        var email = $"{route}-{Guid.NewGuid():N}@example.test";
        (await bu.PostAsync("/api/invitations", new { route, kind = "individual", name = "Asha Sample", email, service = "GR", unitId = unit, customerChecked = true, shortForm = false, needsContract = false, needsBank = false })).EnsureSuccessStatusCode();
        var m = Link().Match(app.Mails(email).Single());
        var open = app.NewBrowser();
        await open.StartAsync();
        (await open.PostAsync("/api/invitations/answer/accept", new { id = Guid.Parse(m.Groups[1].Value), key = m.Groups[2].Value })).EnsureSuccessStatusCode();
        var name = "Vendor" + Guid.NewGuid().ToString("N")[..12];
        var (_, password) = await app.NewAccountAsync(country: "GB", email: email);
        var b = await app.SignedInAsync(email, password);
        var fields = new Dictionary<string, string>
        {
            ["firstName"] = "Asha", ["lastName"] = name, ["adult"] = "yes", ["mobile"] = "+44 20 7946 0000", ["street"] = "1 Sample Street", ["pinCode"] = "N1", ["experienceYears"] = "8",
            ["platforms"] = "Word", ["specializations"] = "Science", ["workType"] = "PART",
        };
        (await b.PutAsync("/api/registration/fields", new { fields = fields.Select(f => new { name = f.Key, value = f.Value }) })).EnsureSuccessStatusCode();
        (await b.PutAsync("/api/registration/answers", new { answers = Enumerable.Range(1, 5).ToDictionary(i => $"SI0{i}", _ => "yes") })).EnsureSuccessStatusCode();
        (await b.PostAsync("/api/registration/submit", new { declared = true })).EnsureSuccessStatusCode();
        (await b.PostAsync("/api/onboarding/nda", new { way = "typed", name = "Asha Sample", agree = true })).EnsureSuccessStatusCode();
        var key = (string)(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT a.RecordKey FROM [onboarding].[Application] a WHERE a.UserId='{await app.UserIdAsync(email)}'"))[0][0]!;
        return (key, b, email, name);
    }

    /// <summary>An application in "Contract and rates".</summary>
    private async Task<Case> AcceptedAsync()
    {
        var unit = await app.UnitAsync();
        var (bu, buId, buEmail) = await app.StaffAsync("BuHead", unit);
        var (hr, hrId, _) = await app.StaffAsync("HrTeam");
        var v = await VendorAsync(bu, unit, "invited");
        Assert.Null(await DecideAsync(hr, v.Key, new { action = "hr-pass", unitId = unit }));
        Assert.Null(await DecideAsync(bu, v.Key, new { action = "bu-accept" }));
        return new Case(unit, bu, buId, buEmail, hr, hrId, v.Key, v.Vendor, v.Email, v.Name);
    }

    /// <summary>On the active roster, with bank details that wait for Finance.</summary>
    private async Task<Case> ActiveAsync()
    {
        var c = await AcceptedAsync();
        Assert.Null(await StepAsync(c.Bu, c.Key, new { action = "propose", terms = Terms }));
        Assert.Null(await StepAsync(c.Hr, c.Key, new { action = "send" }));
        Assert.Null(await SignAllAsync(c.Vendor));
        Assert.Null(await BankAsync(c.Vendor));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PutAsync("/api/capacity/GR", new { unit = "IMAGE", perDay = 30 })).StatusCode);
        Assert.Equal("Active", (await StatusAsync(c.Vendor))[0].GetProperty("state").GetString());
        return c;
    }

    private sealed record Case(Guid Unit, Browser Bu, Guid BuId, string BuEmail, Browser Hr, Guid HrId, string Key, Browser Vendor, string Email, string Name);
}
