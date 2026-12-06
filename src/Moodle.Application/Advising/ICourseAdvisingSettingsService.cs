namespace Moodle.Application.Advising;

/// <summary>Dersin ADV ayarları. Satır yoksa: sınırsız (<c>MaxActiveStudents = null</c>), onay gerekmez (K5), sürüm 0.</summary>
public sealed record CourseAdvisingSettings(int CourseId, int? MaxActiveStudents, bool RequiresAdvisorApproval, long Version);

/// <param name="Version">Okunan sürüm; ayar satırı henüz yoksa 0.</param>
public sealed record CourseAdvisingSettingsUpdate(int? MaxActiveStudents, bool RequiresAdvisorApproval, long Version);

/// <summary>
/// YZ destekli (Claude Code). ADV 1 (Sinem): ders bazlı kontenjan ve danışman onayı ayarı (K5; sözleşme §6
/// "Kontenjan / onay ayarı değiştirme"). Yetki kontrolü yapmaz: çağıran <c>adv.capacity.manage</c>'i ders bağlamında
/// doğrular. Bilinmeyen ya da silinmekte olan ders için 404.
/// </summary>
public interface ICourseAdvisingSettingsService
{
    Task<CourseAdvisingSettings> GetAsync(int courseId, CancellationToken ct = default);

    /// <summary>
    /// Kontrol sırası: 422 (sınır boş ya da ≥ 1, sürüm ≥ 0) → ADV kontenjan kilidi (K1) → kilit altında dersin varlığı
    /// yeniden doğrulanır (404) → 409 version_conflict → yazım ve commit. Sınır kontenjandan sayılan öğrenci sayısının altına
    /// inebilir; var olan kayıtlara dokunulmaz (K2), yalnızca yeni kayıtlar engellenir.
    /// </summary>
    Task<CourseAdvisingSettings> UpdateAsync(int courseId, CourseAdvisingSettingsUpdate update, CancellationToken ct = default);
}
