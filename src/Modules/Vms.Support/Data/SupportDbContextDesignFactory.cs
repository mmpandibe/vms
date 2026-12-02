using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Support.Data;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class SupportDbContextDesignFactory : IDesignTimeDbContextFactory<SupportDbContext>
{
    public SupportDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<SupportDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", SupportDbContext.SchemaName)).Options);
}
