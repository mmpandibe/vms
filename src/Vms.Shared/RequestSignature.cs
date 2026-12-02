using System.Security.Cryptography;
using System.Text;

namespace Vms.Shared;

/// <summary>The signature of calls between VMS and another system, in both directions.</summary>
public static class RequestSignature
{
    public const string KeyHeader = "X-Vms-Key";
    public const string TimeHeader = "X-Vms-Time";
    public const string SignatureHeader = "X-Vms-Signature";
    public const string IdempotencyHeader = "Idempotency-Key";

    /// <summary>HMAC-SHA-256 in small hex letters over method, address with query, time in seconds, body hash and idempotency key.</summary>
    public static string Compute(string secret, string method, string pathAndQuery, string time, ReadOnlySpan<byte> body, string? idempotencyKey)
    {
        ArgumentNullException.ThrowIfNull(secret);
        ArgumentNullException.ThrowIfNull(method);
        var text = string.Join('\n', method.ToUpperInvariant(), pathAndQuery, time, Convert.ToHexStringLower(SHA256.HashData(body)), idempotencyKey ?? string.Empty);
        return Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(text)));
    }

    public static bool IsSame(string expected, string? given) =>
        given is not null && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(given));
}
