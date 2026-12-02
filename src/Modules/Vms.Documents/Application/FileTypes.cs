using System.IO.Compression;

namespace Vms.Documents.Application;

/// <summary>Finds out what a file is from its content. The name alone proves nothing.</summary>
public static class FileTypes
{
    public const string Pdf = "application/pdf";
    public const string Jpeg = "image/jpeg";
    public const string Png = "image/png";
    public const string Text = "text/plain";
    public const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    public const string Pptx = "application/vnd.openxmlformats-officedocument.presentationml.presentation";
    public const string Xml = "application/xml";
    public const string Tex = "application/x-tex";
    public const string Epub = "application/epub+zip";
    public const string Zip = "application/zip";

    /// <summary>Programs and macro files do not come in, also not inside an archive.</summary>
    private static readonly HashSet<string> Programs = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".com", ".scr", ".msi", ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".jar", ".lnk", ".reg", ".cpl", ".sys", ".docm", ".dotm", ".xlsm", ".xltm", ".pptm", ".zip", ".rar", ".7z", ".iso",
    };

    private const int MaxEntries = 2000;

    /// <summary>Limit for the opened size of a Word file, so that a small archive cannot fill the memory.</summary>
    private const long MaxOpened = 50 * 1024 * 1024;

    /// <summary>The content type, or null when the content and the name do not fit an allowed type.</summary>
    public static string? Find(string fileName, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var extension = Path.GetExtension(fileName).ToUpperInvariant();
        if (extension == ".PDF" && content.AsSpan().StartsWith("%PDF-"u8))
        {
            return Pdf;
        }

        if (extension is ".JPG" or ".JPEG" && Pictures.IsJpeg(content))
        {
            return Jpeg;
        }

        if (extension == ".PNG" && Pictures.IsPng(content))
        {
            return Png;
        }

        return extension is not (".DOCX" or ".XLSX") || !content.AsSpan().StartsWith("PK\u0003\u0004"u8) || Parts(content) is not { } parts ? null
            : extension == ".DOCX" && IsOffice(parts, "word", "word/document.xml") ? Docx
            : extension == ".XLSX" && IsOffice(parts, "xl", "xl/workbook.xml") ? Xlsx : null;
    }

    /// <summary>The types of job files. Manuscripts hold equations as embedded objects, so these are allowed here. Macros are not.</summary>
    public static string? FindJobFile(string fileName, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var extension = Path.GetExtension(fileName).ToUpperInvariant();
        switch (extension)
        {
            case ".PDF" or ".JPG" or ".JPEG" or ".PNG":
                return Find(fileName, content);
            case ".XML":
                return IsText(content) && FirstSign(content) == '<' ? Xml : null;
            case ".TEX":
                return IsText(content) ? Tex : null;
        }

        if (extension is not (".DOCX" or ".XLSX" or ".PPTX" or ".EPUB" or ".ZIP") || !content.AsSpan().StartsWith("PK\u0003\u0004"u8) || Parts(content) is not { } parts)
        {
            return null;
        }

        return extension switch
        {
            ".DOCX" => IsJobOffice(parts, "word", "word/document.xml") ? Docx : null,
            ".XLSX" => IsJobOffice(parts, "xl", "xl/workbook.xml") ? Xlsx : null,
            ".PPTX" => IsJobOffice(parts, "ppt", "ppt/presentation.xml") ? Pptx : null,
            ".EPUB" => parts.TryGetValue("mimetype", out var mime) && mime.AsSpan().StartsWith("application/epub+zip"u8) ? Epub : null,
            _ => parts.Keys.Any(k => Programs.Contains(Path.GetExtension(k)) || k.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(k)) ? null : Zip,
        };
    }

    /// <summary>Files whose parts are scanned one by one.</summary>
    public static bool IsArchive(string type) => type is Docx or Xlsx or Pptx or Epub or Zip;

    /// <summary>The parts of a Word or Excel file, or null when it is damaged or too large when opened.</summary>
    public static Dictionary<string, byte[]>? Parts(byte[] content)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
            if (zip.Entries.Count > MaxEntries)
            {
                return null;
            }

            var parts = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            var buffer = new byte[81920];
            foreach (var entry in zip.Entries)
            {
                using var from = entry.Open();
                using var to = new MemoryStream();
                int read;

                // The stated length is not trusted; what really comes out is counted.
                while ((read = from.Read(buffer)) > 0)
                {
                    total += read;
                    if (total > MaxOpened)
                    {
                        return null;
                    }

                    to.Write(buffer, 0, read);
                }

                if (!parts.TryAdd(entry.FullName, to.ToArray()))
                {
                    return null;
                }
            }

            return parts;
        }
        catch (Exception e) when (e is InvalidDataException or NotSupportedException or IOException)
        {
            return null;
        }
    }

    private static bool IsText(byte[] content) => content.Length > 0 && (content is [0xFF, 0xFE, ..] or [0xFE, 0xFF, ..] || !content.Contains((byte)0));

    private static char FirstSign(byte[] content)
    {
        using var reader = new StreamReader(new MemoryStream(content, 0, Math.Min(content.Length, 4096)), true);
        return reader.ReadToEnd().TrimStart().FirstOrDefault();
    }

    private static bool IsJobOffice(Dictionary<string, byte[]> parts, string folder, string main) =>
        parts.ContainsKey("[Content_Types].xml") && parts.ContainsKey(main)
        && !parts.Keys.Any(k => k.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase) || k.StartsWith(folder + "/activeX/", StringComparison.OrdinalIgnoreCase) || Programs.Contains(Path.GetExtension(k)));

    private static bool IsOffice(Dictionary<string, byte[]> parts, string folder, string main) =>
        parts.ContainsKey("[Content_Types].xml") && parts.ContainsKey(main)
        && !parts.Keys.Any(k => k.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase) || k.StartsWith(folder + "/activeX/", StringComparison.OrdinalIgnoreCase) || k.StartsWith(folder + "/embeddings/", StringComparison.OrdinalIgnoreCase));
}
