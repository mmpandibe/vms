namespace Vms.Documents.Application;

/// <summary>Takes out what a picture says about where and how it was made, such as the place in a phone photo.</summary>
public static class Pictures
{
    private static readonly byte[] PngStart = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    public static bool IsJpeg(ReadOnlySpan<byte> content) => content.Length > 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF;

    public static bool IsPng(ReadOnlySpan<byte> content) => content.StartsWith(PngStart);

    /// <summary>The picture without extra data, or null when it is damaged.</summary>
    public static byte[]? Clean(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return IsJpeg(content) ? Jpeg(content) : IsPng(content) ? Png(content) : null;
    }

    private static byte[]? Jpeg(byte[] c)
    {
        using var to = new MemoryStream();
        to.Write(c, 0, 2);
        var at = 2;
        while (at + 4 <= c.Length)
        {
            if (c[at] != 0xFF)
            {
                return null;
            }

            var marker = c[at + 1];
            var length = (c[at + 2] << 8) | c[at + 3];
            if (length < 2 || at + 2 + length > c.Length)
            {
                return null;
            }

            // APP1 to APP13 and comments hold the extra data; APP0 and APP14 are needed to show the colours.
            if (marker is not ((>= 0xE1 and <= 0xED) or 0xEF or 0xFE))
            {
                to.Write(c, at, 2 + length);
            }

            at += 2 + length;
            if (marker == 0xDA)
            {
                // The picture itself follows, up to the end mark. Anything after that is dropped.
                var end = c.AsSpan(at).LastIndexOf([(byte)0xFF, (byte)0xD9]);
                if (end < 0)
                {
                    return null;
                }

                to.Write(c, at, end + 2);
                return to.ToArray();
            }
        }

        return null;
    }

    private static byte[]? Png(byte[] c)
    {
        using var to = new MemoryStream();
        to.Write(c, 0, 8);
        var at = 8;
        while (at + 12 <= c.Length)
        {
            var length = ((long)c[at] << 24) | ((long)c[at + 1] << 16) | ((long)c[at + 2] << 8) | c[at + 3];
            if (at + 12 + length > c.Length)
            {
                return null;
            }

            var name = System.Text.Encoding.ASCII.GetString(c, at + 4, 4);
            if (name is "IHDR" or "PLTE" or "tRNS" or "IDAT" or "IEND" or "gAMA" or "sRGB")
            {
                to.Write(c, at, (int)length + 12);
            }

            at += (int)length + 12;
            if (name == "IEND")
            {
                return to.ToArray();
            }
        }

        return null;
    }
}
