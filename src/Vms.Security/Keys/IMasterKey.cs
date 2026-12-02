namespace Vms.Security.Keys;

/// <summary>Locks and unlocks other keys. The master key itself never leaves this type and is never in a database.</summary>
public interface IMasterKey
{
    /// <summary>The version used to lock new keys.</summary>
    int CurrentVersion { get; }

    string StoreCode { get; }

    byte[] Wrap(byte[] key, Guid keyId);

    byte[] Unwrap(byte[] wrapped, Guid keyId, int version);
}
