using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Moodle.Infrastructure.Events;

/// <summary>
/// YZ destekli (Claude Code). Olayları arka planda dağıtır, saatte bir eski olayları siler. Dinleyici kayıtlı değilse
/// veritabanına dokunmadan çıkar. Aralık: <c>Events:Dispatch:IntervalMilliseconds</c> (varsayılan 1000, en az 10).
/// </summary>
public sealed class DomainEventDispatchWorker(
    IServiceScopeFactory scopes, IConfiguration configuration, TimeProvider clock, ILogger<DomainEventDispatchWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = configuration.GetValue("Events:Dispatch:IntervalMilliseconds", 1000);
        if (interval < 10)
            throw new InvalidOperationException("Events:Dispatch:IntervalMilliseconds en az 10 olmalıdır.");

        await using (var scope = scopes.CreateAsyncScope())
            if (!scope.ServiceProvider.GetRequiredService<DomainEventDispatcher>().HasHandlers)
                return;

        var nextCleanup = clock.GetUtcNow();
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(interval), clock);
        while (await WaitAsync(timer, stoppingToken))
        {
            try
            {
                int attempted;
                do
                {
                    await using var scope = scopes.CreateAsyncScope();
                    attempted = await scope.ServiceProvider.GetRequiredService<DomainEventDispatcher>()
                        .DispatchAsync(ct: stoppingToken);
                } while (attempted > 0 && !stoppingToken.IsCancellationRequested);

                if (clock.GetUtcNow() >= nextCleanup)
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<DomainEventDispatcher>().CleanupAsync(stoppingToken);
                    nextCleanup = clock.GetUtcNow() + CleanupInterval;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ortak olaylar dağıtılamadı; sonraki turda yeniden denenecek.");
            }
        }
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try { return await timer.WaitForNextTickAsync(ct); }
        catch (OperationCanceledException) { return false; }
    }
}
