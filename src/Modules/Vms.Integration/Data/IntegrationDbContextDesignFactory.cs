using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Integration.Data;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class IntegrationDbContextDesignFactory : IDesignTimeDbContextFactory<IntegrationDbContext>
{
    public IntegrationDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<IntegrationDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", IntegrationDbContext.SchemaName)).Options);
}
