using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Feedback.Data;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class FeedbackDbContextDesignFactory : IDesignTimeDbContextFactory<FeedbackDbContext>
{
    public FeedbackDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<FeedbackDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", FeedbackDbContext.SchemaName)).Options);
}
