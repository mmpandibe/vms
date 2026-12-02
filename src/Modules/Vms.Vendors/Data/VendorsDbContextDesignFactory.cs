using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Vendors.Data;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class VendorsDbContextDesignFactory : IDesignTimeDbContextFactory<VendorsDbContext>
{
    public VendorsDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<VendorsDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", VendorsDbContext.SchemaName)).Options);
}
