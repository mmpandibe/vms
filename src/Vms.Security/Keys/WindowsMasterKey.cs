using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace Vms.Security.Keys;

/// <summary>
/// Development only. The master key is in a file, encrypted with a key that Windows keeps for the
/// current user and does not export. Losing the Windows account loses the key, so test data only.
/// </summary>
[SupportedOSPlatform("windows")]
public static class WindowsMasterKey
{
    private const int Version = 1;
    private const string KeyName = "VMS-Development-Master-1";

    /// <summary>In the user folder, not in AppData: Windows gives packaged apps a private copy of AppData, so a
    /// terminal and an app would see different files there.</summary>
    public static string DefaultFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".vms");

    public static IMasterKey LoadOrCreate(string folder) => LoadOrCreate(folder, KeyName, allowCreate: true);

    public static IMasterKey Load(string folder) => LoadOrCreate(folder, KeyName, allowCreate: false);

    private static AesMasterKey LoadOrCreate(string folder, string keyName, bool allowCreate)
    {
        var file = Path.Combine(folder, "master-key-1.bin");
        if (File.Exists(file))
        {
            using var rsa = new RSACng(CngKey.Open(keyName));
            return new AesMasterKey(rsa.Decrypt(File.ReadAllBytes(file), RSAEncryptionPadding.OaepSHA256), Version, "windows-user");
        }

        if (!allowCreate)
        {
            throw new InvalidOperationException($"The development master key is not in {folder}. Run: dotnet run --project tools/Vms.Database -- update-dev");
        }

        Directory.CreateDirectory(folder);
        using var key = CngKey.Exists(keyName)
            ? CngKey.Open(keyName)
            : CngKey.Create(CngAlgorithm.Rsa, keyName, new CngKeyCreationParameters
            {
                ExportPolicy = CngExportPolicies.None,
                Parameters = { new CngProperty("Length", BitConverter.GetBytes(3072), CngPropertyOptions.None) },
            });
        using var protector = new RSACng(key);
        var bytes = RandomNumberGenerator.GetBytes(32);

        // CreateNew: never replace an existing master key, because that would lose all PII.
        using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write))
        {
            stream.Write(protector.Encrypt(bytes, RSAEncryptionPadding.OaepSHA256));
        }

        return new AesMasterKey(bytes, Version, "windows-user");
    }
}
