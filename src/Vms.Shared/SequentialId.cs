using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Vms.Shared;

/// <summary>
/// Time-ordered IDs in the order SQL Server sorts uniqueidentifier values:
/// bytes 10 to 15 first. Version 7 IDs do not sort by time there (decision B-04).
/// </summary>
public static class SequentialId
{
    public static Guid Create(DateTimeOffset now)
    {
        Span<byte> id = stackalloc byte[16];
        RandomNumberGenerator.Fill(id[..10]);
        Span<byte> time = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(time, now.ToUnixTimeMilliseconds());
        time[2..].CopyTo(id[10..]);
        return new Guid(id);
    }
}
