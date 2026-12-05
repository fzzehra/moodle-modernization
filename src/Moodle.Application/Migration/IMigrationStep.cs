namespace Moodle.Application.DataMigration;

/// <summary>
/// Aktarım aracının tek adımı (WBS-4 §4). Her modül kendi adımlarını kendi klasörüne yazar
/// (ör. Infrastructure/Migration/Asg/). Kurallar:
/// 1) Moodle id'sine göre "varsa güncelle, yoksa ekle" yapılır; aynı veriyle ikinci koşuda Inserted = 0 olmalıdır.
/// 2) Eklenen/güncellenen her satır için <see cref="MigrationContext.IdMap"/>'e eşleme yazılır.
/// 3) <see cref="MigrationContext.DryRun"/> açıkken hiçbir şey yazılmaz; sayılar "yazılsaydı" olarak raporlanır.
/// 4) Kayıpsız aktarılamayan bilgi (hedefte karşılığı olmayan sütun vb.) LostInfo'ya yazılır.
/// </summary>
public interface IMigrationStep
{
    /// <summary>Benzersiz ad, "modül.varlık" biçiminde: "auth.users", "asg.submissions".</summary>
    string Name { get; }

    /// <summary>Bu adımdan önce başarıyla bitmesi gereken adımların adları.</summary>
    IReadOnlyList<string> DependsOn { get; }

    Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct);
}

/// <summary>Bir adımın sonucu. Errors boş değilse adım başarısız sayılır ve ona bağlı adımlar atlanır.</summary>
public sealed record MigrationStepResult(
    int SourceCount,
    int Inserted,
    int Updated,
    int Skipped,
    IReadOnlyList<string> LostInfo,
    IReadOnlyList<string> Errors)
{
    public static MigrationStepResult Empty { get; } = new(0, 0, 0, 0, [], []);

    public bool Failed => Errors.Count > 0;
}
