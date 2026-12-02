using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Vms.Documents.Application;
using Vms.Identity.Application;
using Vms.Identity.Domain;
using Vms.Security.Keys;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>The whole application on its own test databases, with a clock the tests can move.</summary>
public sealed partial class ApiFixture : IAsyncLifetime
{
    private readonly SqlFixture sql = new();
    private readonly AesMasterKey master = AesMasterKey.ForTests();
    private readonly string mail = Path.Combine(Path.GetTempPath(), "vms-test-mail-" + Guid.NewGuid().ToString("N"));
    private WebApplicationFactory<Program>? factory;

    public SqlFixture Sql => sql;

    /// <summary>The encrypted files of this run.</summary>
    public string Files { get; } = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "vms-test-files-" + Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>Takes the events that go to other systems.</summary>
    public EventReceiver Events { get; } = new();

    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    public IServiceProvider Services => factory!.Services;

    public async ValueTask InitializeAsync()
    {
        await sql.InitializeAsync();
        factory = Create(10_000);
    }

    public WebApplicationFactory<Program> Create(int requestsPerMinute) => new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
    {
        b.UseEnvironment("Production");
        b.UseSetting("ConnectionStrings:Vms", sql.Data);
        b.UseSetting("ConnectionStrings:VmsKeys", sql.Keys);
        b.UseSetting("Mail:Folder", mail);
        b.UseSetting("Documents:Folder", Files);
        b.UseSetting("Documents:UploadsPerMinute", "10000");
        b.UseSetting("Work:UploadsPerMinute", "10000");
        b.UseSetting("Integration:CallsPerMinute", "10000");
        b.UseSetting("Integration:SendEverySeconds", "86400");
        foreach (var purpose in Enumerable.Range(1, 9).Select(i => $"AI-0{i}"))
        {
            b.UseSetting("Assistant:Agents:" + purpose, "fake");
        }
        b.UseSetting("Identity:AuthRequestsPerMinute", requestsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture));
        b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IMasterKey>(master);
            s.Replace(ServiceDescriptor.Singleton<IMalwareScanner, TestScanner>());
            s.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
            s.AddHttpClient("vms-events").ConfigurePrimaryHttpMessageHandler(() => Events);
        });
    });

    public async Task<Guid> UserIdAsync(string email)
    {
        await using var scope = Services.CreateAsyncScope();
        var fp = await scope.ServiceProvider.GetRequiredService<IFingerprints>().ComputeAsync(FingerprintField.Email, email, CancellationToken.None);
        return (Guid)Assert.Single(await SqlFixture.QueryAsync(sql.Data, $"SELECT Id FROM [identity].[User] WHERE EmailFp=0x{Convert.ToHexString(fp)}"))[0]!;
    }

    public Browser NewBrowser() => new(factory!.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false }));

    /// <summary>The newest email to this address, or null.</summary>
    public string? Mail(string to) => !Directory.Exists(mail) ? null : Directory.GetFiles(mail).OrderByDescending(f => File.GetCreationTimeUtc(f)).Select(File.ReadAllText)
        .FirstOrDefault(t => t.StartsWith("To: " + to + "\n", StringComparison.Ordinal));

    public int MailCount(string to) => Mails(to).Count;

    public List<string> Mails(string to) => !Directory.Exists(mail) ? [] : [.. Directory.GetFiles(mail).Select(File.ReadAllText).Where(t => t.StartsWith("To: " + to + "\n", StringComparison.Ordinal))];

    public string Code(string to) => Digits().Match(Mail(to)!).Value;

    public async Task<(string Email, string Password)> NewAccountAsync(Browser? browser = null, string kind = "individual", string country = "IN", string? email = null)
    {
        email ??= $"person-{Guid.NewGuid():N}@example.test";
        const string password = "river stone lamp seven";
        var b = browser ?? NewBrowser();
        await b.StartAsync();
        var answer = await b.PostAsync("sign-up", new { kind, companyName = kind == "company" ? "Northline Pages Ltd" : null, email, password, country, accepted = true });
        var id = (await Browser.JsonAsync(answer)).GetProperty("id").GetGuid();
        (await b.PostAsync("sign-up/verify", new { id, code = Code(email) })).EnsureSuccessStatusCode();
        return (email, password);
    }

    public async Task<Guid> UnitAsync()
    {
        var name = "Sample unit " + Guid.NewGuid().ToString("N");
        await using var scope = Services.CreateAsyncScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<UserAdmin>().AddUnitAsync(Guid.NewGuid(), name, CancellationToken.None));
        return (Guid)Assert.Single(await SqlFixture.QueryAsync(sql.Data, $"SELECT Id FROM [identity].[BusinessUnit] WHERE Name='{name}'"))[0]!;
    }

    /// <summary>A signed-in colleague with this role, made the same way as a real one.</summary>
    public async Task<(Browser Browser, Guid Id, string Email)> StaffAsync(string role, Guid? unit = null)
    {
        const string password = "river stone lamp seven";
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@example.test";
        Guid id;
        await using (var scope = Services.CreateAsyncScope())
        {
            var admin = scope.ServiceProvider.GetRequiredService<UserAdmin>();
            Assert.Null(await admin.CreateAsync(Guid.NewGuid(), new NewStaff("Sample " + role, email, role, unit), CancellationToken.None));
            id = await UserIdAsync(email);
            var request = (Guid)Assert.Single(await SqlFixture.QueryAsync(sql.Data, $"SELECT Id FROM [identity].[RoleRequest] WHERE UserId='{id}' AND State='Open'"))[0]!;
            Assert.Null(await admin.DecideAsync(Guid.NewGuid(), request, true, CancellationToken.None));
        }

        var b = NewBrowser();
        await b.StartAsync();
        var m = ResetLink().Match(Mail(email)!);
        (await b.PostAsync("reset/finish", new { id = Guid.Parse(m.Groups[1].Value), key = m.Groups[2].Value, password })).EnsureSuccessStatusCode();
        (await b.PostAsync("sign-in", new { email, password })).EnsureSuccessStatusCode();
        if ((await b.StartAsync()).GetProperty("stage").GetString() == "setup")
        {
            var key = (await Browser.JsonAsync(await b.PostAsync("mfa/app/start"))).GetProperty("key").GetString()!.Replace(" ", string.Empty, StringComparison.Ordinal);
            var bits = string.Concat(key.Select(c => Convert.ToString("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(c, StringComparison.Ordinal), 2).PadLeft(5, '0')));
            var secret = Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2)).ToArray();
            (await b.PostAsync("mfa/app/confirm", new { code = Totp.Code(secret, Totp.Step(Clock.GetUtcNow())) })).EnsureSuccessStatusCode();
            await b.StartAsync();
        }

        (await b.PostAsync("policies/accept")).EnsureSuccessStatusCode();
        await b.StartAsync();
        return (b, id, email);
    }

    public async Task<Browser> SignedInAsync(string email, string password)
    {
        var b = NewBrowser();
        await b.StartAsync();
        (await b.PostAsync("sign-in", new { email, password })).EnsureSuccessStatusCode();
        await b.StartAsync();
        return b;
    }

    public async ValueTask DisposeAsync()
    {
        if (factory is not null)
        {
            await factory.DisposeAsync();
        }

        if (Directory.Exists(mail))
        {
            foreach (var file in Directory.GetFiles(mail, "*.txt"))
            {
                File.Delete(file);
            }

            Directory.Delete(mail);
        }

        if (Path.GetFileName(Files).StartsWith("vms-test-files-", StringComparison.Ordinal))
        {
            Directory.Delete(Files, true);
        }

        await sql.DisposeAsync();
    }

    [GeneratedRegex("#id=([0-9a-f-]{36})&key=([^&\\s]+)")]
    private static partial Regex ResetLink();

    [GeneratedRegex("(?<=code is )[0-9]{8}")]
    private static partial Regex Digits();
}

public sealed class Browser(HttpClient client)
{
    private string? token;

    public HttpClient Client { get; } = client;

    public string? Token => token;

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage answer) => await answer.Content.ReadFromJsonAsync<JsonElement>();

    public static async Task<string?> CodeAsync(HttpResponseMessage answer) => (await JsonAsync(answer)).TryGetProperty("code", out var c) ? c.GetString() : null;

    /// <summary>Like opening the app: reads the session state and takes the anti-forgery token.</summary>
    public async Task<JsonElement> StartAsync()
    {
        var answer = await Client.GetAsync(new Uri("/api/identity/session", UriKind.Relative));
        answer.EnsureSuccessStatusCode();
        var cookie = answer.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal));
        token = Uri.UnescapeDataString(cookie.Split(';')[0]["XSRF-TOKEN=".Length..]);
        return await JsonAsync(answer);
    }

    public Task<HttpResponseMessage> PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body ?? new { });

    public Task<HttpResponseMessage> DeleteAsync(string path) => SendAsync(HttpMethod.Delete, path, null);

    public Task<HttpResponseMessage> PutAsync(string path, object? body = null) => SendAsync(HttpMethod.Put, path, body ?? new { });

    public Task<HttpResponseMessage> UploadAsync(string fileName, byte[] content) => PutAsync("/api/registration/resume", content, fileName);

    public async Task<HttpResponseMessage> PutAsync(string path, byte[] content, string fileName)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, Address(path)) { Content = new ByteArrayContent(content) };
        request.Headers.Add("X-XSRF-TOKEN", token);
        request.Headers.Add("X-File-Name", Uri.EscapeDataString(fileName));
        return await Client.SendAsync(request);
    }

    public Task<HttpResponseMessage> GetAsync(string path) => Client.GetAsync(Address(path));

    /// <summary>A path that starts with / is taken as it is, others belong to sign-in.</summary>
    private static Uri Address(string path) => new(path.StartsWith('/') ? path : "/api/identity/" + path, UriKind.Relative);

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body)
    {
        using var request = new HttpRequestMessage(method, Address(path));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (token is not null)
        {
            request.Headers.Add("X-XSRF-TOKEN", token);
        }

        return await Client.SendAsync(request);
    }
}
