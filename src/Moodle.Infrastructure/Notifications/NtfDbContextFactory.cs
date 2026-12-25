using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Moodle.Infrastructure.Events;

namespace Moodle.Infrastructure.Notifications;

public sealed class NtfDbContextFactory : IDesignTimeDbContextFactory<NtfDbContext>
{
    public NtfDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<NtfDbContext>().UseNpgsql(EventsDatabaseConfiguration.ConnectionString).Options);
}
