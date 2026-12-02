using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.FileProviders;

namespace Vms.Api;

/// <summary>Serves the built web app from wwwroot, with its own content security policy. Addresses of the app fall back to index.html.</summary>
public static partial class WebApp
{
    private static string policy = string.Empty;

    /// <summary>The policy for pages. Inline scripts of index.html are allowed by their hash only, so nothing injected can run.</summary>
    public static string ContentSecurityPolicy => policy;

    /// <summary>Before sign-in: the files of the app need no account.</summary>
    public static WebApplication UseWebFiles(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (Files(app) is not { } files)
        {
            return app;
        }

        policy = Policy(files);
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = files,
            OnPrepareResponse = c =>
            {
                c.Context.Response.Headers.ContentSecurityPolicy = policy;

                // File names of scripts and styles change with each build, so they can be kept.
                c.Context.Response.Headers.CacheControl = c.File.Name == "index.html" ? "no-store" : "public, max-age=31536000, immutable";
            },
        });
        return app;
    }

    /// <summary>After the API: other addresses of the app get index.html.</summary>
    public static WebApplication MapWebApp(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (Files(app) is not { } files)
        {
            return app;
        }

        app.MapFallback(async context =>
        {
            var path = context.Request.Path.Value ?? string.Empty;
            if (path.StartsWith("/api/", StringComparison.Ordinal) || path.StartsWith("/ext/", StringComparison.Ordinal) || Path.HasExtension(path))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.Headers.ContentSecurityPolicy = policy;
            await context.Response.SendFileAsync(files.GetFileInfo("index.html"));
        }).AllowAnonymous();
        return app;
    }

    private static PhysicalFileProvider? Files(WebApplication app)
    {
        var root = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
        return File.Exists(Path.Combine(root, "index.html")) ? new PhysicalFileProvider(root) : null;
    }

    /// <summary>Angular puts component styles into style elements, so inline styles are allowed. Scripts are files of the app, or the inline scripts of index.html by hash.</summary>
    private static string Policy(PhysicalFileProvider files)
    {
        using var reader = new StreamReader(files.GetFileInfo("index.html").CreateReadStream());
        var html = reader.ReadToEnd();
        var hashes = string.Concat(InlineScript().Matches(html).Select(m => $" 'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(m.Groups[1].Value)))}'"));
        return $"default-src 'self'; script-src 'self'{hashes}; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    }

    [GeneratedRegex("<script(?![^>]*\\bsrc=)[^>]*>(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex InlineScript();
}
