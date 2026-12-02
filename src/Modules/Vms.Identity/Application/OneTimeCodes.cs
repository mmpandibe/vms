using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Vms.Security.Keys;

namespace Vms.Identity.Application;

/// <summary>Codes are kept only as keyed hashes, bound to what they are for.</summary>
internal sealed class OneTimeCodes(IFingerprints hashes)
{
    public const int MaxAttempts = 5;

    public static string NewDigits() => RandomNumberGenerator.GetInt32(0, 100_000_000).ToString("D8", CultureInfo.InvariantCulture);

    public static string NewToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string NewRecoveryCode()
    {
        const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var text = RandomNumberGenerator.GetString(letters, 12);
        return $"{text[..4]}-{text[4..8]}-{text[8..]}";
    }

    public static string Clean(string? code) => string.Concat((code ?? string.Empty).Where(c => char.IsAsciiLetterOrDigit(c) || c == '_')).ToUpperInvariant();

    public Task<byte[]> HashAsync(string purpose, Guid id, string code, CancellationToken ct) =>
        hashes.ComputeRawAsync(FingerprintField.OneTimeCode, System.Text.Encoding.UTF8.GetBytes($"{purpose}|{id:N}|{code}"), ct);

    public async Task<bool> MatchesAsync(byte[] hash, string purpose, Guid id, string code, CancellationToken ct)
    {
        var given = await HashAsync(purpose, id, code, ct);
        return CryptographicOperations.FixedTimeEquals(hash, given);
    }
}
