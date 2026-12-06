using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Moodle.Infrastructure.Advising;

public sealed class AdvDbContextFactory : IDesignTimeDbContextFactory<AdvDbContext>
{
    public AdvDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AdvDbContext>().UseNpgsql(AdvDatabaseConfiguration.ConnectionString).Options);
}
