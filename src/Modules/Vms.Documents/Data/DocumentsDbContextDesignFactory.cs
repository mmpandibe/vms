using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Documents.Data;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class DocumentsDbContextDesignFactory : IDesignTimeDbContextFactory<DocumentsDbContext>
{
    public DocumentsDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<DocumentsDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", DocumentsDbContext.SchemaName)).Options);
}
