using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Privacy.Data;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class PrivacyDbContextDesignFactory : IDesignTimeDbContextFactory<PrivacyDbContext>
{
    public PrivacyDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<PrivacyDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", PrivacyDbContext.SchemaName)).Options);
}
