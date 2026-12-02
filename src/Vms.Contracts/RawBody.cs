using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace Vms.Contracts;

/// <summary>A file sent as the whole body. It stays in memory; a form upload would leave an unencrypted copy on disk.</summary>
public static class RawBody
{
    public static async Task<(byte[]? Content, string? Problem)> ReadAsync(HttpContext http, long max, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
        {
            size.MaxRequestBodySize = max;
        }

        if (http.Request.ContentLength is not { } length || length > max)
        {
            return (null, http.Request.ContentLength is null ? "failed" : "file-too-large");
        }

        var content = new byte[(int)length];
        await http.Request.Body.ReadExactlyAsync(content, ct);
        return (content, null);
    }

    public static string FileName(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        return WebUtility.UrlDecode(http.Request.Headers["X-File-Name"].ToString());
    }
}
