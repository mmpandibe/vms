using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Feedback.Data;

/// <summary>The tables of schema "feedback".</summary>
public sealed class FeedbackDbContext(DbContextOptions<FeedbackDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "feedback";

    public DbSet<FeedbackThread> Threads => Set<FeedbackThread>();

    public DbSet<FeedbackMessage> Messages => Set<FeedbackMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<FeedbackThread>(e =>
        {
            e.ToTable("Thread", "feedback");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.RecordKey).HasColumnType("varchar(20)");
            e.HasIndex(x => x.RecordKey).IsUnique();
            e.HasIndex(x => x.JobId).IsUnique().HasFilter("[State] <> 'Closed'").HasDatabaseName("UX_Thread_Open");
            e.HasIndex(x => new { x.VendorId, x.State });
            e.HasIndex(x => x.SubjectId);
            e.Property(x => x.TypeCode).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.Property(x => x.RowVersion).IsRowVersion();
        });
        modelBuilder.Entity<FeedbackMessage>(e =>
        {
            e.ToTable("Message", "feedback");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.ThreadId, x.SentAt });
            e.HasIndex(x => x.SubjectId);
            e.HasOne<FeedbackThread>().WithMany().HasForeignKey(x => x.ThreadId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.BodyEnc).HasColumnType("varbinary(max)");
        });
    }
}
