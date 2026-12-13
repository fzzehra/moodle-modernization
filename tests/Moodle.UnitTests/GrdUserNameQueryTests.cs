using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moodle.Infrastructure.Auth;
using Moodle.Infrastructure.Grading;

namespace Moodle.UnitTests;

public sealed class GrdUserNameQueryTests
{
    [Fact]
    public async Task GRD_FR_03_unreadable_name_source_returns_no_names_instead_of_failing()
    {
        // 1 numaralı kapıda sunucu yok: sorgu bağlantı hatası verir.
        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=none;Timeout=2").Options;
        await using var db = new AuthDbContext(options);
        var query = new GrdUserNameQuery(db, NullLogger<GrdUserNameQuery>.Instance);

        Assert.Empty(await query.GetDisplayNamesAsync([3, 4]));
    }
}
