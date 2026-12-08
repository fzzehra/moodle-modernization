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
        var coursesById = courses.ToDictionary(c => c.Id);
        var completed = (await prerequisites.ListCompletedCoursesAsync(studentId, ct)).Select(c => c.CourseId).ToHashSet();

        var recommended = new List<PlannedCourse>();
        var softWarnings = new List<PlannedCourse>();
        var blocked = new List<PlannedCourse>();

        foreach (var course in courses)
        {
            if (completed.Contains(course.Id)) continue;
            // Varlık sızdırılmaz: gizli bir ders, öğrencinin kendi planında (danışman salt okunur görünümü
            // dahil) hiç görünmez — bu, ADV'nin öğretmen tarafı ön şart listesinde aynı ilkeyle (K9b,
            // docs/ADV-Ortak-Sozlesmeler-v3.md) satırı tamamen çıkarmasıyla aynı yaklaşımdır.
            if (!course.Visible) continue;

            // ADV'nin EvaluateAsync'i uygunluk kararını verir (docs/ADV-Ortak-Sozlesmeler-v3.md §5.1);
            // PLAN burada ön şart kurallarını kendisi yorumlamaz.
            var evaluation = await prerequisites.EvaluateAsync(studentId, course.Id, ct);
            if (!evaluation.HardSatisfied)
            {
                blocked.Add(new PlannedCourse(course.Id, course.ShortName, course.FullName, PlanStatus.Blocked,
                    evaluation.UnmetHard.Select(r => DescribeUnmet(
                        "Zorunlu ön şart sağlanmadı: ders #{0} tamamlanmamış.",
                        "Zorunlu ön şart sağlanmadı: erişiminiz olmayan bir ders tamamlanmamış.", r, coursesById)).ToList()));
                continue;
            }

            var capacityInfo = await capacity.GetAsync(course.Id, ct);
            if (capacityInfo?.IsFull == true)
            {
                blocked.Add(new PlannedCourse(course.Id, course.ShortName, course.FullName, PlanStatus.Full,
                    ["Kontenjan dolu."]));
                continue;
            }

            if (evaluation.UnmetSoft.Count > 0)
            {
                softWarnings.Add(new PlannedCourse(course.Id, course.ShortName, course.FullName, PlanStatus.SoftWarning,
                    evaluation.UnmetSoft.Select(r => DescribeUnmet(
                        "Önerilir: ders #{0} önce tamamlanmış olmalı.",
                        "Önerilir: erişiminiz olmayan bir ders önce tamamlanmış olmalı.", r, coursesById)).ToList()));
                continue;
            }

            recommended.Add(new PlannedCourse(course.Id, course.ShortName, course.FullName, PlanStatus.Recommended,
                ["Tüm zorunlu ön şartlar sağlandı."]));
        }

        return new PlanResult(recommended, softWarnings, blocked);
    }

    /// <summary>Gerekli ders öğrenciye görünürse kimliğiyle, görünmezse (gizli) kimlik vermeden anılır —
    /// zorunlu/yumuşak kısıt etkisi korunur, yalnızca erişilemeyen dersin kimliği sızdırılmaz (bkz. K9b,
    /// docs/ADV-Ortak-Sozlesmeler-v3.md: ADV'nin öğrenci tarafındaki aynı sızıntının maskeleme çözümü).</summary>
    private static string DescribeUnmet(
        string visibleTemplate, string maskedMessage, PrerequisiteRuleInfo rule, IReadOnlyDictionary<int, CourseInfo> coursesById) =>
        coursesById.TryGetValue(rule.RequiredCourseId, out var required) && required.Visible
            ? string.Format(visibleTemplate, rule.RequiredCourseId)
            : maskedMessage;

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
