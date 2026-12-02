using Vms.Api;
using Vms.Security;
using Vms.Security.Keys;

// Settings are read from the folder of the program, not from the folder it was started in.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi();
builder.Services.AddVmsSecurity(builder.Configuration);
if (builder.Environment.IsDevelopment())
{
    // Say at once what is wrong, instead of failing at the first request.
    foreach (var name in new[] { "Vms", "VmsKeys" })
    {
        if (string.IsNullOrEmpty(builder.Configuration.GetConnectionString(name)))
        {
            throw new InvalidOperationException($"Connection string '{name}' is missing. Check appsettings.Development.json.");
        }
    }

    builder.Services.AddDevelopmentMasterKey();
}
else if (builder.Configuration["MasterKey:Store"] is "windows-machine" or "windows-user")
{
    builder.Services.AddMachineMasterKey(builder.Configuration);
}

foreach (var module in Modules.All)
{
    module.AddServices(builder.Services, builder.Configuration);
}

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // Opens the key now, so that a problem is clear at the start.
    _ = app.Services.GetRequiredService<IMasterKey>();
}
else
{
    // An installed system without a key store stops here, before it takes any request.
    _ = app.Services.GetService<IMasterKey>() ?? throw new InvalidOperationException("No master key store is set up. Set MasterKey:Store, see the deployment guide.");
}

app.UseSecurityHeaders();

// Work that has started is finished even when the browser goes away. A cancelled SQL command can leave its
// cancel signal on the pooled connection, and then the next person's request fails ("batch is aborted").
app.Use((context, next) =>
{
    context.RequestAborted = CancellationToken.None;
    return next(context);
});
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();

// The release package carries the web app in wwwroot. Development serves it with the Angular tools instead.
app.UseWebFiles();
app.UseAuthentication();
app.UseRateLimiter();
app.UseCrossSiteProtection();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
var api = app.MapGroup("/api");
foreach (var module in Modules.All)
{
    module.MapEndpoints(api);
    module.MapExternalEndpoints(app);
}

app.MapWebApp();

await app.RunAsync();

/// <summary>Visible to the integration tests.</summary>
public partial class Program;
