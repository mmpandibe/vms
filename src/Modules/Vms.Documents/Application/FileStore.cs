using Microsoft.Extensions.Configuration;

namespace Vms.Documents.Application;

/// <summary>Encrypted files under random names, in a folder outside the website.</summary>
internal sealed class FileStore(IConfiguration configuration)
{
    public async Task WriteAsync(Guid name, byte[] content, CancellationToken ct)
    {
        var path = PathOf(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // A half-written file never gets the final name.
        var part = path + ".part";
        await File.WriteAllBytesAsync(part, content, ct);
        File.Move(part, path);
    }

    public async Task<byte[]?> ReadAsync(Guid name, CancellationToken ct) =>
        File.Exists(PathOf(name)) ? await File.ReadAllBytesAsync(PathOf(name), ct) : null;

    public void Remove(Guid name)
    {
        File.Delete(PathOf(name));
        File.Delete(PathOf(name) + ".part");
    }

    private string PathOf(Guid name)
    {
        var folder = configuration["Documents:Folder"];
        if (string.IsNullOrEmpty(folder))
        {
            throw new InvalidOperationException("No folder for documents is set up.");
        }

        var text = name.ToString("N");
        return Path.Combine(Environment.ExpandEnvironmentVariables(folder), text[..2], text);
    }
}
