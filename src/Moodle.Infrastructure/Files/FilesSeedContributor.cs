using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moodle.Application.Files;
using Moodle.Application.Seeding;

namespace Moodle.Infrastructure.Files;

/// <summary>
/// Örnek veriyi (<c>ortam/ornek-veri.feature</c>) FILE tablolarına yükler: <c>ogretmen1</c>'in özel
/// dosyalarına, performans ölçümü (k6, T-FILE-15) ve elle deneme için tek bir örnek dosya ekler.
/// Ders dosyaları (<c>component="course"</c>) burada eklenmez — o alanın politikası henüz kayıtlı
/// değil (Fatma Zehra'nın kapsamı). Tekrar çalıştırılabilir: dosya alanda varsa hiçbir şey yapılmaz, alandaki
/// diğer dosyalara dokunulmaz; böylece ne yinelenen kayıt ne de çöpte eski kopya birikir. Virüs tarayıcısı hazır değilse
/// <see cref="SeedScannerWait"/> kadar bekler; yine hazır değilse uyarı yazıp atlar, uygulamayı çökertmez.
/// </summary>
public sealed class FilesSeedContributor(IFileService files, SeedScannerWait? scannerWait = null,
    TimeProvider? clock = null, ILogger<FilesSeedContributor>? logger = null) : ISeedContributor
{
    public const string FileName = "performans-ornek.txt";

    public int Order => 30;
    public string Name => "FILE: örnek özel dosya";

    public async Task SeedAsync(SeedDataset data, CancellationToken ct = default)
    {
        var ownerId = data.UserId("ogretmen1");
        var area = new FileArea(ownerId, "user", "private", 0);
        var entries = await files.ListAsync(ownerId, area, ct: ct);
        if (entries.Any(entry => entry.Name == FileName)) return;

        var draft = await files.CreateDraftAsync(ownerId, ct);
        var added = await ScannerAwareSeed.TryAddAsync(GenerateContent,
            content => files.AddToDraftAsync(ownerId, draft.DraftId, FileName, content, overwrite: true, ct: ct),
            scannerWait ?? new SeedScannerWait(), clock ?? TimeProvider.System,
            (ILogger?)logger ?? NullLogger.Instance, Name, ct);
        if (!added) return;
        await files.CommitAsync(ownerId, draft.DraftId, area, replace: false, ct: ct);
    }

    /// <summary>
    /// Gerçek bir ders notu dosyasına benzer boyutta (~200 KB), deterministik metin üretir;
    /// k6 ile akış hâlinde indirmenin (NFR-01) anlamlı bir yükle ölçülebilmesi içindir.
    /// </summary>
    private static Stream GenerateContent()
    {
        const string line = "Bu, FILE modülünün performans ölçümü (T-FILE-15) için üretilen örnek ders notu satırıdır.\n";
        var builder = new StringBuilder();
        while (builder.Length < 200 * 1024) builder.Append(line);
        return new MemoryStream(Encoding.UTF8.GetBytes(builder.ToString()));
    }
}
