using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Privacy.Data;

/// <summary>The tables of schema "privacy".</summary>
public sealed class PrivacyDbContext(DbContextOptions<PrivacyDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "privacy";

    public DbSet<Subject> Subjects => Set<Subject>();

    public DbSet<PolicyVersion> PolicyVersions => Set<PolicyVersion>();

    public DbSet<Consent> Consents => Set<Consent>();

    public DbSet<DataRequest> DataRequests => Set<DataRequest>();

    public DbSet<DataRequestStep> DataRequestSteps => Set<DataRequestStep>();

    public DbSet<RetentionRule> RetentionRules => Set<RetentionRule>();

    public DbSet<LegalHold> LegalHolds => Set<LegalHold>();

    public DbSet<BreachRecord> BreachRecords => Set<BreachRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<Subject>(e =>
        {
            e.ToTable("Subject", "privacy");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.SubjectType).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<PolicyVersion>(e =>
        {
            e.ToTable("PolicyVersion", "privacy");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Kind).HasColumnType("varchar(60)");
            e.Property(x => x.VersionNo).HasColumnType("varchar(60)");
            e.Property(x => x.Title).HasMaxLength(200);
        });
        modelBuilder.Entity<Consent>(e =>
        {
            e.ToTable("Consent", "privacy");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasOne<PolicyVersion>().WithMany().HasForeignKey(x => x.PolicyVersionId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Purpose).HasColumnType("varchar(60)");
            e.Property(x => x.IpEnc).HasColumnType("varbinary(1000)");
        });
        modelBuilder.Entity<DataRequest>(e =>
        {
            e.ToTable("DataRequest", "privacy", b => b.HasCheckConstraint("CK_DataRequest_TwoPeople", "[VerifiedByUserId] IS NULL OR [ApprovedByUserId] IS NULL OR [VerifiedByUserId] <> [ApprovedByUserId]"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.RecordKey).HasColumnType("varchar(20)");
            e.HasIndex(x => x.RecordKey).IsUnique();
            e.HasIndex(x => x.SubjectId);
            e.Property(x => x.RequestType).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.HasIndex(x => x.State);
            e.Property(x => x.DetailsEnc).HasColumnType("varbinary(max)");
            e.Property(x => x.TrackingTokenHash).HasColumnType("binary(32)");
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => x.TrackingTokenHash).IsUnique();
        });
        modelBuilder.Entity<DataRequestStep>(e =>
        {
            e.ToTable("DataRequestStep", "privacy");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<DataRequest>().WithMany().HasForeignKey(x => x.DataRequestId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.StepCode).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.HasIndex(x => x.State);
            e.Property(x => x.ResultCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<RetentionRule>(e =>
        {
            e.ToTable("RetentionRule", "privacy");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.GroupCode).HasColumnType("varchar(60)");
            e.Property(x => x.RecordType).HasColumnType("varchar(60)");
            e.Property(x => x.TriggerCode).HasColumnType("varchar(60)");
            e.Property(x => x.LegalBasis).HasMaxLength(200);
        });
        modelBuilder.Entity<LegalHold>(e =>
        {
            e.ToTable("LegalHold", "privacy");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.Property(x => x.GroupCode).HasColumnType("varchar(60)");
            e.Property(x => x.ReasonCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<BreachRecord>(e =>
        {
            e.ToTable("BreachRecord", "privacy");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.RecordKey).HasColumnType("varchar(20)");
            e.HasIndex(x => x.RecordKey).IsUnique();
            e.HasIndex(x => x.SubjectId);
            e.Property(x => x.Severity).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.HasIndex(x => x.State);
            e.Property(x => x.SummaryEnc).HasColumnType("varbinary(max)");
        });
    }
}
