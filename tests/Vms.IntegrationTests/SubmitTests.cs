using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Documents.Application;
using Vms.Security;
using Xunit;

namespace Vms.IntegrationTests;

public sealed class SubmitTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private static int pans = 1000;

    private static readonly (string Name, string Value)[] Person =
    [
        ("firstName", "Asha"), ("lastName", "Sample"), ("adult", "yes"), ("mobile", "+91 98765 43210"), ("street", "1 Sample Street"), ("pinCode", "600001"),
        ("experienceYears", "8"), ("services", "CE, GR"), ("platforms", "Word"), ("languages", "English"), ("specializations", "Humanities, OTHER"), ("specializationsOther", "Poetry"), ("workType", "PART"),
    ];

    private static readonly (string Name, string Value)[] Firm =
    [
        ("companyName", "Northline Pages Ltd"), ("street", "2 Sample Road"), ("city", "London"), ("primaryName", "Pat One"), ("primaryEmail", "pat@firm.example"), ("primaryMobile", "+44 20 7946 0000"),
        ("secondaryName", "Sam Two"), ("secondaryEmail", "sam@firm.example"), ("secondaryMobile", "+44 20 7946 0001"), ("experienceYears", "12"), ("services", "GR"), ("platforms", "PDF"), ("specializations", "Science"),
    ];

    [Fact]
    public async Task An_Indian_freelancer_registers_signs_and_goes_to_HR()
    {
        var (b, email) = await VendorAsync();
        await FillAsync(b, Person);
        var pan = NextPan('P');
        Assert.Equal(HttpStatusCode.NoContent, (await b.PutAsync("/api/registration/tax", new { pan = pan.ToLowerInvariant(), aadhaar = "2345 6789 0123", gstin = "29" + pan + "1Z5" })).StatusCode);
        var view = await ViewAsync(b);
        Assert.Equal("XXXXX" + pan[5..9] + "X", view.GetProperty("tax").GetProperty("pan").GetString());
        Assert.Equal("XXXX-XXXX-0123", view.GetProperty("tax").GetProperty("aadhaar").GetString());
        Assert.DoesNotContain("234567890123", await EverythingAsync(email), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, (await b.PutAsync("/api/registration/pictures/photo", Png(), "me.png")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await b.PutAsync("/api/registration/pictures/pan-photo", Png(), "pan.png")).StatusCode);
        await AnswerAsync(b, "yes");
        var sent = await SubmitAsync(b);
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        Assert.False((await Browser.JsonAsync(sent)).GetProperty("held").GetBoolean());
        Assert.Contains("Thank you for your interest", app.Mail(email), StringComparison.Ordinal);

        var status = await StatusAsync(b);
        Assert.True(status.GetProperty("ndaToSign").GetBoolean());
        Assert.Equal(["Copyediting", "Graphics"], Apps(status).Select(a => a.GetProperty("service").GetString()!).Order());
        Assert.All(Apps(status), a => Assert.StartsWith("APP-", a.GetProperty("key").GetString(), StringComparison.Ordinal));
        var nda = await Browser.JsonAsync(await b.GetAsync("/api/onboarding/nda"));
        Assert.Contains("Asha Sample", nda.GetProperty("text").GetString(), StringComparison.Ordinal);
        Assert.Contains("PLACEHOLDER", nda.GetProperty("text").GetString(), StringComparison.Ordinal);
        Assert.Equal("agree", await Browser.CodeAsync(await b.PostAsync("/api/onboarding/nda", new { way = "typed", name = "Asha Sample", agree = false })));
        Assert.Equal("signature", await Browser.CodeAsync(await b.PostAsync("/api/onboarding/nda", new { way = "typed", name = " ", agree = true })));
        Assert.Equal(HttpStatusCode.NoContent, (await b.PostAsync("/api/onboarding/nda", new { way = "typed", name = "Asha Sample", agree = true })).StatusCode);
        Assert.Equal("nothing-to-sign", await Browser.CodeAsync(await b.PostAsync("/api/onboarding/nda", new { way = "typed", name = "Asha Sample", agree = true })));
        status = await StatusAsync(b);
        Assert.All(Apps(status), a => Assert.Equal("HrReview", a.GetProperty("state").GetString()));
        var steps = Apps(status)[0].GetProperty("steps").EnumerateArray().Select(s => s.GetProperty("state").GetString()).ToList();
        Assert.Equal(["done", "done", "done", "now", "later", "later", "later", "later", "later", "later"], steps);
        var signed = await b.GetAsync("/api/onboarding/nda/signed");
        Assert.Contains("Signed by: Asha Sample", await signed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);

        // Everything is stored encrypted, the draft is gone, and the files belong to the vendor.
        var user = await app.UserIdAsync(email);
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [vendors].[RegistrationDraft] WHERE UserId='{user}'"));
        Assert.Equal(2, (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [documents].[Document] WHERE UploadedByUserId='{user}' AND OwnerRecordType='vendors.Vendor'")).Count);
        var tax = Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT t.PanEnc, t.VendorId, t.SubjectId, t.PanTypeCode FROM [vendors].[TaxIdentity] t JOIN [vendors].[Vendor] v ON v.Id=t.VendorId WHERE v.UserId='{user}'"));
        Assert.Equal("P", tax[3]);
        await using var scope = app.Services.CreateAsyncScope();
        var pii = scope.ServiceProvider.GetRequiredService<IPiiProtector>();
        Assert.Equal(pan, await pii.UnprotectAsync(new EncryptedValue((byte[])tax[0]!), new PiiLocation("vendors.TaxIdentity", "PanEnc", (Guid)tax[1]!, (Guid)tax[2]!, DataGroup.IdentityDocuments), CancellationToken.None));
        var all = await EverythingAsync(email);
        Assert.DoesNotContain(pan, all, StringComparison.Ordinal);
        Assert.DoesNotContain("Asha", all, StringComparison.Ordinal);
        Assert.DoesNotContain("Poetry", all, StringComparison.Ordinal);
        Assert.Equal(["humanities", "other"], (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT s.ItemCode FROM [vendors].[VendorSkill] s JOIN [vendors].[Vendor] v ON v.Id=s.VendorId WHERE v.UserId='{user}' AND s.ListCode='specializations'")).Select(r => ((string)r[0]!).ToLowerInvariant()).Order());
    }

    [Fact]
    public async Task A_company_has_two_contacts_with_their_own_keys_and_answers_all_questions()
    {
        var (b, email) = await VendorAsync("company", "GB");
        var view = await ViewAsync(b);
        Assert.Equal(JsonValueKind.Null, view.GetProperty("tax").ValueKind);
        Assert.Equal(20, view.GetProperty("questions").GetArrayLength());
        Assert.Equal("failed", await Browser.CodeAsync(await b.PutAsync("/api/registration/tax", new { pan = NextPan('C') })));
        await FillAsync(b, Firm);
        await AnswerAsync(b, "yes");
        Assert.Equal(HttpStatusCode.OK, (await SubmitAsync(b)).StatusCode);
        var user = await app.UserIdAsync(email);
        var contacts = await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT c.SubjectId, v.SubjectId FROM [vendors].[Contact] c JOIN [vendors].[Vendor] v ON v.Id=c.VendorId WHERE v.UserId='{user}'");
        Assert.Equal(2, contacts.Select(c => c[0]).Distinct().Count());
        Assert.All(contacts, c => Assert.NotEqual(c[0], c[1]));
        Assert.Equal(20, (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [vendors].[QuestionnaireAnswer] a JOIN [vendors].[Vendor] v ON v.Id=a.VendorId WHERE v.UserId='{user}'")).Count);
    }

    [Fact]
    public async Task A_No_to_a_security_question_holds_the_registration_for_HR()
    {
        var (b, email) = await VendorAsync(country: "GB");
        await FillAsync(b, Person);
        await AnswerAsync(b, "yes");
        await AnswerAsync(b, "no", "SI02");
        var sent = await SubmitAsync(b);
        Assert.True((await Browser.JsonAsync(sent)).GetProperty("held").GetBoolean());
        var status = await StatusAsync(b);
        Assert.False(status.GetProperty("ndaToSign").GetBoolean());
        Assert.All(Apps(status), a => Assert.Equal("HeldForHr", a.GetProperty("state").GetString()));
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync("/api/onboarding/nda")).StatusCode);
        Assert.Equal("nothing-to-sign", await Browser.CodeAsync(await b.PostAsync("/api/onboarding/nda", new { way = "typed", name = "Asha Sample", agree = true })));
        Assert.DoesNotContain("Thank you for your interest", app.Mail(email), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_things_are_all_named_and_hidden_fields_are_not_asked()
    {
        var (b, _) = await VendorAsync();
        var errors = (await Browser.JsonAsync(await SubmitAsync(b, declared: false))).GetProperty("errors");
        foreach (var name in new[] { "firstName", "lastName", "adult", "mobile", "street", "pinCode", "experienceYears", "services", "platforms", "specializations", "workType", "pan", "declared", "SI01", "SI05" })
        {
            Assert.Equal("required", errors.GetProperty(name)[0].GetString());
        }

        Assert.False(errors.TryGetProperty("languages", out _));
        Assert.False(errors.TryGetProperty("servicesOther", out _));
        Assert.False(errors.TryGetProperty("city", out _));
        await FillAsync(b, [("services", "CE, OTHER")]);
        errors = (await Browser.JsonAsync(await SubmitAsync(b))).GetProperty("errors");
        Assert.True(errors.TryGetProperty("languages", out _));
        Assert.True(errors.TryGetProperty("servicesOther", out _));
    }

    [Theory]
    [InlineData("pan", "ABCDE1234", "pan")]
    [InlineData("pan", "ABCCE1234F", "pan-person")]
    [InlineData("aadhaar", "1234 5678 9012", "aadhaar")]
    [InlineData("aadhaar", "2345", "aadhaar")]
    [InlineData("gstin", "29ABCDE1234F1Z", "gstin")]
    public async Task Tax_details_are_checked(string field, string value, string problem)
    {
        var (b, _) = await VendorAsync();
        var answer = await b.PutAsync("/api/registration/tax", new Dictionary<string, string> { [field] = value });
        Assert.Equal(problem, (await Browser.JsonAsync(answer)).GetProperty("errors").GetProperty(field)[0].GetString());
    }

    [Fact]
    public async Task A_PAN_can_be_registered_once_and_a_company_PAN_is_not_a_persons()
    {
        var pan = NextPan('P');
        var (first, _) = await ReadyAsync();
        await first.PutAsync("/api/registration/tax", new { pan });
        Assert.Equal(HttpStatusCode.OK, (await SubmitAsync(first)).StatusCode);
        var (second, _) = await ReadyAsync();
        await second.PutAsync("/api/registration/tax", new { pan });
        Assert.Equal("pan-used", (await Browser.JsonAsync(await SubmitAsync(second))).GetProperty("errors").GetProperty("pan")[0].GetString());
        var (firm, _) = await VendorAsync("company");
        Assert.Equal("pan-company", (await Browser.JsonAsync(await firm.PutAsync("/api/registration/tax", new { pan }))).GetProperty("errors").GetProperty("pan")[0].GetString());
    }

    [Fact]
    public async Task Sending_works_once_even_from_two_tabs_and_nothing_can_be_changed_afterwards()
    {
        var (b, email) = await ReadyAsync();
        await b.PutAsync("/api/registration/tax", new { pan = NextPan('P') });
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SubmitAsync(b)));
        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.OK);
        Assert.All(answers, a => Assert.True((int)a.StatusCode < 500));
        Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [vendors].[Vendor] WHERE UserId='{await app.UserIdAsync(email)}'"));
        Assert.Equal("already-sent", await Browser.CodeAsync(await b.PutAsync("/api/registration/fields", new { fields = Array.Empty<object>() })));
        Assert.Equal("already-sent", await Browser.CodeAsync(await b.PutAsync("/api/registration/tax", new { pan = "" })));
        Assert.Equal("already-sent", await Browser.CodeAsync(await b.UploadAsync("resume.pdf", "%PDF-1.7"u8.ToArray())));
        Assert.Equal("already-sent", await Browser.CodeAsync(await b.DeleteAsync("/api/registration/pictures/photo")));
        Assert.True((await ViewAsync(b)).GetProperty("submitted").GetBoolean());
    }

    [Fact]
    public async Task Two_signatures_at_once_make_one_contract_and_leave_no_extra_files()
    {
        var (b, email) = await ReadyAsync();
        await b.PutAsync("/api/registration/tax", new { pan = NextPan('P') });
        await SubmitAsync(b);
        var body = new { way = "drawn", name = "Asha Sample", picture = Convert.ToBase64String(Png()), agree = true };
        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => b.PostAsync("/api/onboarding/nda", body)));
        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.NoContent);
        var user = await app.UserIdAsync(email);
        Assert.Equal(["nda", "signature"], (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT Kind FROM [documents].[Document] WHERE UploadedByUserId='{user}' AND GroupCode='Contracts'")).Select(r => (string)r[0]!).Order());
    }

    [Fact]
    public async Task A_drawn_signature_must_be_a_picture()
    {
        var (b, _) = await ReadyAsync();
        await b.PutAsync("/api/registration/tax", new { pan = NextPan('P') });
        await SubmitAsync(b);
        Assert.Equal("signature", await Browser.CodeAsync(await b.PostAsync("/api/onboarding/nda", new { way = "drawn", name = "Asha Sample", picture = "not base64!", agree = true })));
        Assert.Equal("file-type", await Browser.CodeAsync(await b.PostAsync("/api/onboarding/nda", new { way = "drawn", name = "Asha Sample", picture = Convert.ToBase64String("hello"u8), agree = true })));
        Assert.Equal("signature", await Browser.CodeAsync(await b.PostAsync("/api/onboarding/nda", new { way = "stamp", name = "Asha Sample", agree = true })));
    }

    [Fact]
    public async Task A_vendor_can_withdraw_only_the_own_applications()
    {
        var (b, _) = await ReadyAsync();
        await b.PutAsync("/api/registration/tax", new { pan = NextPan('P') });
        await SubmitAsync(b);
        var id = Apps(await StatusAsync(b))[0].GetProperty("id").GetGuid();
        var (other, _) = await VendorAsync();
        Assert.Equal("not-found", await Browser.CodeAsync(await other.PostAsync($"/api/onboarding/{id}/withdraw")));
        Assert.Equal(HttpStatusCode.NoContent, (await b.PostAsync($"/api/onboarding/{id}/withdraw")).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await b.PostAsync($"/api/onboarding/{id}/withdraw")));
        var status = await StatusAsync(b);
        Assert.Equal("Withdrawn", Apps(status).Single(a => a.GetProperty("id").GetGuid() == id).GetProperty("state").GetString());
        Assert.Contains("ended", Apps(status).Single(a => a.GetProperty("id").GetGuid() == id).GetProperty("steps").EnumerateArray().Select(s => s.GetProperty("state").GetString()));
        Assert.Empty((await Browser.JsonAsync(await other.GetAsync("/api/onboarding"))).GetProperty("applications").EnumerateArray());
    }

    [Fact]
    public async Task Pictures_lose_their_extra_data_and_other_files_are_refused()
    {
        var (b, email) = await VendorAsync();
        Assert.Equal("picture-type", await Browser.CodeAsync(await b.PutAsync("/api/registration/pictures/photo", "GIF89a"u8.ToArray(), "me.gif")));
        Assert.Equal("picture-too-large", await Browser.CodeAsync(await b.PutAsync("/api/registration/pictures/photo", [.. Jpeg(), .. new byte[2 * 1024 * 1024]], "me.jpg")));
        Assert.Equal("failed", await Browser.CodeAsync(await b.PutAsync("/api/registration/pictures/passport", Png(), "me.png")));
        Assert.Equal(HttpStatusCode.NoContent, (await b.PutAsync("/api/registration/pictures/photo", Jpeg(), "me.jpg")).StatusCode);
        var user = await app.UserIdAsync(email);
        var row = Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT Id, SubjectId FROM [documents].[Document] WHERE UploadedByUserId='{user}'"));
        await using var scope = app.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<IDocuments>().OpenAsync((Guid)row[0]!, (Guid)row[1]!, user, "test", CancellationToken.None);
        Assert.Equal(-1, stored.AsSpan().IndexOf("GPS-PLACE"u8));
        Assert.Equal(HttpStatusCode.NoContent, (await b.DeleteAsync("/api/registration/pictures/photo")).StatusCode);
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [documents].[Document] WHERE UploadedByUserId='{user}'"));
    }

    [Fact]
    public async Task Birth_dates_under_eighteen_and_unknown_answers_are_refused()
    {
        var (b, _) = await VendorAsync();
        var young = app.Clock.GetUtcNow().AddYears(-17).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var errors = (await Browser.JsonAsync(await SaveAsync(b, ("birthDate", young), ("gender", "X"), ("workType", "SOMETIMES"), ("alternateEmail", "no"), ("adult", "maybe")))).GetProperty("errors");
        Assert.Equal(["adult", "alternateEmail", "birthDate", "gender", "workType"], errors.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal("failed", await Browser.CodeAsync(await b.PutAsync("/api/registration/answers", new { answers = new Dictionary<string, string> { ["SI01"] = "perhaps" } })));
        Assert.Equal("failed", await Browser.CodeAsync(await b.PutAsync("/api/registration/answers", new { answers = new Dictionary<string, string> { ["ES01"] = "yes" } })));
    }

    [Fact]
    public async Task The_AI_answer_is_removed_when_the_form_is_sent()
    {
        var (b, email) = await ReadyAsync();
        var user = await app.UserIdAsync(email);
        var run = Guid.NewGuid();
        var suggestion = Guid.NewGuid();
        await SqlFixture.ExecuteAsync(app.Sql.Data, $"INSERT [assistant].[AgentRun](Id,PurposeCode,ProviderCode,ModelVersion,PromptVersion,RecordType,RecordId,SubjectId,FieldsSent,Removed,StartedAt,State,Attempts) SELECT '{run}','AI-01','fake','x','x','x','{run}',SubjectId,'','',SYSUTCDATETIME(),'Done',1 FROM [identity].[User] WHERE Id='{user}'; INSERT [assistant].[Suggestion](Id,AgentRunId,SubjectId,ContentEnc,State,ExpiresAt) SELECT '{suggestion}','{run}',SubjectId,0x01,'Accepted','2099-01-01' FROM [identity].[User] WHERE Id='{user}'");
        await using var scope = app.Services.CreateAsyncScope();
        var subject = (Guid)(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT SubjectId FROM [identity].[User] WHERE Id='{user}'"))[0][0]!;
        await scope.ServiceProvider.GetRequiredService<IAssistant>().ForgetAsync(suggestion, Guid.NewGuid(), CancellationToken.None);
        Assert.IsType<byte[]>((await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT ContentEnc FROM [assistant].[Suggestion] WHERE Id='{suggestion}'"))[0][0]);
        await scope.ServiceProvider.GetRequiredService<IAssistant>().ForgetAsync(suggestion, subject, CancellationToken.None);
        Assert.IsType<DBNull>((await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT ContentEnc FROM [assistant].[Suggestion] WHERE Id='{suggestion}'"))[0][0]);
    }

    /// <summary>The smallest real picture.</summary>
    private static byte[] Png() => Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private static byte[] Jpeg()
    {
        byte[] place = [.. "GPS-PLACE"u8];
        return [0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 1, 1, 0xFF, 0xE1, 0, (byte)(place.Length + 2), .. place, 0xFF, 0xDB, 0, 4, 1, 1, 0xFF, 0xDA, 0, 4, 1, 1, 9, 9, 9, 0xFF, 0xD9, .. "GPS-PLACE"u8];
    }

    private static string NextPan(char type) => $"AB{(char)('A' + (Interlocked.Increment(ref pans) % 26))}{type}E{pans:0000}F";

    private static List<JsonElement> Apps(JsonElement status) => [.. status.GetProperty("applications").EnumerateArray()];

    private static async Task<JsonElement> ViewAsync(Browser b) => await Browser.JsonAsync(await b.GetAsync("/api/registration"));

    private static async Task<JsonElement> StatusAsync(Browser b) => await Browser.JsonAsync(await b.GetAsync("/api/onboarding"));

    private static Task<HttpResponseMessage> SaveAsync(Browser b, params (string Name, string Value)[] fields) =>
        b.PutAsync("/api/registration/fields", new { fields = fields.Select(f => new { name = f.Name, value = f.Value }) });

    private static async Task FillAsync(Browser b, params (string Name, string Value)[] fields) => (await SaveAsync(b, fields)).EnsureSuccessStatusCode();

    private static async Task AnswerAsync(Browser b, string value, string? only = null)
    {
        var codes = only is not null ? [only] : (await ViewAsync(b)).GetProperty("questions").EnumerateArray().Select(q => q.GetProperty("code").GetString()!).ToArray();
        (await b.PutAsync("/api/registration/answers", new { answers = codes.ToDictionary(c => c, _ => value) })).EnsureSuccessStatusCode();
    }

    private static Task<HttpResponseMessage> SubmitAsync(Browser b, bool declared = true) => b.PostAsync("/api/registration/submit", new { declared });

    private async Task<(Browser Browser, string Email)> VendorAsync(string kind = "individual", string country = "IN")
    {
        var (email, password) = await app.NewAccountAsync(kind: kind, country: country);
        return (await app.SignedInAsync(email, password), email);
    }

    private async Task<(Browser Browser, string Email)> ReadyAsync()
    {
        var (b, email) = await VendorAsync();
        await FillAsync(b, Person);
        await AnswerAsync(b, "yes");
        return (b, email);
    }

    /// <summary>All columns of the person's rows as text and as bytes, to look for readable values.</summary>
    private async Task<string> EverythingAsync(string email)
    {
        var user = await app.UserIdAsync(email);
        var text = new StringBuilder();
        foreach (var sql in new[]
        {
            $"SELECT * FROM [vendors].[RegistrationDraft] WHERE UserId='{user}'",
            $"SELECT * FROM [vendors].[Vendor] v LEFT JOIN [vendors].[Profile] p ON p.VendorId=v.Id LEFT JOIN [vendors].[TaxIdentity] t ON t.VendorId=v.Id WHERE v.UserId='{user}'",
            $"SELECT s.* FROM [vendors].[VendorSkill] s JOIN [vendors].[Vendor] v ON v.Id=s.VendorId WHERE v.UserId='{user}'",
            $"SELECT a.* FROM [onboarding].[Application] a WHERE a.UserId='{user}'",
            $"SELECT * FROM [audit].[Entry] WHERE ActorUserId='{user}'",
        })
        {
            foreach (var value in (await SqlFixture.QueryAsync(app.Sql.Data, sql)).SelectMany(r => r))
            {
                text.Append(value is byte[] bytes ? Encoding.Latin1.GetString(bytes) : value).Append('\n');
            }
        }

        return text.ToString();
    }
}
