using Microsoft.EntityFrameworkCore;

namespace Vms.Security.Data;

/// <summary>The tables of schema "shared".</summary>
public sealed class SharedDbContext(DbContextOptions<SharedDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "shared";

    public DbSet<Outbox> Outbox => Set<Outbox>();

    public DbSet<KeyCounter> KeyCounters => Set<KeyCounter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<Outbox>(e =>
        {
            e.ToTable("Outbox", "shared");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.EventType).HasColumnType("varchar(60)");
            e.HasIndex(x => new { x.SentAt, x.NextAttemptAt });
        });
        modelBuilder.Entity<KeyCounter>(e =>
        {
            e.ToTable("KeyCounter", "shared");
            e.HasKey(x => x.Prefix);
            e.Property(x => x.Prefix).HasColumnType("varchar(60)");
        });
    }
}
