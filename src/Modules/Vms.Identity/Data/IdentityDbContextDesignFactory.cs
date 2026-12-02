using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Identity.Data;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class IdentityDbContextDesignFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<IdentityDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", IdentityDbContext.SchemaName)).Options);
}
