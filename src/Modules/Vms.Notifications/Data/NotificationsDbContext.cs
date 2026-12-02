using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Notifications.Data;

/// <summary>The tables of schema "notifications".</summary>
public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "notifications";

    public DbSet<Chaser> Chasers => Set<Chaser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<Chaser>(e =>
        {
            e.ToTable("Chaser", "notifications");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.RecordId);
            e.HasIndex(x => x.DueAt).HasFilter("[SentAt] IS NULL AND [CancelledAt] IS NULL");
            e.Property(x => x.RuleCode).HasColumnType("varchar(60)");
            e.Property(x => x.RecordType).HasColumnType("varchar(60)");
        });
    }
}
