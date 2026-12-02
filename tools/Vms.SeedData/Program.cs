using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Database;
using Vms.Identity.Application;
using Vms.Identity.Data;
using Vms.Security.Keys;

namespace Vms.SeedData;

/// <summary>Invented accounts, one for each role, for this computer only. Passwords go to a file, not to the screen.</summary>
internal static partial class SeedProgram
{
    private const string Server = @"Server=.\SQLEXPRESS;Integrated Security=true;Encrypt=true;TrustServerCertificate=true;Application Name=VMS seed;";
    private static readonly Guid Asker = new("00000000-0000-0000-0000-0000000000f1");
    private static readonly string[] WithUnit = ["BuHead", "Manager", "TeamLeader", "ProjectManager"];
    private static readonly Guid Approver = new("00000000-0000-0000-0000-0000000000f2");

    private static async Task<int> Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            return 1;
        }

        switch (args)
        {
            case ["test-accounts"]:
                return await RunAsync("VMS_Dev", "VMS_Keys_Dev", Path.Combine(WindowsMasterKey.DefaultFolder, "test-accounts.txt"));
            case ["test-accounts", var id, var file]:
                return await RunAsync("VMS_Test_" + id, "VMS_Keys_Test_" + id, file);
            default:
                Console.WriteLine("Use: Vms.SeedData test-accounts   Adds one invented account for each role to VMS_Dev.");
                return 1;
        }
    }

    [SupportedOSPlatform("windows")]
    private static async Task<int> RunAsync(string data, string keys, string file)
    {
        var mail = new Mailbox();
        await using var services = LocalServices.Build(Server + "Database=" + data, Server + "Database=" + keys, mail);
        var lines = new List<string>();
        var unit = await UnitAsync(services);
        foreach (var role in PermissionSeed.Load().Roles)
        {
            await using var scope = services.CreateAsyncScope();
            var email = role.Code.ToLowerInvariant() + "@example.test";
            var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(15)).Replace('+', '-').Replace('/', '_');
            var done = role.Code == "Vendor" ? await VendorAsync(scope.ServiceProvider, mail, email, password) : await StaffAsync(scope.ServiceProvider, mail, role, email, password, unit);
            Console.WriteLine($"{role.Name}: {(done ? "added" : "already there")}");
            if (done)
            {
                lines.Add($"{role.Code}\t{email}\t{password}");
            }
        }

        if (lines.Count > 0)
        {
            await File.AppendAllLinesAsync(file, lines);
            Console.WriteLine("Emails and passwords are in " + file);
        }

        return 0;
    }

    /// <summary>One sample unit. Invented people from an earlier run get it too.</summary>
    private static async Task<Guid> UnitAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<UserAdmin>().AddUnitAsync(Asker, "Sample unit", CancellationToken.None);
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var unit = await db.BusinessUnits.Where(b => b.Name == "Sample unit").Select(b => b.Id).SingleAsync();
        await db.UserRoles.Where(r => r.GrantedByUserId == Asker && r.BusinessUnitId == null && WithUnit.Contains(r.RoleCode)).ExecuteUpdateAsync(u => u.SetProperty(r => r.BusinessUnitId, unit));
        return unit;
    }

    private static async Task<bool> StaffAsync(IServiceProvider p, Mailbox mail, PermissionSeed.RoleRow role, string email, string password, Guid unit)
    {
        var admin = p.GetRequiredService<UserAdmin>();
        if (await admin.CreateAsync(Asker, new NewStaff("Sample " + role.Name, email, role.Code, WithUnit.Contains(role.Code) ? unit : null), CancellationToken.None) is not null)
        {
            return false;
        }

        var db = p.GetRequiredService<IdentityDbContext>();
        var request = await db.RoleRequests.AsNoTracking().Where(r => r.State == "Open" && r.RequestedByUserId == Asker && r.RoleCode == role.Code).Select(r => r.Id).SingleAsync();
        await admin.DecideAsync(Approver, request, true, CancellationToken.None);
        var m = Link().Match(mail.Last(email));
        return await p.GetRequiredService<Accounts>().FinishResetAsync(Guid.Parse(m.Groups[1].Value), m.Groups[2].Value, password, CancellationToken.None) is null;
    }

    private static async Task<bool> VendorAsync(IServiceProvider p, Mailbox mail, string email, string password)
    {
        var accounts = p.GetRequiredService<Accounts>();
        var id = await accounts.SignUpAsync(new SignUpRequest("individual", null, email, password, "IN", true), null, CancellationToken.None);
        var code = Code().Match(mail.Last(email));
        return code.Success && await accounts.VerifyAsync(id, code.Value, CancellationToken.None);
    }

    [GeneratedRegex("#id=([0-9a-f-]{36})&key=([^&\\s]+)")]
    private static partial Regex Link();

    [GeneratedRegex("(?<=code is )[0-9]{8}")]
    private static partial Regex Code();

    private sealed class Mailbox : IEmails
    {
        private readonly Dictionary<string, string> newest = new(StringComparer.OrdinalIgnoreCase);

        public Task SendAsync(EmailMessage message, CancellationToken ct)
        {
            newest[message.To] = message.Text;
            return Task.CompletedTask;
        }

        public string Last(string to) => newest[to];
    }
}
