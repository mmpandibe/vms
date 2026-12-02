using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Documents.Application;
using Vms.Documents.Data;
using Vms.Security;
using Vms.Shared;

namespace Vms.Documents;

/// <summary>Upload, scan, encryption and download.</summary>
public sealed class DocumentsModule : IVmsModule
{
    public string Name => "Documents";

    public string Schema => "documents";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<DocumentsDbContext>(DocumentsDbContext.SchemaName);
        services.AddSingleton<FileStore>();
        services.AddSingleton<IMalwareScanner, WindowsScanner>();
        services.AddSingleton<ITextReader, WordText>();
        services.AddSingleton<ITextReader, PdfText>();
        services.AddSingleton<ITextReader, SheetText>();
        services.AddScoped<IDocuments, DocumentStore>();
        services.AddScoped<IErasureStep, DocumentErasure>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        // Files are reached only through the modules that know who may see them.
    }
}
