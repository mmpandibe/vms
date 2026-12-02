using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Integration.Data;

/// <summary>The tables of schema "integration".</summary>
public sealed class IntegrationDbContext(DbContextOptions<IntegrationDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "integration";

    public DbSet<Client> Clients => Set<Client>();

    public DbSet<ClientCustomer> Customers => Set<ClientCustomer>();

    public DbSet<PartnerVendor> Vendors => Set<PartnerVendor>();

    public DbSet<IdempotencyKey> Keys => Set<IdempotencyKey>();

    public DbSet<UsedSignature> Signatures => Set<UsedSignature>();

    public DbSet<CallLog> Calls => Set<CallLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<Client>(e =>
        {
            e.ToTable("Client", "integration");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.KeyId).IsUnique();
            e.HasIndex(x => x.SubjectId);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.AllowedOperations).HasMaxLength(200);
            e.Property(x => x.EventUrl).HasMaxLength(500);
            e.Property(x => x.SecretEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.OldSecretEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Property(x => x.KeyId).HasColumnType("varchar(60)");
            e.Property(x => x.UnknownServiceCode).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<ClientCustomer>(e =>
        {
            e.ToTable("ClientCustomer", "integration");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.ClientId, x.CustomerId }).IsUnique();
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<PartnerVendor>(e =>
        {
            e.ToTable("PartnerVendor", "integration");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.ClientId, x.PartnerCode }).IsUnique();
            e.HasIndex(x => new { x.ClientId, x.VendorId }).IsUnique();
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.PartnerCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<IdempotencyKey>(e =>
        {
            e.ToTable("IdempotencyKey", "integration");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.ClientId, x.KeyValue }).IsUnique();
            e.HasIndex(x => x.ExpiresAt);
            e.HasIndex(x => x.SubjectId);
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.KeyValue).HasColumnType("varchar(80)");
            e.Property(x => x.RequestHash).HasColumnType("binary(32)");
            e.Property(x => x.ResponseEnc).HasColumnType("varbinary(max)");
        });
        modelBuilder.Entity<UsedSignature>(e =>
        {
            e.ToTable("UsedSignature", "integration");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.ClientId, x.SignatureHash }).IsUnique();
            e.HasIndex(x => x.ExpiresAt);
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.SignatureHash).HasColumnType("binary(32)");
        });
        modelBuilder.Entity<CallLog>(e =>
        {
            e.ToTable("CallLog", "integration");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.CalledAt);
            e.HasIndex(x => x.SubjectId);
            e.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.MaskedBodyEnc).HasColumnType("varbinary(max)");
            e.Property(x => x.DirectionCode).HasColumnType("varchar(60)");
            e.Property(x => x.OperationCode).HasColumnType("varchar(60)");
            e.Property(x => x.ExternalId).HasColumnType("varchar(60)");
            e.Property(x => x.ResultCode).HasColumnType("varchar(60)");
        });
    }
}
