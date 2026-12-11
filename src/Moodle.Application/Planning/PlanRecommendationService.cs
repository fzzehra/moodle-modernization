using System.Text.Json.Serialization;
using Moodle.Application.Abstractions;
using Moodle.Application.Auth;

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
    ICourseCatalogQuery catalog, IPrerequisiteQuery prerequisites, ICapacityQuery capacity, IAccessPolicy policy)
{
    /// <param name="studentId">Planı hesaplanan öğrenci (tamamlama/uygunluk bu kimlikle değerlendirilir).</param>
    /// <param name="callerId">İsteği yapan kişi — kendi planını görüntüleyen öğrenci ya da PLAN-FR-05'teki
    /// danışman/yönetici. Gizli ders görünürlüğü <paramref name="studentId"/>'ye değil **buna** göre
    /// değerlendirilir (ortak CRS deseni: <c>course.Visible || course.viewhidden</c>, bkz. CrsEndpoints.cs
    /// `/courses` listesi) — danışman kendi öğretmeni olduğu gizli bir dersi görebilmeli, öğrencinin kendisi
    /// göremese bile; bu yüzden çağıranın yetkisi esastır, planı hesaplanan öğrencinin değil.</param>
    public async Task<PlanResult> BuildPlanAsync(int studentId, int callerId, CancellationToken ct = default)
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
            // Varlık sızdırılmaz (K9b ile aynı ilke): gizli bir ders, çağıran onu göremiyorsa planda hiç
            // görünmez — tam omisyon, ADV'nin öğretmen tarafı ön şart listesindeki yaklaşımla aynı.
            if (!await IsVisibleToCallerAsync(course, callerId, ct)) continue;

            // ADV'nin EvaluateAsync'i uygunluk kararını verir (docs/ADV-Ortak-Sozlesmeler-v3.md §5.1);
            // PLAN burada ön şart kurallarını kendisi yorumlamaz.
            var evaluation = await prerequisites.EvaluateAsync(studentId, course.Id, ct);
            if (!evaluation.HardSatisfied)
            {
                var reasons = await DescribeUnmetGroupAsync(
                    "Required prerequisite not met: course #{0} is not completed.",
                    "Required prerequisite not met: a course you cannot access is not completed.",
                    evaluation.UnmetHard, coursesById, callerId, ct);
                blocked.Add(new PlannedCourse(course.Id, course.ShortName, course.FullName, PlanStatus.Blocked, reasons));
                continue;
            }

            var capacityInfo = await capacity.GetAsync(course.Id, ct);
            if (capacityInfo?.IsFull == true)
            {
                blocked.Add(new PlannedCourse(course.Id, course.ShortName, course.FullName, PlanStatus.Full,
                    ["Course full."]));
                continue;
            }

            if (evaluation.UnmetSoft.Count > 0)
            {
                var reasons = await DescribeUnmetGroupAsync(
                    "Recommended: course #{0} should be completed first.",
                    "Recommended: a course you cannot access should be completed first.",
                    evaluation.UnmetSoft, coursesById, callerId, ct);
                softWarnings.Add(new PlannedCourse(course.Id, course.ShortName, course.FullName, PlanStatus.SoftWarning, reasons));
                continue;
            }

            recommended.Add(new PlannedCourse(course.Id, course.ShortName, course.FullName, PlanStatus.Recommended,
                ["All required prerequisites are met."]));
        }

        return new PlanResult(recommended, softWarnings, blocked);
    }

    /// <summary>CRS'nin `/courses` listesindeki görünürlük süzgeciyle aynıdır (<c>CrsEndpoints.cs</c>):
    /// ders açıkça görünürse ya da çağıranın o derste <c>course.viewhidden</c> yetkisi varsa (site yöneticisi
    /// ya da o dersin öğretmeni) görünür sayılır.</summary>
    private async Task<bool> IsVisibleToCallerAsync(CourseInfo course, int callerId, CancellationToken ct) =>
        course.Visible || await policy.HasCapabilityAsync(callerId, "course.viewhidden", ContextRef.ForCourse(course.Id), ct);

    /// <summary>Görünür gerekli dersler kimlikleriyle, birer gerekçe satırı olarak anılır. Görünmeyenler
    /// (gizli ve çağıranın erişimi yok) **tek bir** ortak satırda toplanır — kaç tane olursa olsun, çünkü
    /// her biri için ayrı bir satır eklemek sayısını (gizli kural adedini) dolaylı olarak sızdırırdı; Sinem'in
    /// ADV'deki aynı ilkesiyle aynı (toplam sayı ayrıca bildirilmez, yalnız "var/yok" göstergesi). Zorunlu/
    /// yumuşak kısıt etkisi korunur, yalnızca erişilemeyen dersin kimliği ve adedi sızdırılmaz.</summary>
    private async Task<List<string>> DescribeUnmetGroupAsync(string visibleTemplate, string maskedMessage,
        IReadOnlyList<PrerequisiteRuleInfo> rules, IReadOnlyDictionary<int, CourseInfo> coursesById, int callerId, CancellationToken ct)
    {
        var reasons = new List<string>();
        var hasHidden = false;
        foreach (var rule in rules)
        {
            if (coursesById.TryGetValue(rule.RequiredCourseId, out var required) && await IsVisibleToCallerAsync(required, callerId, ct))
                reasons.Add(string.Format(visibleTemplate, rule.RequiredCourseId));
            else
                hasHidden = true;
        }
        if (hasHidden) reasons.Add(maskedMessage);
        return reasons;
    }

    /// <summary>
    /// ADV-FR-07: bir öğrenci <paramref name="rejectedCourseId"/>'e kaydı reddedildiğinde (zorunlu ön şart
    /// veya kontenjan) alternatif ders önerisi. Önerilen listedeki (PLAN'ın zaten hesapladığı) diğer
    /// derslerden, reddedilen dersle aynı ders kataloğunda olanlar döner — PLAN ile aynı kısıt sözlüğünü
    /// paylaşır (WBS-1 §5.4/§4.3.9 ADV-FR-07 notu), ayrı bir öneri mantığı icat etmez.
    /// </summary>
    public async Task<IReadOnlyList<PlannedCourse>> SuggestAlternativesAsync(
        int studentId, int callerId, int rejectedCourseId, CancellationToken ct = default)
    {
        var plan = await BuildPlanAsync(studentId, callerId, ct);
        return plan.Recommended.Where(c => c.CourseId != rejectedCourseId).ToList();
    }
}
