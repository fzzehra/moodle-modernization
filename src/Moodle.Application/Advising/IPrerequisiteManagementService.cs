using Moodle.Application.Abstractions;
using Moodle.Domain.Advising;

namespace Moodle.Application.Advising;

/// <summary>Yeni ön koşul kuralı: <c>courseId</c> yoldan gelir, bu ders <paramref name="RequiredCourseId"/>'yi gerektirir.</summary>
public sealed record PrerequisiteRuleCreate(int RequiredCourseId, PrerequisiteKind Kind, string? Note);

/// <summary>
/// Kuralın tam yeni hâli. Gerekli ders değiştirilebilir; kuralın ait olduğu ders (yoldaki <c>courseId</c>) değiştirilemez.
/// <paramref name="Version"/> okunan sürümdür.
/// </summary>
public sealed record PrerequisiteRuleUpdate(int RequiredCourseId, PrerequisiteKind Kind, string? Note, long Version);

/// <summary>
/// YZ destekli (Claude Code). ADV 1 (Sinem): ön koşul yönetimi (ADV-FR-01, 03). Ders A'nın B'yi gerektirmesi
/// <c>A → B</c> kenarıdır. Hard kural kayıt talebini engeller, Soft kural yalnızca uyarı üretir.
/// Yetki kontrolü yapmaz: çağıran yazımlar için <c>adv.prerequisite.manage</c>'i ders bağlamında doğrular.
/// <para>
/// Yazımlar sözleşme §6 (U-8) sırasını izler: ön koşul grafiği kilidi (ADVG) → ilgili derslerin K1 kilitleri
/// (artan kimlik) → yaşam döngüsü kilitleri (artan kimlik). Güncellemede eski ve yeni gerekli ders birlikte kilitlenir.
/// Dersin varlığı, kural, sürüm ve döngü kilitler alındıktan sonra yeniden okunur.
/// </para>
/// <para>
/// Hata kodları: 404 ders ya da kural yok (ya da ders silinmekte); 422 <c>validation_failed</c> (geçersiz tür, çok uzun
/// not, negatif sürüm, bilinmeyen ya da silinmekte olan gerekli ders); 422 <see cref="AdvErrorCodes.PrerequisiteSelf"/>;
/// 409 <c>version_conflict</c>, <see cref="AdvErrorCodes.PrerequisiteDuplicate"/>, <see cref="AdvErrorCodes.PrerequisiteCycle"/>.
/// Yollar ve <c>adv_prerequisite_*</c> kodları ekip onayı bekler (WBS-2 §3.3.2 yalnızca POST/GET tanımlar).
/// </para>
/// </summary>
public interface IPrerequisiteManagementService
{
    /// <summary>Dersin kendi kuralları (ders → gerekli ders), kimliğe göre artan. Ders yoksa ya da silinmekteyse 404.</summary>
    Task<IReadOnlyList<PrerequisiteRuleInfo>> ListAsync(int courseId, CancellationToken ct = default);

    /// <summary>
    /// Sıra: 422 girdi ve kendine ön koşul → kilitler → 404 ders → 422 gerekli ders → 409 tekrar → 409 döngü → yazım
    /// (sürüm 1).
    /// </summary>
    Task<PrerequisiteRuleInfo> CreateAsync(int courseId, PrerequisiteRuleCreate request, CancellationToken ct = default);

    /// <summary>
    /// Sıra: 422 girdi ve kendine ön koşul → kilitler → 404 ders → 404 kural → 409 sürüm → 422 gerekli ders → 409 tekrar →
    /// 409 döngü → yazım (sürüm + 1).
    /// </summary>
    Task<PrerequisiteRuleInfo> UpdateAsync(int courseId, int ruleId, PrerequisiteRuleUpdate request, CancellationToken ct = default);

    /// <summary>Sıra: 422 sürüm → kilitler → 404 ders → 404 kural → 409 sürüm → silme. Silme döngü oluşturamaz.</summary>
    Task DeleteAsync(int courseId, int ruleId, long version, CancellationToken ct = default);
}
