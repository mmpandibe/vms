using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Vms.Security;

/// <summary>AES-256-GCM. Layout: version (1), key ID (16), nonce (12), tag (16), content.</summary>
internal static class ValueCipher
{
    private const byte Version = 1;
    private const int KeyIdAt = 1;
    private const int NonceAt = KeyIdAt + 16;
    private const int TagAt = NonceAt + 12;
    private const int ContentAt = TagAt + 16;

    public static byte[] Encrypt(byte[] key, Guid keyId, ReadOnlySpan<byte> content, ReadOnlySpan<byte> boundTo)
    {
        var result = new byte[ContentAt + content.Length];
        result[0] = Version;
        keyId.TryWriteBytes(result.AsSpan(KeyIdAt, 16));
        RandomNumberGenerator.Fill(result.AsSpan(NonceAt, 12));
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(result.AsSpan(NonceAt, 12), content, result.AsSpan(ContentAt), result.AsSpan(TagAt, 16), boundTo);
        return result;
    }

    public static Guid KeyId(ReadOnlySpan<byte> data)
    {
        if (data.Length < ContentAt || data[0] != Version)
        {
            throw new PiiUnavailableException("The encrypted value has an unknown format.");
        }

        return new Guid(data.Slice(KeyIdAt, 16));
    }

    public static byte[] Decrypt(byte[] key, ReadOnlySpan<byte> data, ReadOnlySpan<byte> boundTo)
    {
        _ = KeyId(data);
        var content = new byte[data.Length - ContentAt];
        using var aes = new AesGcm(key, 16);
        try
        {
            aes.Decrypt(data.Slice(NonceAt, 12), data[ContentAt..], data.Slice(TagAt, 16), content, boundTo);
        }
        catch (AuthenticationTagMismatchException e)
        {
            throw new PiiUnavailableException("The encrypted value was changed, moved, or belongs to another key.", e);
        }

        return content;
    }

    /// <summary>Length-prefixed, so that two different places can never give the same bytes.</summary>
    public static byte[] Bind(Guid keyId, params ReadOnlySpan<string> parts)
    {
        using var stream = new MemoryStream();
        stream.Write(keyId.ToByteArray());
        Span<byte> length = stackalloc byte[4];
        foreach (var part in parts)
        {
            var bytes = Encoding.UTF8.GetBytes(part);
            BinaryPrimitives.WriteInt32BigEndian(length, bytes.Length);
            stream.Write(length);
            stream.Write(bytes);
        }

        return stream.ToArray();
    }
}
