using System.Security.Cryptography;

namespace Vms.Security.Keys;

/// <summary>A master key held in memory. Tests use it directly; the Windows store loads it from a protected file.</summary>
public class AesMasterKey : IMasterKey
{
    private readonly byte[] masterKey;

    public AesMasterKey(byte[] masterKey, int version, string storeCode)
    {
        ArgumentNullException.ThrowIfNull(masterKey);
        if (masterKey.Length != 32)
        {
            throw new ArgumentException("The master key must have 32 bytes.", nameof(masterKey));
        }

        this.masterKey = masterKey;
        CurrentVersion = version;
        StoreCode = storeCode;
    }

    public int CurrentVersion { get; }

    public string StoreCode { get; }

    public static AesMasterKey ForTests() => new(RandomNumberGenerator.GetBytes(32), 1, "test");

    public byte[] Wrap(byte[] key, Guid keyId) => ValueCipher.Encrypt(masterKey, keyId, key, Bind(keyId, CurrentVersion));

    public byte[] Unwrap(byte[] wrapped, Guid keyId, int version)
    {
        if (version != CurrentVersion)
        {
            throw new PiiUnavailableException($"Master key version {version} is not available.");
        }

        return ValueCipher.Decrypt(masterKey, wrapped, Bind(keyId, version));
    }

    private static byte[] Bind(Guid keyId, int version) =>
        ValueCipher.Bind(keyId, "wrap", version.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
