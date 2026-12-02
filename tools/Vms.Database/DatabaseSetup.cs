using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Vms.Assistant.Data;
using Vms.Audit.Data;
using Vms.Billing.Data;
using Vms.Catalog.Data;
using Vms.Contracts;
using Vms.Documents.Data;
using Vms.Feedback.Data;
using Vms.Identity.Application;
using Vms.Identity.Data;
using Vms.Integration.Data;
using Vms.Notifications.Data;
using Vms.Onboarding.Data;
using Vms.Performance.Data;
using Vms.Privacy.Data;
using Vms.Security.Data;
using Vms.Security.Keys;
using Vms.Shared;
using Vms.Support.Data;
using Vms.Vendors.Data;
using Vms.Work.Data;

namespace Vms.Database;

/// <summary>Creates and updates VMS databases. It refuses every other database and every other computer.</summary>
public static partial class DatabaseSetup
{
    public static async Task UpdateAsync(string dataConnection, string keysConnection, CancellationToken ct)
    {
        CheckNames(dataConnection, keysConnection);
        await using (var keys = new KeysDbContext(Options<KeysDbContext>(keysConnection, KeysDbContext.SchemaName)))
        {
            await keys.Database.MigrateAsync(ct);
            await keys.Database.ExecuteSqlRawAsync(DatabaseRoles.KeysScript, ct);
        }

        await using var shared = new SharedDbContext(Options<SharedDbContext>(dataConnection, SharedDbContext.SchemaName));
        await shared.Database.MigrateAsync(ct);
        await using (var audit = new AuditDbContext(Options<AuditDbContext>(dataConnection, AuditDbContext.SchemaName)))
        {
            await audit.Database.MigrateAsync(ct);
        }

        await using (var privacy = new PrivacyDbContext(Options<PrivacyDbContext>(dataConnection, PrivacyDbContext.SchemaName)))
        {
            await privacy.Database.MigrateAsync(ct);
        }

        await using (var identity = new IdentityDbContext(Options<IdentityDbContext>(dataConnection, IdentityDbContext.SchemaName)))
        {
            await identity.Database.MigrateAsync(ct);
        }

        await using (var documents = new DocumentsDbContext(Options<DocumentsDbContext>(dataConnection, DocumentsDbContext.SchemaName)))
        {
            await documents.Database.MigrateAsync(ct);
        }

        await using (var assistant = new AssistantDbContext(Options<AssistantDbContext>(dataConnection, AssistantDbContext.SchemaName)))
        {
            await assistant.Database.MigrateAsync(ct);
        }

        await using (var onboarding = new OnboardingDbContext(Options<OnboardingDbContext>(dataConnection, OnboardingDbContext.SchemaName)))
        {
            await onboarding.Database.MigrateAsync(ct);
        }

        await using (var notifications = new NotificationsDbContext(Options<NotificationsDbContext>(dataConnection, NotificationsDbContext.SchemaName)))
        {
            await notifications.Database.MigrateAsync(ct);
        }

        await using (var vendors = new VendorsDbContext(Options<VendorsDbContext>(dataConnection, VendorsDbContext.SchemaName)))
        {
            await vendors.Database.MigrateAsync(ct);
        }

        await using (var catalog = new CatalogDbContext(Options<CatalogDbContext>(dataConnection, CatalogDbContext.SchemaName)))
        {
            await catalog.Database.MigrateAsync(ct);
        }

        await using (var work = new WorkDbContext(Options<WorkDbContext>(dataConnection, WorkDbContext.SchemaName)))
        {
            await work.Database.MigrateAsync(ct);
        }

        await using (var integration = new IntegrationDbContext(Options<IntegrationDbContext>(dataConnection, IntegrationDbContext.SchemaName)))
        {
            await integration.Database.MigrateAsync(ct);
        }

        await using (var feedback = new FeedbackDbContext(Options<FeedbackDbContext>(dataConnection, FeedbackDbContext.SchemaName)))
        {
            await feedback.Database.MigrateAsync(ct);
        }

        await using (var performance = new PerformanceDbContext(Options<PerformanceDbContext>(dataConnection, PerformanceDbContext.SchemaName)))
        {
            await performance.Database.MigrateAsync(ct);
        }

        await using (var billing = new BillingDbContext(Options<BillingDbContext>(dataConnection, BillingDbContext.SchemaName)))
        {
            await billing.Database.MigrateAsync(ct);
        }

        await using (var support = new SupportDbContext(Options<SupportDbContext>(dataConnection, SupportDbContext.SchemaName)))
        {
            await support.Database.MigrateAsync(ct);
        }

        await shared.Database.ExecuteSqlRawAsync(DatabaseRoles.DataScript, ct);
        await SeedAsync(dataConnection, ct);
    }

    /// <summary>Refuses every other database and every other computer.</summary>
    public static void CheckNames(string dataConnection, string keysConnection)
    {
        Check(dataConnection, DataName());
        Check(keysConnection, KeysName());
    }

    /// <summary>Removes one test database pair. Never anything else.</summary>
    public static async Task DropTestAsync(string server, string id, CancellationToken ct)
    {
        foreach (var name in new[] { "VMS_Test_" + id, "VMS_Keys_Test_" + id })
        {
            if (!TestName().IsMatch(name))
            {
                throw new InvalidOperationException("Only test databases are removed.");
            }

            await using var c = new SqlConnection(server + "Database=master");
            await c.OpenAsync(ct);
            await using var command = c.CreateCommand();
#pragma warning disable CA2100 // The name was checked against a fixed pattern
            command.CommandText = $"IF DB_ID('{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END";
#pragma warning restore CA2100
            await command.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task SeedAsync(string connection, CancellationToken ct)
    {
        await using var privacy = new PrivacyDbContext(Options<PrivacyDbContext>(connection, PrivacyDbContext.SchemaName));
        var now = DateTime.UtcNow;
        if (!await privacy.Subjects.AnyAsync(s => s.Id == WellKnown.OrganizationSubject, ct))
        {
            privacy.Subjects.Add(new Subject { Id = WellKnown.OrganizationSubject, SubjectType = nameof(SubjectType.Organization), CreatedAt = now });
        }

        const string Placeholder = "PLACEHOLDER. This text is not approved. The legal text replaces it before real data is used.";
        foreach (var (kind, title, summary) in new[]
        {
            ("SecurityPolicy", "PLACEHOLDER security policy", "Keep your password and devices safe, use licensed software, and tell us quickly about any security problem."),
            ("PrivacyNotice", "PLACEHOLDER privacy notice", "We use your details to assess and work with you. We keep them encrypted, show them only to people who need them, and you can ask to see, correct or delete them. AI only suggests; a person decides."),
        })
        {
            if (!await privacy.PolicyVersions.AnyAsync(p => p.Kind == kind, ct))
            {
                privacy.PolicyVersions.Add(new PolicyVersion { Id = SequentialId.Create(DateTimeOffset.UtcNow), Kind = kind, VersionNo = "placeholder-1", Title = title, Summary = summary, BodyText = Placeholder, PublishedAt = now });
            }
            else
            {
                // Placeholders from an earlier version had no text yet.
                await privacy.PolicyVersions.Where(p => p.Kind == kind && p.VersionNo == "placeholder-1" && p.BodyText == "")
                    .ExecuteUpdateAsync(u => u.SetProperty(p => p.Summary, summary).SetProperty(p => p.BodyText, Placeholder), ct);
            }
        }

        await privacy.SaveChangesAsync(ct);

        // Sign-ups made before 6C used another name for the same acceptance.
        await privacy.Consents.Where(c => c.Purpose == "sign-up").ExecuteUpdateAsync(u => u.SetProperty(c => c.Purpose, "policy"), ct);
        await using var identity = new IdentityDbContext(Options<IdentityDbContext>(connection, IdentityDbContext.SchemaName));
        await PermissionSeed.ApplyAsync(identity, ct);
    }

    private static DbContextOptions<T> Options<T>(string connection, string schema)
        where T : DbContext =>
        new DbContextOptionsBuilder<T>().UseSqlServer(connection, s => s.MigrationsHistoryTable("__Migrations", schema)).Options;

    private static void Check(string connection, Regex name)
    {
        var b = new SqlConnectionStringBuilder(connection);
        if (!name.IsMatch(b.InitialCatalog))
        {
            throw new InvalidOperationException($"'{b.InitialCatalog}' is not a VMS database.");
        }

        if (!b.DataSource.StartsWith(@".\", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Only SQL Server on this computer is allowed.");
        }
    }

    [GeneratedRegex("^VMS(_(Dev|Test_[0-9a-f]{32}))?$")]
    private static partial Regex DataName();

    [GeneratedRegex("^VMS_(Keys_)?Test_[0-9a-f]{32}$")]
    private static partial Regex TestName();

    [GeneratedRegex("^VMS_Keys(_(Dev|Test_[0-9a-f]{32}))?$")]
    private static partial Regex KeysName();

    /// <summary>Writes every destroyed key group as "subject,group" lines, to keep outside the backups.</summary>
    public static async Task<int> ExportDeletionsAsync(string keysConnection, string file, CancellationToken ct)
    {
        await using var connection = new Microsoft.Data.SqlClient.SqlConnection(keysConnection);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT DISTINCT SubjectId, GroupCode FROM [keys].[DestroyLog] ORDER BY SubjectId, GroupCode";
        var lines = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                lines.Add($"{reader.GetGuid(0):D},{reader.GetString(1)}");
            }
        }

        await File.WriteAllLinesAsync(file, lines, ct);
        return lines.Count;
    }

    /// <summary>After a restore: the keys of the list are destroyed again, so restored backups cannot bring deleted people back.</summary>
    public static async Task<int> ReapplyDeletionsAsync(string keysConnection, string file, CancellationToken ct)
    {
        var count = 0;
        await using var connection = new Microsoft.Data.SqlClient.SqlConnection(keysConnection);
        await connection.OpenAsync(ct);
        foreach (var line in await File.ReadAllLinesAsync(file, ct))
        {
            var parts = line.Split(',');
            if (parts.Length != 2 || !Guid.TryParse(parts[0], out var subject))
            {
                continue;
            }

            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM [keys].[SubjectKey] WHERE SubjectId = @s AND GroupCode = @g; DELETE FROM [keys].[FileKey] WHERE SubjectId = @s AND GroupCode = @g;";
            command.Parameters.AddWithValue("@s", subject);
            command.Parameters.AddWithValue("@g", parts[1]);
            count += await command.ExecuteNonQueryAsync(ct);
        }

        return count;
    }
}
