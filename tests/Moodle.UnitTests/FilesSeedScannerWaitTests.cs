using Microsoft.Extensions.Configuration;
using Moodle.Application.Errors;
using Moodle.Application.Files;
using Moodle.Application.Seeding;
using Moodle.Infrastructure.Files;

namespace Moodle.UnitTests;

/// <summary>
/// Örnek veri açıkken ClamAV henüz hazır değilse FILE tohumlaması uygulamayı çökertmemeli:
/// sınırlı süre yeniden denemeli, süre dolarsa dosyayı atlayıp devam etmeli.
/// </summary>
public sealed class FilesSeedScannerWaitTests
{
    private static readonly SeedScannerWait NoWait = new() { MaxWait = TimeSpan.Zero, RetryDelay = TimeSpan.Zero };
    private static readonly SeedScannerWait ShortRetry = new() { MaxWait = TimeSpan.FromMinutes(1), RetryDelay = TimeSpan.Zero };

    [Fact]
    public async Task Tarayici_hic_hazir_olmazsa_tohumlama_cokmez_ve_alan_degistirilmez()
    {
        var files = new ScannerStubFileService(failuresBeforeReady: int.MaxValue);

        await new FilesSeedContributor(files, NoWait).SeedAsync(SampleDataset.Create());

        Assert.Equal(1, files.AddAttempts);
        Assert.Equal(0, files.Commits);
    }

    [Fact]
    public async Task Tarayici_sonradan_hazir_olursa_yeniden_dener_ve_dosyayi_ekler()
    {
        var files = new ScannerStubFileService(failuresBeforeReady: 2);

        await new FilesSeedContributor(files, ShortRetry).SeedAsync(SampleDataset.Create());

        Assert.Equal(3, files.AddAttempts);
        Assert.Equal(1, files.Commits);
        Assert.False(files.LastReplace); // alandaki diğer dosyalar çöpe atılmamalı
        Assert.True(files.LastAddedBytes > 190 * 1024, "Yeniden denemede içerik akışı baştan üretilmeli");
    }

    [Fact]
    public async Task Ornek_dosya_varsa_taslak_acilmaz_ve_tarayici_beklenmez()
    {
        var files = new ScannerStubFileService(failuresBeforeReady: int.MaxValue)
        {
            Existing = [new FileMeta(1, FilesSeedContributor.FileName, "/", 1, "text/plain", "hash", 1, DateTimeOffset.UtcNow)],
        };

        await new FilesSeedContributor(files, ShortRetry).SeedAsync(SampleDataset.Create());

        Assert.Equal(0, files.Drafts);
        Assert.Equal(0, files.AddAttempts);
        Assert.Equal(0, files.Commits);
    }

    [Fact]
    public async Task Tarayici_disindaki_hatalar_yutulmaz()
    {
        var files = new ScannerStubFileService(failuresBeforeReady: 0) { OtherError = AppException.Validation("virus_detected", "x") };

        var ex = await Assert.ThrowsAsync<AppException>(() => new FilesSeedContributor(files, ShortRetry).SeedAsync(SampleDataset.Create()));
        Assert.Equal("virus_detected", ex.Code);
        Assert.Equal(1, files.AddAttempts);
    }

    [Fact]
    public void Bekleme_suresi_yapilandirmadan_okunur()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Seed:ScannerWaitSeconds"] = "5" }).Build();
        Assert.Equal(TimeSpan.FromSeconds(5), SeedScannerWait.FromConfiguration(config).MaxWait);

        var empty = new ConfigurationBuilder().Build();
        Assert.Equal(TimeSpan.FromSeconds(60), SeedScannerWait.FromConfiguration(empty).MaxWait);
    }

    /// <summary>Taramayı ilk <c>failuresBeforeReady</c> denemede ClamAvVirusScanner'ın hatasıyla reddeden sahte servis.</summary>
    private sealed class ScannerStubFileService(int failuresBeforeReady) : IFileService
    {
        public int AddAttempts { get; private set; }
        public int Commits { get; private set; }
        public long LastAddedBytes { get; private set; }
        public int Drafts { get; private set; }
        public bool? LastReplace { get; private set; }
        public IReadOnlyList<FileMeta> Existing { get; init; } = [];
        public AppException? OtherError { get; init; }

        public Task<DraftInfo> CreateDraftAsync(int userId, CancellationToken ct = default)
        {
            Drafts++;
            return Task.FromResult(new DraftInfo(1, DateTimeOffset.UtcNow.AddDays(1)));
        }

        public async Task<FileMeta> AddToDraftAsync(int userId, long draftId, string name, Stream content,
            string path = "/", bool overwrite = false, CancellationToken ct = default)
        {
            AddAttempts++;
            var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, ct); // gerçek servis gibi akışı taramadan önce sonuna kadar okur
            if (OtherError is not null) throw OtherError;
            if (AddAttempts <= failuresBeforeReady)
                throw new AppException("scanner_unavailable", "Virüs taraması tamamlanamadı; dosya kabul edilmedi.", 503);
            LastAddedBytes = buffer.Length;
            return new FileMeta(1, name, path, buffer.Length, "text/plain", "hash", userId, DateTimeOffset.UtcNow);
        }

        public Task<IReadOnlyList<FileMeta>> CommitAsync(int userId, long draftId, FileArea target, bool replace = true, CancellationToken ct = default)
        {
            Commits++;
            LastReplace = replace;
            return Task.FromResult<IReadOnlyList<FileMeta>>([]);
        }

        public Task<IReadOnlyList<FileMeta>> ListDraftAsync(int userId, long draftId, string path = "/", CancellationToken ct = default) => throw new NotSupportedException();
        public Task DeleteFromDraftAsync(int userId, long draftId, long fileId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<FileMeta>> ListAsync(int userId, FileArea area, string path = "/", CancellationToken ct = default) => Task.FromResult(Existing);
        public Task<FileMeta> GetMetaAsync(int userId, long fileId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<FileContent> OpenAsync(int userId, long fileId, bool download = false, CancellationToken ct = default) => throw new NotSupportedException();
        public Task DeleteAsync(int userId, long fileId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<(long UsedBytes, long LimitBytes)> GetQuotaAsync(int userId, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
