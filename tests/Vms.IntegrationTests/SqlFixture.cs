using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Vms.Api;
using Vms.Database;
using Vms.Security;
using Vms.Security.Keys;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Two new databases for one test class, removed at the end.</summary>
public sealed partial class SqlFixture : IAsyncLifetime
{
    private const string Server = @"Server=.\SQLEXPRESS;Integrated Security=true;Encrypt=true;TrustServerCertificate=true;";
    private readonly string id = Guid.NewGuid().ToString("N");
    private ServiceProvider? services;

    public string DataName => "VMS_Test_" + id;

    public string KeysName => "VMS_Keys_Test_" + id;

    public string Data => Server + "Database=" + DataName;

    public string Keys => Server + "Database=" + KeysName;

    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    public async ValueTask InitializeAsync()
    {
        try
        {
            await DatabaseSetup.UpdateAsync(Data, Keys, CancellationToken.None);
            services = Build(AesMasterKey.ForTests(), Clock);
        }
        catch
        {
            // A failed start would otherwise leave its databases behind.
            await DisposeAsync();
            throw;
        }
    }

    public ServiceProvider Build(IMasterKey master, TimeProvider clock)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Vms"] = Data,
            ["ConnectionStrings:VmsKeys"] = Keys,
        }).Build();
        var s = new ServiceCollection();
        s.AddLogging();
        s.AddSingleton<IConfiguration>(configuration);
        s.AddSingleton(clock);
        s.AddSingleton(master);
        s.AddVmsSecurity(configuration);
        foreach (var module in Modules.All)
        {
            module.AddServices(s, configuration);
        }

        s.Replace(ServiceDescriptor.Singleton(clock));
        return s.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    public AsyncServiceScope Scope() => services!.CreateAsyncScope();

    public static async Task ExecuteAsync(string connection, string sql)
    {
        await using var c = new SqlConnection(connection);
        await c.OpenAsync();
        await using var command = c.CreateCommand();
#pragma warning disable CA2100 // Fixed test text
        command.CommandText = sql;
        command.CommandTimeout = 120;
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync();
    }

    public static async Task<List<object?[]>> QueryAsync(string connection, string sql)
    {
        await using var c = new SqlConnection(connection);
        await c.OpenAsync();
        await using var command = c.CreateCommand();
#pragma warning disable CA2100 // Fixed test text
        command.CommandText = sql;
#pragma warning restore CA2100
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<object?[]>();
        while (await reader.ReadAsync())
        {
            var row = new object[reader.FieldCount];
            reader.GetValues(row);
            rows.Add(row);
        }

        return rows;
    }

    public async ValueTask DisposeAsync()
    {
        if (services is not null)
        {
            await services.DisposeAsync();
        }

        foreach (var name in new[] { DataName, KeysName })
        {
            if (!TestName().IsMatch(name))
            {
                throw new InvalidOperationException("Only test databases are removed.");
            }

            // Connections left by tests that changed their user would hold the database.
            SqlConnection.ClearAllPools();
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await ExecuteAsync(Server + "Database=master", $"IF DB_ID('{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END");
                    break;
                }
                catch (SqlException) when (attempt < 3)
                {
                    await Task.Delay(TimeSpan.FromSeconds(5));
                }
            }
        }
    }

    [GeneratedRegex("^VMS_(Keys_)?Test_[0-9a-f]{32}$")]
    private static partial Regex TestName();
}
