using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Security.Data;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class SharedDbContextDesignFactory : IDesignTimeDbContextFactory<SharedDbContext>
{
    public SharedDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<SharedDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", SharedDbContext.SchemaName)).Options);
}
