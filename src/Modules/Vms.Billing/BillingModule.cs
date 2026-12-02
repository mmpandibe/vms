using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Billing.Application;
using Vms.Billing.Data;
using Vms.Billing.Endpoints;
using Vms.Contracts;
using Vms.Security;
using Vms.Shared;

namespace Vms.Billing;

/// <summary>Invoices and payment status.</summary>
public sealed class BillingModule : IVmsModule
{
    public string Name => "Billing";

    public string Schema => "billing";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<BillingDbContext>(BillingDbContext.SchemaName);
        services.AddScoped<Invoices>();
        services.AddScoped<IInvoiceFacts>(p => p.GetRequiredService<Invoices>());
        services.AddScoped<IStartPart>(p => p.GetRequiredService<Invoices>());
        services.AddScoped<IReport>(p => p.GetRequiredService<Invoices>());
        services.AddScoped<IReminderSender, InvoiceReminders>();
        services.AddHostedService<InvoiceWorker>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        BillingEndpoints.Map(endpoints);
    }
}
