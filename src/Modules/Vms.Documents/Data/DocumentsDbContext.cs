using Microsoft.EntityFrameworkCore;
using Vms.Security.Data;

namespace Vms.Documents.Data;

/// <summary>The tables of schema "documents".</summary>
public sealed class DocumentsDbContext(DbContextOptions<DocumentsDbContext> options) : VmsDbContext(options)
{
    public const string SchemaName = "documents";

    public DbSet<Document> Documents => Set<Document>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.Entity<Document>(e =>
        {
            e.ToTable("Document", "documents");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.SubjectId);
            e.HasIndex(x => new { x.OwnerRecordType, x.OwnerRecordId });
            e.HasIndex(x => x.StorageName).IsUnique();
            e.Property(x => x.OwnerRecordType).HasColumnType("varchar(60)");
            e.Property(x => x.Kind).HasColumnType("varchar(60)");
            e.Property(x => x.GroupCode).HasColumnType("varchar(60)");
            e.Property(x => x.FileNameEnc).HasColumnType("varbinary(1000)");
            e.Property(x => x.ContentType).HasColumnType("varchar(100)");
            e.Property(x => x.ContentMac).HasColumnType("binary(32)");
            e.Property(x => x.ScanState).HasColumnType("varchar(60)");
        });
    }
}
