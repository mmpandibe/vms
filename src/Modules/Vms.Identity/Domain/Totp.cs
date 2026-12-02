using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;

namespace Vms.Identity.Domain;

/// <summary>Codes of authenticator apps (RFC 6238): six digits, 30 seconds, SHA-1 as all apps expect.</summary>
public static class Totp
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static byte[] NewSecret() => RandomNumberGenerator.GetBytes(20);

    public static long Step(DateTimeOffset now) => now.ToUnixTimeSeconds() / 30;

    public static string Code(byte[] secret, long step, int digits = 6)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        Span<byte> hash = stackalloc byte[20];
#pragma warning disable CA5350 // RFC 6238 authenticator apps use HMAC-SHA-1; it is not used for anything else
        HMACSHA1.HashData(secret, counter, hash);
#pragma warning restore CA5350
        var offset = hash[19] & 15;
        var number = (BinaryPrimitives.ReadInt32BigEndian(hash[offset..]) & 0x7fffffff) % (int)Math.Pow(10, digits);
        return number.ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0');
    }

    /// <summary>Accepts the step before and after, and never a step that was already used.</summary>
    public static long? Match(byte[] secret, string code, DateTimeOffset now, long? lastUsed)
    {
        var given = string.Concat((code ?? string.Empty).Where(char.IsAsciiDigit));
        long? found = null;
        for (var s = Step(now) - 1; s <= Step(now) + 1; s++)
        {
            var same = CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(Code(secret, s)), System.Text.Encoding.ASCII.GetBytes(given));
            if (same && (lastUsed is null || s > lastUsed))
            {
                found = s;
            }
        }

        return found;
    }

    public static string Base32(ReadOnlySpan<byte> data)
    {
        var text = new System.Text.StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                text.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }

            buffer &= (1 << bits) - 1;
        }

        if (bits > 0)
        {
            text.Append(Alphabet[(buffer << (5 - bits)) & 31]);
        }

        return text.ToString();
    }
}
