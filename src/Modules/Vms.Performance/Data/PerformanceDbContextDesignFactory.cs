using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Performance.Data;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class PerformanceDbContextDesignFactory : IDesignTimeDbContextFactory<PerformanceDbContext>
{
    public PerformanceDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<PerformanceDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", PerformanceDbContext.SchemaName)).Options);
}
