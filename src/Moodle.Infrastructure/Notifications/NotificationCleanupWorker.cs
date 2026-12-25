using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Moodle.Infrastructure.Notifications;

/// <summary>
/// YZ destekli (Claude Code). Saatte bir eski bildirimleri siler: okunanlar okunduktan 7 gün, tümü oluştuktan 30 gün sonra
/// (Moodle varsayılanları). İlk tur açılıştan bir saat sonradır; hatalı tur günlüğe yazılır, sonraki tur yine çalışır.
/// </summary>
public sealed class NotificationCleanupWorker(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<NotificationCleanupWorker> logger) : BackgroundService
{
    public static readonly TimeSpan ReadRetention = TimeSpan.FromDays(7);
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await CleanupAsync(scope.ServiceProvider.GetRequiredService<NtfDbContext>(), clock.GetUtcNow(), stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Eski bildirimler silinemedi; sonraki turda yeniden denenecek.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Uygulama kapanıyor.
        }
    }

    public static Task<int> CleanupAsync(NtfDbContext db, DateTimeOffset now, CancellationToken ct = default)
    {
        var (created, read) = (now - Retention, now - ReadRetention);
        return db.Notifications.Where(n => n.CreatedAt < created || n.ReadAt < read).ExecuteDeleteAsync(ct);
    }
}
