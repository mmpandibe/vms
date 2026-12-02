using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Onboarding.Data;

/// <summary>The tables of schema "onboarding".</summary>
public sealed class OnboardingDbContext(DbContextOptions<OnboardingDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "onboarding";

    public DbSet<ApplicationRecord> Applications => Set<ApplicationRecord>();

    public DbSet<StateChange> StateChanges => Set<StateChange>();

    public DbSet<Contract> Contracts => Set<Contract>();

    public DbSet<CommercialTerm> Terms => Set<CommercialTerm>();

    public DbSet<TestFile> TestFiles => Set<TestFile>();

    public DbSet<Assessment> Assessments => Set<Assessment>();

    public DbSet<AssessmentRating> Ratings => Set<AssessmentRating>();

    public DbSet<ServiceUnit> ServiceUnits => Set<ServiceUnit>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<ApplicationRecord>(e =>
        {
            e.ToTable("Application", "onboarding");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.RecordKey).HasColumnType("varchar(20)");
            e.HasIndex(x => x.RecordKey).IsUnique();
            e.HasIndex(x => new { x.VendorId, x.ServiceCode }).IsUnique();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.State);
            foreach (var name in new[] { nameof(ApplicationRecord.ServiceCode), nameof(ApplicationRecord.Route), nameof(ApplicationRecord.State), nameof(ApplicationRecord.PriorityCode), nameof(ApplicationRecord.WaitsFor) })
            {
                e.Property<string?>(name).HasColumnType("varchar(60)");
            }

            e.Property(x => x.RowVersion).IsRowVersion();
        });
        modelBuilder.Entity<TestFile>(e =>
        {
            e.ToTable("TestFile", "onboarding");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.BusinessUnitId, x.ServiceCode });
            e.Property(x => x.ServiceCode).HasColumnType("varchar(60)");
            e.Property(x => x.Name).HasMaxLength(200);
        });
        modelBuilder.Entity<Assessment>(e =>
        {
            e.ToTable("Assessment", "onboarding");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasOne<ApplicationRecord>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TestFile>().WithMany().HasForeignKey(x => x.TestFileId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ResultCode).HasColumnType("varchar(60)");
            e.Property(x => x.RemarksEnc).HasColumnType("varbinary(max)");
        });
        modelBuilder.Entity<AssessmentRating>(e =>
        {
            e.ToTable("AssessmentRating", "onboarding", b => b.HasCheckConstraint("CK_AssessmentRating_Rating", "[Rating] BETWEEN 1 AND 5"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => new { x.AssessmentId, x.ParameterCode }).IsUnique();
            e.HasOne<Assessment>().WithMany().HasForeignKey(x => x.AssessmentId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ParameterCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<ServiceUnit>(e =>
        {
            e.ToTable("ServiceUnit", "onboarding");
            e.HasKey(x => x.ServiceCode);
            e.Property(x => x.ServiceCode).HasColumnType("varchar(60)");
        });
        modelBuilder.Entity<StateChange>(e =>
        {
            e.ToTable("StateChange", "onboarding");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasOne<ApplicationRecord>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.FromState).HasColumnType("varchar(60)");
            e.Property(x => x.ToState).HasColumnType("varchar(60)");
            e.Property(x => x.ReasonCode).HasColumnType("varchar(60)");
            e.Property(x => x.ReasonEnc).HasColumnType("varbinary(max)");
        });
        modelBuilder.Entity<Contract>(e =>
        {
            e.ToTable("Contract", "onboarding");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => new { x.VendorId, x.Kind, x.TemplateVersion, x.ApplicationId }).IsUnique().HasFilter(null);
            e.HasOne<ApplicationRecord>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Kind).HasColumnType("varchar(60)");
            e.Property(x => x.TemplateVersion).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.Property(x => x.SignerIpEnc).HasColumnType("varbinary(1000)");
        });
        modelBuilder.Entity<CommercialTerm>(e =>
        {
            e.ToTable("CommercialTerm", "onboarding");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => x.ContractId).IsUnique().HasFilter("[IsReplaced] = 0");
            e.HasOne<Contract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.UnitCode).HasColumnType("varchar(60)");
            e.Property(x => x.CurrencyCode).HasColumnType("varchar(60)");
            e.Property(x => x.RateEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.BudgetHoursEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.PaymentTermEnc).HasColumnType("varbinary(1000)");
        });
    }
}
