using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Security.Keys;

/// <summary>The tables of schema "keys".</summary>
public sealed class KeysDbContext(DbContextOptions<KeysDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "keys";

    public DbSet<MasterKeyVersion> MasterKeyVersions => Set<MasterKeyVersion>();

    public DbSet<SubjectKey> SubjectKeys => Set<SubjectKey>();

    public DbSet<FileKey> FileKeys => Set<FileKey>();

    public DbSet<FingerprintKey> FingerprintKeys => Set<FingerprintKey>();

    public DbSet<DestroyLog> DestroyLogs => Set<DestroyLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<MasterKeyVersion>(e =>
        {
            e.ToTable("MasterKeyVersion", "keys");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.StoreCode).HasColumnType("varchar(60)");
            e.Property(x => x.StoreReference).HasMaxLength(200);
            e.HasIndex(x => x.VersionNo).IsUnique();
        });
        modelBuilder.Entity<SubjectKey>(e =>
        {
            e.ToTable("SubjectKey", "keys");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.GroupCode).HasColumnType("varchar(60)");
            e.Property(x => x.WrappedKey).HasColumnType("varbinary(1024)");
            e.HasOne<MasterKeyVersion>().WithMany().HasForeignKey(x => x.MasterKeyVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.SubjectId, x.GroupCode }).IsUnique();
        });
        modelBuilder.Entity<FileKey>(e =>
        {
            e.ToTable("FileKey", "keys");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.GroupCode).HasColumnType("varchar(60)");
            e.Property(x => x.WrappedKey).HasColumnType("varbinary(1024)");
            e.HasOne<MasterKeyVersion>().WithMany().HasForeignKey(x => x.MasterKeyVersionId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<FingerprintKey>(e =>
        {
            e.ToTable("FingerprintKey", "keys");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.FieldType).HasColumnType("varchar(60)");
            e.Property(x => x.WrappedKey).HasColumnType("varbinary(1024)");
            e.HasOne<MasterKeyVersion>().WithMany().HasForeignKey(x => x.MasterKeyVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.FieldType, x.VersionNo }).IsUnique();
        });
        modelBuilder.Entity<DestroyLog>(e =>
        {
            e.ToTable("DestroyLog", "keys");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.GroupCode).HasColumnType("varchar(60)");
        });
    }
}
