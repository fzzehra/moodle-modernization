using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moodle.Application.Events;
using Moodle.Infrastructure.Events;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): olay yayınlayan modüllerin test konaklarında olay tablolarını modülün test veritabanına
/// yönlendirir (yayın aynı veritabanını şart koşar). Tablolar için önce <see cref="MigrateAsync"/> çağrılır.
/// </summary>
internal static class EventsTestDatabase
{
    public static EventsDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<EventsDbContext>().UseNpgsql(connectionString).Options);

    public static async Task MigrateAsync(string connectionString)
    {
        await using var db = CreateContext(connectionString);
        await db.Database.MigrateAsync();
    }

    public static IServiceCollection UseEventsDatabase(this IServiceCollection services, string connectionString)
    {
        // NTF tabloları bu veritabanlarında yok; dinleyici isteyen test kendi dinleyicisini bu çağrıdan sonra kaydeder.
        services.RemoveAll<IDomainEventHandler>();
        services.RemoveAll<EventsDbContext>();
        services.RemoveAll<DbContextOptions<EventsDbContext>>();
        services.RemoveAll<IDbContextOptionsConfiguration<EventsDbContext>>();
        return services.AddDbContext<EventsDbContext>(options => options.UseNpgsql(connectionString));
    }
}
