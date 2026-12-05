using System.Text.Json.Serialization;
using Moodle.Application.Abstractions;

namespace Moodle.Application.Planning;

/// <summary>Bir dersin PLAN-FR-01–03'e göre durumu.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PlanStatus
{
    /// <summary>Zorunlu ön şartlar sağlanmış, kontenjan müsait (PLAN-FR-01).</summary>
    Recommended,
    /// <summary>Zorunlu ön şartlar sağlanmış ama "olsa iyi olur" bir kısıt sağlanmamış (PLAN-FR-02).</summary>
    SoftWarning,
    /// <summary>Zorunlu ön şart sağlanmamış; önerilen listede asla yer almaz (PLAN-FR-01).</summary>
    Blocked,
    /// <summary>Zorunlu ön şartlar sağlanmış ama kontenjan dolu (PLAN-FR-03).</summary>
    Full,
}

/// <summary>Bir dersin plan çıktısındaki satırı; <see cref="Reasons"/> her zaman en az bir gerekçe içerir (PLAN-FR-04).</summary>
public sealed record PlannedCourse(int CourseId, string ShortName, string FullName, PlanStatus Status, IReadOnlyList<string> Reasons);

/// <summary>PLAN'ın tam çıktısı (WBS-1 §5.3): önerilen, yumuşak uyarılı ve engellenen (ön şart veya kontenjan) dersler.</summary>
public sealed record PlanResult(
    IReadOnlyList<PlannedCourse> Recommended,
    IReadOnlyList<PlannedCourse> SoftWarnings,
    IReadOnlyList<PlannedCourse> Blocked);

/// <summary>
/// PLAN-FR-01–04 (WBS-1 §5.5). PLAN kendi kısıt modelini tanımlamaz; ADV'nin ürettiği <c>hard</c>/<c>soft</c>
/// ön şart kurallarını (<see cref="IPrerequisiteQuery"/>, şimdilik sahte — ADV henüz WBS-4'te yazılıyor) ve
/// CRS'nin müfredatını (<see cref="ICourseCatalogQuery"/>, gerçek) tüketir (WBS-1 §5.4). Tasarım kararı:
/// öğrencinin zaten tamamladığı ders hiçbir listede görünmez — "bu ders önerilmeli mi" sorusu tamamlanmış bir
/// ders için anlamsızdır ve PLAN-FR-01/02/03'ün hiçbiri bunu açıkça ele almadığından en güvenli okuma budur.
/// </summary>
public sealed class PlanRecommendationService(
    ICourseCatalogQuery catalog, IPrerequisiteQuery prerequisites, ICapacityQuery capacity)
{
    public async Task<PlanResult> BuildPlanAsync(int studentId, CancellationToken ct = default)
    {
        var courses = await catalog.ListAllAsync(ct);
        var completed = (await prerequisites.ListCompletedCourseIdsAsync(studentId, ct)).ToHashSet();

        var recommended = new List<PlannedCourse>();
        var softWarnings = new List<PlannedCourse>();
        var blocked = new List<PlannedCourse>();

        foreach (var course in courses)
        {
            if (completed.Contains(course.Id)) continue;

            var rules = await prerequisites.ListForCourseAsync(course.Id, ct);
            var unmetHard = rules.Where(r => r.Kind == "hard" && !completed.Contains(r.RequiredCourseId)).ToList();
            if (unmetHard.Count > 0)
            {
                blocked.Add(new PlannedCourse(course.Id, course.ShortName, course.FullName, PlanStatus.Blocked,
                    unmetHard.Select(r => $"Zorunlu ön şart sağlanmadı: ders #{r.RequiredCourseId} tamamlanmamış.").ToList()));
                continue;
            }

            if (await capacity.IsFullAsync(course.Id, ct))
            {
                blocked.Add(new PlannedCourse(course.Id, course.ShortName, course.FullName, PlanStatus.Full,
                    ["Kontenjan dolu."]));
                continue;
            }

            var unmetSoft = rules.Where(r => r.Kind == "soft" && !completed.Contains(r.RequiredCourseId)).ToList();
            if (unmetSoft.Count > 0)
            {
                softWarnings.Add(new PlannedCourse(course.Id, course.ShortName, course.FullName, PlanStatus.SoftWarning,
                    unmetSoft.Select(r => $"Önerilir: ders #{r.RequiredCourseId} önce tamamlanmış olmalı.").ToList()));
                continue;
            }

            recommended.Add(new PlannedCourse(course.Id, course.ShortName, course.FullName, PlanStatus.Recommended,
                rules.Count == 0 ? ["Ön şartı yok."] : ["Tüm zorunlu ön şartlar sağlandı."]));
        }

        return new PlanResult(recommended, softWarnings, blocked);
    }

    /// <summary>
    /// ADV-FR-07: bir öğrenci <paramref name="rejectedCourseId"/>'e kaydı reddedildiğinde (zorunlu ön şart
    /// veya kontenjan) alternatif ders önerisi. Önerilen listedeki (PLAN'ın zaten hesapladığı) diğer
    /// derslerden, reddedilen dersle aynı ders kataloğunda olanlar döner — PLAN ile aynı kısıt sözlüğünü
    /// paylaşır (WBS-1 §5.4/§4.3.9 ADV-FR-07 notu), ayrı bir öneri mantığı icat etmez.
    /// </summary>
    public async Task<IReadOnlyList<PlannedCourse>> SuggestAlternativesAsync(
        int studentId, int rejectedCourseId, CancellationToken ct = default)
    {
        var plan = await BuildPlanAsync(studentId, ct);
        return plan.Recommended.Where(c => c.CourseId != rejectedCourseId).ToList();
    }
}
