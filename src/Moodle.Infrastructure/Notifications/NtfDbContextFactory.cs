using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Moodle.Infrastructure.Notifications;

public sealed class NtfDbContextFactory : IDesignTimeDbContextFactory<NtfDbContext>
{
    public NtfDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<NtfDbContext>().UseNpgsql(NtfDatabaseConfiguration.ConnectionString).Options);
}
