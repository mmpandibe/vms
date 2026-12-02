using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Vms.Security.Data;

/// <summary>Rules every module's tables share: encrypted values as binary, UTC times.</summary>
public abstract class VmsDbContext(DbContextOptions options) : DbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        configurationBuilder.Properties<EncryptedValue>().HaveConversion<EncryptedConverter, EncryptedComparer>();
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcConverter>().HaveColumnType("datetime2(3)");
    }

    private sealed class EncryptedConverter() : ValueConverter<EncryptedValue, byte[]>(v => v.Data.ToArray(), b => new EncryptedValue(b));

    private sealed class EncryptedComparer() : ValueComparer<EncryptedValue>(
        (a, b) => Same(a, b),
        v => v.Data.Length,
        v => v)
    {
        private static bool Same(EncryptedValue? a, EncryptedValue? b) =>
            a is null || b is null ? ReferenceEquals(a, b) : a.Data.Span.SequenceEqual(b.Data.Span);
    }

    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
