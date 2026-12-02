using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Security.Keys;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class KeysDbContextDesignFactory : IDesignTimeDbContextFactory<KeysDbContext>
{
    public KeysDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<KeysDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", KeysDbContext.SchemaName)).Options);
}
