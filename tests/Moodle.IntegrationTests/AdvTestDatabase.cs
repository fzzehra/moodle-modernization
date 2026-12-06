using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moodle.Infrastructure.Advising;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): CRS'yi test veritabanına yönlendiren konaklarda ADV'yi de aynı veritabanına yönlendirir.
/// K1 kontenjan kapısı aynı veritabanını şart koşar; ADV bağlamı aksi halde ortam değişkeninden yapılandırılır (K6).
/// </summary>
internal static class AdvTestDatabase
{
    public static IServiceCollection UseAdvDatabase(this IServiceCollection services, string connectionString)
    {
        services.RemoveAll<AdvDbContext>();
        services.RemoveAll<DbContextOptions<AdvDbContext>>();
        services.RemoveAll<IDbContextOptionsConfiguration<AdvDbContext>>();
        return services.AddDbContext<AdvDbContext>(options => options.UseNpgsql(connectionString));
    }
}
