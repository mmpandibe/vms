namespace Vms.Security;

/// <summary>An encrypted value as stored. It never shows its content, so it is safe in logs. Encryption is added in Stage 6.</summary>
public sealed class EncryptedValue(byte[] data)
{
    public ReadOnlyMemory<byte> Data { get; } = data;

    public override string ToString() => "[encrypted]";
}
