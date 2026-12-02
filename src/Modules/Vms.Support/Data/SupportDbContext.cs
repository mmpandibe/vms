using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Support.Data;

/// <summary>The tables of schema "support".</summary>
public sealed class SupportDbContext(DbContextOptions<SupportDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "support";

    public DbSet<Ticket> Tickets => Set<Ticket>();

    public DbSet<TicketMessage> Messages => Set<TicketMessage>();

    public DbSet<ReportRun> Runs => Set<ReportRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<Ticket>(e =>
        {
            e.ToTable("Ticket", "support");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.RecordKey).HasColumnType("varchar(20)");
            e.HasIndex(x => x.RecordKey).IsUnique();
            e.Property(x => x.CategoryCode).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.SubjectId);
            e.Property(x => x.RowVersion).IsRowVersion();
        });
        modelBuilder.Entity<TicketMessage>(e =>
        {
            e.ToTable("TicketMessage", "support");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.BodyEnc).HasColumnType("varbinary(max)");
            e.HasIndex(x => new { x.TicketId, x.SentAt });
            e.HasIndex(x => x.SubjectId);
            e.HasOne<Ticket>().WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<ReportRun>(e =>
        {
            e.ToTable("ReportRun", "support");
            e.HasKey(x => new { x.Code, x.Day });
            e.Property(x => x.Code).HasColumnType("varchar(60)");
        });
    }
}
