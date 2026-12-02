using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Audit.Data;

/// <summary>The tables of schema "audit".</summary>
public sealed class AuditDbContext(DbContextOptions<AuditDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "audit";

    public DbSet<Entry> Entries => Set<Entry>();

    public DbSet<ChainCheck> ChainChecks => Set<ChainCheck>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<Entry>(e =>
        {
            e.ToTable("Entry", "audit");
            e.HasKey(x => x.EntryNo);
            e.Property(x => x.EntryNo).UseIdentityColumn();
            e.Property(x => x.ActionCode).HasColumnType("varchar(60)");
            e.Property(x => x.RecordType).HasColumnType("varchar(60)");
            e.Property(x => x.FieldGroups).HasColumnType("varchar(60)");
            e.Property(x => x.PurposeCode).HasColumnType("varchar(60)");
            e.Property(x => x.ResultCode).HasColumnType("varchar(60)");
            e.Property(x => x.PreviousHash).HasColumnType("binary(32)");
            e.Property(x => x.EntryHash).HasColumnType("binary(32)");
            e.HasIndex(x => new { x.RecordType, x.RecordId });
            e.HasIndex(x => x.EntryAt);
        });
        modelBuilder.Entity<ChainCheck>(e =>
        {
            e.ToTable("ChainCheck", "audit");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
        });
    }
}
