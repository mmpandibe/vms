using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Notifications.Application;
using Vms.Notifications.Data;
using Vms.Security;
using Vms.Shared;

namespace Vms.Notifications;

/// <summary>Templates, email queue and reminders.</summary>
public sealed class NotificationsModule : IVmsModule
{
    public string Name => "Notifications";

    public string Schema => "notifications";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IEmails, LocalFolderEmails>();
        services.AddVmsDbContext<NotificationsDbContext>(NotificationsDbContext.SchemaName);
        services.AddScoped<Reminders>();
        services.AddScoped<IReminders>(p => p.GetRequiredService<Reminders>());
        services.AddHostedService<ReminderWorker>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        // Endpoints are added in the module's stage.
    }
}
