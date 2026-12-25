using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.Courses;
using Moodle.Application.Events;
using Moodle.Application.Notifications;
using Moodle.Infrastructure.Events;

namespace Moodle.Infrastructure.Notifications;

/// <summary>
/// YZ destekli (Claude Code). NTF modülünün tek kayıt noktası. Diğer modüller <c>Notifications</c> ad alanlarını kullanmaz;
/// yalnız <see cref="IDomainEventPublisher"/> ile olay yayınlar (docs/NTF-Ortak-Olay-Sozlesmesi.md §2, §8).
/// </summary>
public static class NotificationRegistration
{
    public static IServiceCollection AddNotifications(this IServiceCollection services)
    {
        // NTF, ortak olay tablolarıyla aynı veritabanını kullanır; ayrı bir bağlantı ayarı yoktur.
        services.AddDbContext<NtfDbContext>(EventsDatabaseConfiguration.Configure);
        services.AddScoped<NotificationComposer>();
        services.AddScoped<IDomainEventHandler, NotificationEventHandler>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddSingleton<INotificationSignal, NoSignal>();   // Api, SignalR gerçeklemesiyle değiştirir (AddNotificationApi).
        services.AddScoped<ICrsEventExtension, NtfCourseDeletedExtension>();
        services.AddHostedService<NotificationCleanupWorker>();
        return services;
    }

    /// <summary>Web sunucusu olmayan süreçler (aktarım aracı, testler) için.</summary>
    private sealed class NoSignal : INotificationSignal
    {
        public Task ChangedAsync(IReadOnlyCollection<int> userIds, CancellationToken ct = default) => Task.CompletedTask;
    }
}
