using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Assistant.Data;

/// <summary>The tables of schema "assistant".</summary>
public sealed class AssistantDbContext(DbContextOptions<AssistantDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "assistant";

    public DbSet<AgentRun> Runs => Set<AgentRun>();

    public DbSet<Suggestion> Suggestions => Set<Suggestion>();

    public DbSet<ProviderGate> Gates => Set<ProviderGate>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<AgentRun>(e =>
        {
            e.ToTable("AgentRun", "assistant");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.SubjectId, x.StartedAt });
            foreach (var name in new[] { nameof(AgentRun.PurposeCode), nameof(AgentRun.ProviderCode), nameof(AgentRun.ModelVersion), nameof(AgentRun.PromptVersion), nameof(AgentRun.RecordType), nameof(AgentRun.State), nameof(AgentRun.ProblemCode) })
            {
                e.Property<string>(name).HasColumnType("varchar(60)");
            }

            e.Property(x => x.ProblemCode).IsRequired(false);
            e.Property(x => x.FieldsSent).HasMaxLength(200);
            e.Property(x => x.Removed).HasMaxLength(200);
            e.Property(x => x.Cost).HasColumnType("decimal(18,4)");
        });
        modelBuilder.Entity<Suggestion>(e =>
        {
            e.ToTable("Suggestion", "assistant");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => x.ExpiresAt);
            e.HasOne<AgentRun>().WithMany().HasForeignKey(x => x.AgentRunId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ContentEnc).HasColumnType("varbinary(max)");
            e.Property(x => x.State).HasColumnType("varchar(60)");
            e.Property(x => x.ChangedFields).HasMaxLength(400);
        });
        modelBuilder.Entity<ProviderGate>(e =>
        {
            e.ToTable("ProviderGate", "assistant");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.PurposeCode, x.ProviderCode }).IsUnique();
            e.Property(x => x.PurposeCode).HasColumnType("varchar(60)");
            e.Property(x => x.ProviderCode).HasColumnType("varchar(60)");
        });
    }
}
