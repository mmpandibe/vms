using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Performance.Data;

/// <summary>The tables of schema "performance".</summary>
public sealed class PerformanceDbContext(DbContextOptions<PerformanceDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "performance";

    public DbSet<ScoreRule> ScoreRules => Set<ScoreRule>();

    public DbSet<VendorScore> VendorScores => Set<VendorScore>();

    public DbSet<RatingSet> RatingSets => Set<RatingSet>();

    public DbSet<MicroRating> MicroRatings => Set<MicroRating>();

    public DbSet<Contest> Contests => Set<Contest>();

    public DbSet<LeftOutFile> LeftOut => Set<LeftOutFile>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<ScoreRule>(e =>
        {
            e.ToTable("ScoreRule", "performance");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.CustomerId, x.VersionNo }).IsUnique();
            foreach (var weight in new[] { nameof(ScoreRule.WeightTat), nameof(ScoreRule.WeightPositive), nameof(ScoreRule.WeightNegative), nameof(ScoreRule.WeightCustomerNegative) })
            {
                e.Property(weight).HasColumnType("decimal(5,2)");
            }
        });
        modelBuilder.Entity<VendorScore>(e =>
        {
            e.ToTable("VendorScore", "performance");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.ServiceCode).HasColumnType("varchar(60)");
            e.HasIndex(x => x.VendorId);
            e.HasIndex(x => x.SubjectId);
            e.HasOne<ScoreRule>().WithMany().HasForeignKey(x => x.ScoreRuleId).OnDelete(DeleteBehavior.Restrict);
            foreach (var part in new[] { nameof(VendorScore.AvailabilityPct), nameof(VendorScore.TatPct), nameof(VendorScore.PositivePct), nameof(VendorScore.NegativePct), nameof(VendorScore.CustomerNegativePct), nameof(VendorScore.TotalScore) })
            {
                e.Property(part).HasColumnType("decimal(7,2)");
            }
        });
        modelBuilder.Entity<RatingSet>(e =>
        {
            e.ToTable("RatingSet", "performance");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.ServiceCode).HasColumnType("varchar(60)");
            e.Property(x => x.ProcessCode).HasColumnType("varchar(60)");
            e.Property(x => x.RemarkEnc).HasColumnType("varbinary(max)");
            e.HasIndex(x => new { x.VendorId, x.ServiceCode });
            e.HasIndex(x => x.SubjectId);
        });
        modelBuilder.Entity<MicroRating>(e =>
        {
            e.ToTable("MicroRating", "performance");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.ParameterCode).HasColumnType("varchar(60)");
            e.HasIndex(x => new { x.RatingSetId, x.ParameterCode }).IsUnique();
            e.HasOne<RatingSet>().WithMany().HasForeignKey(x => x.RatingSetId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Contest>(e =>
        {
            e.ToTable("Contest", "performance");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.RecordKey).HasColumnType("varchar(20)");
            e.HasIndex(x => x.RecordKey).IsUnique();
            e.Property(x => x.ServiceCode).HasColumnType("varchar(60)");
            e.Property(x => x.KindCode).HasColumnType("varchar(60)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.Property(x => x.ReasonEnc).HasColumnType("varbinary(max)");
            e.Property(x => x.AnswerEnc).HasColumnType("varbinary(max)");
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.VendorId, x.ServiceCode, x.KindCode, x.ComplexityLevel, x.CustomerId, x.RatingSetId }).IsUnique().HasFilter("[State] = 'Open'").HasDatabaseName("UX_Contest_Open");
            e.HasIndex(x => x.SubjectId);
            e.HasOne<VendorScore>().WithMany().HasForeignKey(x => x.VendorScoreId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<RatingSet>().WithMany().HasForeignKey(x => x.RatingSetId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<LeftOutFile>(e =>
        {
            e.ToTable("LeftOutFile", "performance");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.VendorId, x.JobId }).IsUnique();
            e.HasOne<Contest>().WithMany().HasForeignKey(x => x.ContestId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
