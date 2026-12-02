using System.Runtime.Versioning;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Vms.Audit;
using Vms.Contracts;
using Vms.Identity;
using Vms.Notifications;
using Vms.Privacy;
using Vms.Security;
using Vms.Security.Keys;
using Vms.Shared;

namespace Vms.Database;

/// <summary>The same services as the application, for the local tools only.</summary>
[SupportedOSPlatform("windows")]
public static class LocalServices
{
    public static ServiceProvider Build(string data, string keys, IEmails emails)
    {
        DatabaseSetup.CheckNames(data, keys);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Vms"] = data,
            ["ConnectionStrings:VmsKeys"] = keys,
        }).Build();
        var s = new ServiceCollection();
        s.AddLogging();
        s.AddSingleton<IConfiguration>(configuration);
        s.AddSingleton(TimeProvider.System);
        s.AddSingleton<IMasterKey>(WindowsMasterKey.Load(WindowsMasterKey.DefaultFolder));
        s.AddVmsSecurity(configuration);
        foreach (IVmsModule module in new IVmsModule[] { new AuditModule(), new PrivacyModule(), new NotificationsModule(), new IdentityModule() })
        {
            module.AddServices(s, configuration);
        }

        s.Replace(ServiceDescriptor.Singleton(emails));
        return s.BuildServiceProvider();
    }
}
