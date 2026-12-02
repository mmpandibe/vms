using System.Runtime.Versioning;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Identity.Application;
using Vms.Security.Keys;

namespace Vms.Database;

internal static class SetupProgram
{
    private const string Server = @"Server=.\SQLEXPRESS;Integrated Security=true;Encrypt=true;TrustServerCertificate=true;Application Name=VMS setup;";

    private static async Task<int> Main(string[] args)
    {
        if (args is ["create-test", var id])
        {
            await DatabaseSetup.UpdateAsync(Server + "Database=VMS_Test_" + id, Server + "Database=VMS_Keys_Test_" + id, CancellationToken.None);
            return 0;
        }

        if (args is ["install", var data, var keys, var keyFolder, .. var rest] && OperatingSystem.IsWindows())
        {
            // Creates the key only when there is none, and never replaces it. "user" is for a pilot without administrator rights.
            var folder = Environment.ExpandEnvironmentVariables(keyFolder);
            _ = rest is ["user"] ? WindowsMasterKey.LoadOrCreate(folder) : MachineMasterKey.LoadOrCreate(folder);
            Console.WriteLine("Master key ready.");
            await DatabaseSetup.UpdateAsync(data, keys, CancellationToken.None);
            Console.WriteLine("Databases are up to date.");
            return 0;
        }

        if (args is ["export-deletions", var keysForExport, var file])
        {
            Console.WriteLine($"{await DatabaseSetup.ExportDeletionsAsync(keysForExport, file, CancellationToken.None)} deletions written.");
            return 0;
        }

        if (args is ["reapply-deletions", var keysForRestore, var list])
        {
            Console.WriteLine($"{await DatabaseSetup.ReapplyDeletionsAsync(keysForRestore, list, CancellationToken.None)} keys destroyed again.");
            return 0;
        }

        if (args is ["drop-test", var old])
        {
            await DatabaseSetup.DropTestAsync(Server, old, CancellationToken.None);
            return 0;
        }

        if (args is ["first-account", "admin" or "approver"] && OperatingSystem.IsWindows())
        {
            return await FirstAccountAsync(args[1] == "admin" ? UserAdmin.AdminRole : UserAdmin.ApproverRole);
        }

        if (args is not ["update-dev"])
        {
            Console.WriteLine("Use: Vms.Database update-dev               Creates or updates VMS_Dev and VMS_Keys_Dev on this computer.");
            Console.WriteLine("     Vms.Database first-account admin      Makes the first Technology Admin and shows a one-time link.");
            Console.WriteLine("     Vms.Database first-account approver   Makes the first HR approver and shows a one-time link.");
            Console.WriteLine("     Vms.Database install <data> <keys> <key folder> [user]  Installed systems: key and databases.");
            Console.WriteLine("     Vms.Database export-deletions <keys> <file>          Copies the deletion list out of the databases.");
            Console.WriteLine("     Vms.Database reapply-deletions <keys> <file>         After a restore: destroys those keys again.");
            return 1;
        }

        if (!OperatingSystem.IsWindows())
        {
            Console.WriteLine("The development master key needs Windows.");
            return 1;
        }

        _ = WindowsMasterKey.LoadOrCreate(WindowsMasterKey.DefaultFolder);
        Console.WriteLine("Master key ready.");
        await DatabaseSetup.UpdateAsync(Server + "Database=VMS_Dev", Server + "Database=VMS_Keys_Dev", CancellationToken.None);
        Console.WriteLine("VMS_Dev and VMS_Keys_Dev are up to date.");
        return 0;
    }

    [SupportedOSPlatform("windows")]
    private static async Task<int> FirstAccountAsync(string role)
    {
        Console.Write("Full name: ");
        var name = Console.ReadLine()?.Trim() ?? string.Empty;
        Console.Write("Email: ");
        var email = Console.ReadLine()?.Trim() ?? string.Empty;
        await using var services = LocalServices.Build(Server + "Database=VMS_Dev", Server + "Database=VMS_Keys_Dev", new NoEmails());
        await using var scope = services.CreateAsyncScope();
        var link = await scope.ServiceProvider.GetRequiredService<UserAdmin>().CreateFirstAsync(name, email, role, CancellationToken.None);
        Console.WriteLine(link is null
            ? "Not done. Check the name and email. If the first person already exists, ask them to add others inside VMS."
            : "Open this link within 7 days and choose a password. It works once:\n" + link);
        return link is null ? 1 : 0;
    }

    private sealed class NoEmails : IEmails
    {
        public Task SendAsync(EmailMessage message, CancellationToken ct) => Task.CompletedTask;
    }
}
