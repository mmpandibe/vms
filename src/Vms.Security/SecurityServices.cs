using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Security.Data;
using Vms.Security.Keys;

namespace Vms.Security;

public static class SecurityServices
{
    public static IServiceCollection AddVmsSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddScoped(_ => new DbSession(Connection(configuration, "Vms")));
        services.AddVmsDbContext<SharedDbContext>(SharedDbContext.SchemaName);
        services.AddDbContext<KeysDbContext>(o => o.UseSqlServer(
            Connection(configuration, "VmsKeys"),
            s => s.MigrationsHistoryTable("__Migrations", KeysDbContext.SchemaName)));
        services.AddScoped<RecordKeys>();
        services.AddSingleton<KeyCache>();
        services.AddSingleton<FingerprintKeyCache>();
        services.AddSingleton<MasterKeyVersions>();
        services.AddScoped<ISubjectKeys, SubjectKeys>();
        services.AddScoped<IFingerprints, Fingerprints>();
        services.AddScoped<IPiiProtector, PiiProtector>();
        services.AddScoped<PersonalData>();
        services.AddScoped<IFileVault, FileVault>();
        return services;
    }

    /// <summary>A module's context on the request's shared connection.</summary>
    public static IServiceCollection AddVmsDbContext<T>(this IServiceCollection services, string schema)
        where T : VmsDbContext
    {
        services.AddDbContext<T>((p, o) => o.UseSqlServer(
            p.GetRequiredService<DbSession>().Connection,
            s => s.MigrationsHistoryTable("__Migrations", schema)).AddInterceptors(new JoinInterceptor(p.GetRequiredService<DbSession>())));

        // All tables together, for access and deletion requests.
        services.AddScoped<VmsDbContext>(p => p.GetRequiredService<T>());
        return services;
    }

    /// <summary>Installed systems: the key of the machine (windows-machine), or of the Windows account for a pilot without administrator rights (windows-user), in the folder of MasterKey:Folder.</summary>
    public static IServiceCollection AddMachineMasterKey(this IServiceCollection services, IConfiguration configuration)
    {
        var folder = configuration["MasterKey:Folder"];
        if (string.IsNullOrEmpty(folder))
        {
            throw new InvalidOperationException("The setting MasterKey:Folder is missing.");
        }

        var user = configuration["MasterKey:Store"] == "windows-user";
        services.AddSingleton(_ => OperatingSystem.IsWindows()
            ? user ? WindowsMasterKey.Load(Environment.ExpandEnvironmentVariables(folder)) : MachineMasterKey.Load(Environment.ExpandEnvironmentVariables(folder))
            : throw new PlatformNotSupportedException("The machine master key needs Windows. Choose a key vault (O-08)."));
        return services;
    }

    /// <summary>Development: the Windows-protected key. Nothing is registered elsewhere, so the app stops until a key store is chosen.</summary>
    public static IServiceCollection AddDevelopmentMasterKey(this IServiceCollection services)
    {
        services.AddSingleton(_ => OperatingSystem.IsWindows()
            ? WindowsMasterKey.Load(WindowsMasterKey.DefaultFolder)
            : throw new PlatformNotSupportedException("The development master key needs Windows."));
        return services;
    }

    private static string Connection(IConfiguration configuration, string name)
    {
        var text = configuration.GetConnectionString(name)
            ?? throw new InvalidOperationException($"Connection string '{name}' is missing.");
        return new SqlConnectionStringBuilder(text) { ApplicationName = "VMS", Encrypt = true }.ConnectionString;
    }
}
