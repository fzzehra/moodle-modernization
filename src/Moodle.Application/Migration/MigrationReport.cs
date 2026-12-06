using System.Text;
using System.Text.Json;

namespace Moodle.Application.DataMigration;

public enum MigrationStepStatus { Succeeded, Failed, SkippedDependency }

public sealed record MigrationStepReport(string Name, MigrationStepStatus Status, MigrationStepResult Result);

/// <summary>Koşu raporu: adım tablosu ve "kaybolan bilgi raporu". Markdown ve JSON olarak yazılır.</summary>
public sealed record MigrationReport(
    bool DryRun,
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    IReadOnlyList<MigrationStepReport> Steps)
{
    public bool Success => Steps.All(s => s.Status == MigrationStepStatus.Succeeded);

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions
    {
        WriteIndented = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    });

    public string ToMarkdown()
    {
        var sb = new StringBuilder();
        sb.AppendLine(DryRun ? "# Aktarım raporu (DENEME, hiçbir şey yazılmadı)" : "# Aktarım raporu");
        sb.AppendLine();
        sb.AppendLine($"Başlangıç: {StartedAt:u}, bitiş: {FinishedAt:u}, sonuç: {(Success ? "başarılı" : "BAŞARISIZ")}");
        sb.AppendLine();
        sb.AppendLine("| Adım | Durum | Moodle | Eklenen | Güncellenen | Atlanan | Hata |");
        sb.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var s in Steps)
            sb.AppendLine($"| {s.Name} | {s.Status} | {s.Result.SourceCount} | {s.Result.Inserted} | {s.Result.Updated} | {s.Result.Skipped} | {s.Result.Errors.Count} |");

        sb.AppendLine().AppendLine("## Kaybolan bilgi");
        var lost = Steps.Where(s => s.Result.LostInfo.Count > 0).ToList();
        if (lost.Count == 0) sb.AppendLine("Yok.");
        foreach (var s in lost)
        {
            sb.AppendLine($"- **{s.Name}**");
            foreach (var l in s.Result.LostInfo) sb.AppendLine($"  - {l}");
        }

        var failed = Steps.Where(s => s.Result.Errors.Count > 0).ToList();
        if (failed.Count > 0)
        {
            sb.AppendLine().AppendLine("## Hatalar");
            foreach (var s in failed)
            {
                sb.AppendLine($"- **{s.Name}**");
                foreach (var e in s.Result.Errors) sb.AppendLine($"  - {e}");
            }
        }
        return sb.ToString();
    }
}
