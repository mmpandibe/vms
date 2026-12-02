using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Work.Data;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class WorkDbContextDesignFactory : IDesignTimeDbContextFactory<WorkDbContext>
{
    public WorkDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<WorkDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", WorkDbContext.SchemaName)).Options);
}
