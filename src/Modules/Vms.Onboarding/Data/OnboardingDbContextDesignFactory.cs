using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vms.Onboarding.Data;

/// <summary>Used only by the migration tool. It never connects.</summary>
public sealed class OnboardingDbContextDesignFactory : IDesignTimeDbContextFactory<OnboardingDbContext>
{
    public OnboardingDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<OnboardingDbContext>()
        .UseSqlServer("Server=design-time;Database=none", s => s.MigrationsHistoryTable("__Migrations", OnboardingDbContext.SchemaName)).Options);
}
