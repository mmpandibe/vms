using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace Vms.Security.Keys;

/// <summary>
/// Installed systems on Windows. The master key is in a file, encrypted with a key that Windows keeps for the machine
/// and does not export, so a Windows service can use it. The folder must allow only the service account and administrators.
/// Back up the file and the machine key together, with two people (see the operations runbook); losing them loses all PII.
/// </summary>
[SupportedOSPlatform("windows")]
public static class MachineMasterKey
{
    public const string FileName = "master-key-1.bin";
    private const int Version = 1;
    private const string KeyName = "VMS-Machine-Master-1";

    public static IMasterKey Load(string folder) => LoadOrCreate(folder, allowCreate: false);

    /// <summary>Creates the key only when there is none, and never replaces one.</summary>
    public static IMasterKey LoadOrCreate(string folder, bool allowCreate = true)
    {
        var file = Path.Combine(folder, FileName);
        if (File.Exists(file))
        {
            using var rsa = new RSACng(CngKey.Open(KeyName, CngProvider.MicrosoftSoftwareKeyStorageProvider, CngKeyOpenOptions.MachineKey));
            return new AesMasterKey(rsa.Decrypt(File.ReadAllBytes(file), RSAEncryptionPadding.OaepSHA256), Version, "windows-machine");
        }

        if (!allowCreate)
        {
            throw new InvalidOperationException($"The master key is not in {folder}. Run the installer first: Vms.Database install.");
        }

        Directory.CreateDirectory(folder);
        using var key = CngKey.Exists(KeyName, CngProvider.MicrosoftSoftwareKeyStorageProvider, CngKeyOpenOptions.MachineKey)
            ? CngKey.Open(KeyName, CngProvider.MicrosoftSoftwareKeyStorageProvider, CngKeyOpenOptions.MachineKey)
            : CngKey.Create(CngAlgorithm.Rsa, KeyName, new CngKeyCreationParameters
            {
                Provider = CngProvider.MicrosoftSoftwareKeyStorageProvider,
                KeyCreationOptions = CngKeyCreationOptions.MachineKey,
                ExportPolicy = CngExportPolicies.None,
                Parameters = { new CngProperty("Length", BitConverter.GetBytes(3072), CngPropertyOptions.None) },
            });
        using var protector = new RSACng(key);
        var bytes = RandomNumberGenerator.GetBytes(32);
        using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write))
        {
            stream.Write(protector.Encrypt(bytes, RSAEncryptionPadding.OaepSHA256));
        }

        return new AesMasterKey(bytes, Version, "windows-machine");
    }
}
