using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Assistant.Data;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class AssistantDbContextDesignFactory : IDesignTimeDbContextFactory<AssistantDbContext>
{
    public AssistantDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<AssistantDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", AssistantDbContext.SchemaName)).Options);
}
