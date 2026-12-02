using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Work.Data;

/// <summary>The tables of schema "work".</summary>
public sealed class WorkDbContext(DbContextOptions<WorkDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "work";

    public DbSet<Job> Jobs => Set<Job>();

    public DbSet<JobStateChange> StateChanges => Set<JobStateChange>();

    public DbSet<JobAssignment> Assignments => Set<JobAssignment>();

    public DbSet<AllocationLog> AllocationLogs => Set<AllocationLog>();

    public DbSet<CapacityReservation> Reservations => Set<CapacityReservation>();

    public DbSet<JobFile> Files => Set<JobFile>();

    public DbSet<Submission> Submissions => Set<Submission>();

    public DbSet<QcCheck> Checks => Set<QcCheck>();

    public DbSet<ThresholdRequest> Thresholds => Set<ThresholdRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<Job>(e =>
        {
            e.ToTable("Job", "work");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.RecordKey).HasColumnType("varchar(20)");
            e.HasIndex(x => x.RecordKey).IsUnique();
            e.HasIndex(x => new { x.TitleId, x.ServiceCode, x.ArticleCode }).IsUnique().HasFilter("[State] <> 'Withdrawn'");
            e.HasIndex(x => new { x.ClientId, x.ExternalId }).IsUnique().HasFilter("[ClientId] IS NOT NULL");
            e.Property(x => x.ExternalId).HasColumnType("varchar(60)");
            e.HasIndex(x => new { x.State, x.DueAt });
            e.HasIndex(x => new { x.VendorId, x.State });
            e.Property(x => x.Units).HasColumnType("decimal(18,4)");
            e.Property(x => x.UnitsFinal).HasColumnType("decimal(18,4)");
            e.Property(x => x.RoundNo).HasDefaultValue(1);
            e.Property(x => x.ThresholdState).HasColumnType("varchar(60)").HasDefaultValue("None");
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Property(x => x.ServiceCode).HasColumnType("varchar(60)");
            e.Property(x => x.ArticleCode).HasColumnType("varchar(60)");
            e.Property(x => x.UnitCode).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.Property(x => x.NeedCode).HasColumnType("varchar(60)");
            e.Property(x => x.PriorityCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<JobStateChange>(e =>
        {
            e.ToTable("JobStateChange", "work");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ReasonEnc).HasColumnType("varbinary(max)");
            e.Property(x => x.FromState).HasColumnType("varchar(60)");
            e.Property(x => x.ToState).HasColumnType("varchar(60)");
            e.Property(x => x.ReasonCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<JobAssignment>(e =>
        {
            e.ToTable("JobAssignment", "work");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => x.JobId).IsUnique().HasFilter("[EndedAt] IS NULL");
            e.HasIndex(x => new { x.VendorId, x.AssignedAt });
            e.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ModeCode).HasColumnType("varchar(60)");
            e.Property(x => x.EndReasonCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<AllocationLog>(e =>
        {
            e.ToTable("AllocationLog", "work");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<CapacityReservation>(e =>
        {
            e.ToTable("CapacityReservation", "work");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.JobAssignmentId, x.WorkDate }).IsUnique();
            e.HasIndex(x => new { x.VendorId, x.ServiceCode, x.WorkDate });
            e.HasOne<JobAssignment>().WithMany().HasForeignKey(x => x.JobAssignmentId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.UnitsReserved).HasColumnType("decimal(18,4)");
            e.Property(x => x.ServiceCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<Submission>(e =>
        {
            e.ToTable("Submission", "work");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.JobId, x.RoundNo }).IsUnique();
            e.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<JobAssignment>().WithMany().HasForeignKey(x => x.JobAssignmentId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.UnitsActual).HasColumnType("decimal(18,4)");
        });
        modelBuilder.Entity<QcCheck>(e =>
        {
            e.ToTable("QcCheck", "work");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubmissionId).IsUnique();
            e.HasIndex(x => x.SubjectId);
            e.HasOne<Submission>().WithMany().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ResultCode).HasColumnType("varchar(60)");
            e.Property(x => x.RemarkEnc).HasColumnType("varbinary(max)");
        });
        modelBuilder.Entity<ThresholdRequest>(e =>
        {
            e.ToTable("ThresholdRequest", "work");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.JobId).IsUnique().HasFilter("[DecisionCode] IS NULL");
            e.HasIndex(x => x.SubjectId);
            e.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Submission>().WithMany().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.UnitCode).HasColumnType("varchar(60)");
            e.Property(x => x.DecisionCode).HasColumnType("varchar(60)");
            e.Property(x => x.LimitValue).HasColumnType("decimal(18,4)");
            e.Property(x => x.RequestedValue).HasColumnType("decimal(18,4)");
            e.Property(x => x.ReasonEnc).HasColumnType("varbinary(max)");
            e.Property(x => x.RemarkEnc).HasColumnType("varbinary(max)");
        });
        modelBuilder.Entity<JobFile>(e =>
        {
            e.ToTable("JobFile", "work");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.DocumentId).IsUnique();
            e.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.DirectionCode).HasColumnType("varchar(60)");
        });
    }
}
