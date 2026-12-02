using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Catalog.Application;
using Vms.Catalog.Data;
using Vms.Catalog.Endpoints;
using Vms.Contracts;
using Vms.Security;
using Vms.Shared;

namespace Vms.Catalog;

/// <summary>Lists, customers, titles and allocation rules.</summary>
public sealed class CatalogModule : IVmsModule
{
    public string Name => "Catalog";

    public string Schema => "catalog";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<CatalogDbContext>(CatalogDbContext.SchemaName);
        services.AddScoped<Setup>();
        services.AddScoped<IJobSetup, JobSetup>();
        services.AddSingleton<CatalogCache>();
        services.AddSingleton<ICodeLists, CodeLists>();
        services.AddScoped<ListAdmin>();
        services.AddSingleton<IQuestionnaires, Questionnaires>();
        services.AddSingleton<IWorkCalendar, WorkCalendar>();
        services.AddSingleton<IMicroParameters, MicroParameters>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        SetupEndpoints.Map(endpoints);
        ListEndpoints.Map(endpoints);
    }
}
