using System.Security.Cryptography;
using System.Text;
using Vms.Security.Keys;

namespace Vms.Security;

internal sealed class PiiProtector(ISubjectKeys keys) : IPiiProtector
{
    public async Task<EncryptedValue> ProtectAsync(string value, PiiLocation location, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(value);
        var key = await keys.GetOrCreateAsync(location.SubjectId, location.Group, ct);
        var content = Encoding.UTF8.GetBytes(value);
        try
        {
            return new EncryptedValue(ValueCipher.Encrypt(key.Bytes, key.Id, content, Bind(key.Id, location)));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    public async Task<string> UnprotectAsync(EncryptedValue value, PiiLocation location, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(value);

        // An erased value is empty. Its key is gone on purpose, so readers get a mark instead of an error.
        if (value.Data.Length == 0)
        {
            return PersonalData.Deleted;
        }

        var key = await keys.FindAsync(location.SubjectId, location.Group, ct)
            ?? throw new PiiUnavailableException("The key no longer exists.") { KeyDestroyed = true };
        if (ValueCipher.KeyId(value.Data.Span) != key.Id)
        {
            throw new PiiUnavailableException("The value belongs to another key.");
        }

        var content = ValueCipher.Decrypt(key.Bytes, value.Data.Span, Bind(key.Id, location));
        try
        {
            return Encoding.UTF8.GetString(content);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    private static byte[] Bind(Guid keyId, PiiLocation l) =>
        ValueCipher.Bind(keyId, l.Table, l.Column, l.RowId.ToString("N"), l.SubjectId.ToString("N"), l.Group.ToString());
}
