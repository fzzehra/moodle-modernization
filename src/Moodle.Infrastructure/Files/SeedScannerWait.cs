using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moodle.Application.Errors;

namespace Moodle.Infrastructure.Files;

/// <summary>
/// Örnek veri (SEED_SAMPLE_DATA) dosyaları virüs taramasından geçer; Docker'da ClamAV ilk açılışta imza
/// indirirken dakikalarca hazır olmayabilir. Bu ayar, FILE tohumlamasının tarayıcıyı ne kadar bekleyeceğini
/// belirler (<c>Seed:ScannerWaitSeconds</c>, varsayılan 60 sn). Süre dolarsa dosya tohumlaması uyarıyla atlanır,
/// uygulama çökmez; tohumlama tekrar çalıştırılabilir olduğundan sonraki açılışta dosyalar eklenir.
/// </summary>
public sealed class SeedScannerWait
{
    public TimeSpan MaxWait { get; init; } = TimeSpan.FromSeconds(60);
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(5);

    public static SeedScannerWait FromConfiguration(IConfiguration configuration)
    {
        var seconds = configuration.GetValue<int?>("Seed:ScannerWaitSeconds") ?? 60;
        return new() { MaxWait = TimeSpan.FromSeconds(Math.Max(0, seconds)) };
    }
}

/// <summary>Tohumlamada dosya eklemeyi, tarayıcı hazır olmadığı sürece (<c>scanner_unavailable</c>) sınırlı süre yeniden dener.</summary>
internal static class ScannerAwareSeed
{
    /// <returns>Dosya eklendiyse <c>true</c>; tarayıcı süre içinde hazır olmadıysa uyarı yazar ve <c>false</c> döner.</returns>
    public static async Task<bool> TryAddAsync(
        Func<Stream> content, Func<Stream, Task> add, SeedScannerWait wait, TimeProvider clock,
        ILogger logger, string seedName, CancellationToken ct)
    {
        var deadline = clock.GetUtcNow() + wait.MaxWait;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                // Akış her denemede yeniden üretilir: başarısız taramada önceki akış sonuna kadar okunmuş olur.
                await using var stream = content();
                await add(stream);
                return true;
            }
            catch (AppException ex) when (ex.Code == "scanner_unavailable")
            {
                if (clock.GetUtcNow() >= deadline)
                {
                    logger.LogWarning(
                        "Tohumlama atlandı ({Seed}): virüs tarayıcısı (ClamAV) {Seconds} sn içinde hazır olmadı. " +
                        "Uygulama açılmaya devam ediyor; ClamAV hazır olunca uygulamayı yeniden başlatırsanız örnek dosya eklenir.",
                        seedName, (int)wait.MaxWait.TotalSeconds);
                    return false;
                }
                logger.LogInformation("Tohumlama ({Seed}): virüs tarayıcısı hazır değil, {Delay} sn sonra yeniden denenecek (deneme {Attempt}).",
                    seedName, (int)wait.RetryDelay.TotalSeconds, attempt);
                await Task.Delay(wait.RetryDelay, clock, ct);
            }
        }
    }
}
