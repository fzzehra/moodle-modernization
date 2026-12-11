using Moodle.Application.Abstractions;
using Moodle.Application.Planning;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Fakes;

namespace Moodle.UnitTests;

/// <summary>
/// PLAN-FR-01–04, PLAN-NFR-01 (WBS-1 §5.5): PLAN-FR-05/NFR-01'in yetki tarafı <c>PlanAuthorization</c>'da
/// ayrıca test edilir (entegrasyon). Burada yalnızca saf öneri motoru: kendi kısıt modelini tanımlamaz,
/// ADV'nin (şimdilik sahte) hard/soft kurallarını ve CRS'nin müfredatını tüketir. Örnek veri setindeki
/// gerçek kimliklerle tutarlı: SENG101=1, SENG201=2 (SENG101 ister), CENG301=3 (SENG201 ister, SENG101 önerilir);
/// kullanıcı 6 (ogrenci1) SENG101'i tamamlamıştır, kullanıcı 7 (ogrenci2) hiçbir dersi tamamlamamıştır.
/// Çoğu testte çağıran (callerId) hedef öğrencinin kendisidir (kendi planını görüntülüyor); gizli ders
/// görünürlüğü testleri ayrıca danışman/yönetici gibi FARKLI bir çağıranı dener.
/// </summary>
public class PlanRecommendationServiceTests
{
    private static PlanRecommendationService Service() =>
        new(new FakeCourseCatalogQuery(), new FakePrerequisiteQuery(), new FakeCapacityQuery(), new StubAccessPolicy());

    // PLAN-FR-01: SENG101'i tamamlamış öğrenci için SENG201 önerilir (zorunlu ön şart sağlandı); CENG301
    // zorunlu ön şartı (SENG201) sağlanmadığı için önerilen listede ASLA yer almaz, engellenenler arasındadır.
    // Tamamlanmış olan SENG101'in kendisi hiçbir listede görünmez (PlanRecommendationService tasarım kararı).
    [Fact]
    public async Task Student_with_completed_prerequisite_gets_the_next_course_recommended_and_the_rest_blocked()
    {
        var plan = await Service().BuildPlanAsync(studentId: 6, callerId: 6);

        Assert.DoesNotContain(plan.Recommended, c => c.CourseId == 1); // SENG101: tamamlandı, listede yok
        Assert.DoesNotContain(plan.Blocked, c => c.CourseId == 1);
        Assert.DoesNotContain(plan.SoftWarnings, c => c.CourseId == 1);

        var recommended = Assert.Single(plan.Recommended);
        Assert.Equal(2, recommended.CourseId); // SENG201
        Assert.Equal(PlanStatus.Recommended, recommended.Status);
        Assert.NotEmpty(recommended.Reasons);

        var blocked = Assert.Single(plan.Blocked);
        Assert.Equal(3, blocked.CourseId); // CENG301
        Assert.Equal(PlanStatus.Blocked, blocked.Status);
        Assert.Contains(blocked.Reasons, r => r.Contains("Required prerequisite"));
    }

    // PLAN-FR-01: hiçbir ön şartı tamamlamamış öğrenci için yalnızca ön şartsız SENG101 önerilir;
    // SENG201 ve CENG301 ikisi de zorunlu ön şartı sağlanmadığı için engellenir.
    [Fact]
    public async Task Student_with_no_completed_courses_is_only_recommended_the_course_with_no_prerequisite()
    {
        var plan = await Service().BuildPlanAsync(studentId: 7, callerId: 7);

        var recommended = Assert.Single(plan.Recommended);
        Assert.Equal(1, recommended.CourseId); // SENG101
        Assert.Equal(2, plan.Blocked.Count);
        Assert.Contains(plan.Blocked, c => c.CourseId == 2);
        Assert.Contains(plan.Blocked, c => c.CourseId == 3);
        Assert.Empty(plan.SoftWarnings);
    }

    // PLAN-FR-02: zorunlu ön şartı sağlanan ama yumuşak kısıtı sağlanmayan ders listeden çıkarılmaz,
    // yalnızca uyarıyla işaretlenir. Motor saf bir fonksiyondur ve ListCompletedCourseIdsAsync'in
    // döndürdüğü kümeye güvenir; burada CENG301'in hard ön şartı (SENG201) sağlanmış ama soft'u
    // (SENG101) sağlanmamış bir öğrenci kurgulanıyor (örnek veride SENG201 SENG101'i gerektirdiğinden
    // bu kombinasyon gerçek akışta oluşmaz, ama motorun soft-uyarı dalını izole test etmek için yeterli).
    [Fact]
    public async Task Unmet_soft_constraint_keeps_the_course_listed_but_flags_it_as_a_warning()
    {
        var service = new PlanRecommendationService(
            new FakeCourseCatalogQuery(), new CompletedOnly(completedCourseIds: [2]), new FakeCapacityQuery(), new StubAccessPolicy());

        var plan = await service.BuildPlanAsync(studentId: 999, callerId: 999);

        var warned = Assert.Single(plan.SoftWarnings);
        Assert.Equal(3, warned.CourseId); // CENG301: hard (SENG201) sağlandı, soft (SENG101) sağlanmadı
        Assert.Equal(PlanStatus.SoftWarning, warned.Status);
        Assert.NotEmpty(warned.Reasons);
        Assert.DoesNotContain(plan.Blocked, c => c.CourseId == 3);
    }

    // PLAN-FR-03: zorunlu ön şartı sağlanan ama kontenjanı dolu bir ders "dolu" olarak işaretlenir,
    // önerilen listeye girmez.
    [Fact]
    public async Task Full_course_is_flagged_full_instead_of_recommended()
    {
        var service = new PlanRecommendationService(
            new FakeCourseCatalogQuery(), new FakePrerequisiteQuery(), new AlwaysFullCapacity(), new StubAccessPolicy());

        var plan = await service.BuildPlanAsync(studentId: 6, callerId: 6); // SENG101 tamamlandı -> SENG201 adayı

        // Her ders "dolu" sayıldığından: SENG201 (hard sağlandı, kapasite dolu) -> Full;
        // CENG301 zaten hard ön şartı (SENG201) sağlanmadığından kapasiteye bakılmadan Blocked kalır.
        var full = Assert.Single(plan.Blocked, c => c.CourseId == 2);
        Assert.Equal(PlanStatus.Full, full.Status);
        Assert.Contains(plan.Blocked, c => c.CourseId == 3 && c.Status == PlanStatus.Blocked);
        Assert.Empty(plan.Recommended);
    }

    // ADV-FR-07: reddedilen bir ders için alternatif öneri, PLAN'ın kendi önerilen listesinden gelir
    // (ayrı bir öneri mantığı icat edilmez) ve reddedilen dersin kendisini içermez.
    [Fact]
    public async Task SuggestAlternatives_returns_recommended_courses_other_than_the_rejected_one()
    {
        var alternatives = await Service().SuggestAlternativesAsync(studentId: 6, callerId: 6, rejectedCourseId: 2);
        Assert.DoesNotContain(alternatives, c => c.CourseId == 2);
    }

    // Varlık sızdırılmaz (K9b ile aynı ilke): gizli bir ders, çağıranın onu göremediği durumda hiçbir
    // listede (önerilen/uyarılı/engellenen) görünmez — tamamlanmamış olsa, hatta öğrencinin kendisi
    // çağıran olsa bile. SENG201 (id 2) burada gizlendi; normalde öğrenci 6 için (SENG101 tamamlandı)
    // önerilirdi. Görünürlük ÇAĞIRANA göre değerlendirilir, hedef öğrenciye göre değil (bkz. bir sonraki test).
    [Fact]
    public async Task Hidden_course_never_appears_for_a_caller_without_viewhidden_access()
    {
        var service = new PlanRecommendationService(
            new HiddenCourseCatalog(hiddenCourseId: 2), new FakePrerequisiteQuery(), new FakeCapacityQuery(), new StubAccessPolicy());

        var plan = await service.BuildPlanAsync(studentId: 6, callerId: 6); // öğrenci kendi planını görüyor

        Assert.DoesNotContain(plan.Recommended, c => c.CourseId == 2);
        Assert.DoesNotContain(plan.Blocked, c => c.CourseId == 2);
        Assert.DoesNotContain(plan.SoftWarnings, c => c.CourseId == 2);
    }

    // Sinem'in düzeltmesi: gizli ders görünürlüğü PLANI GÖREN KİŞİYE göredir, hedef öğrenciye göre değil.
    // Danışman/yönetici çağıranı, o dersin öğretmeniyse (course.viewhidden) gizli dersi görebilmeli —
    // öğrencinin kendisi aynı dersi göremese bile. Burada öğrenci 6'nın planına bakan danışman (callerId 50),
    // gizlenen SENG201 (id 2) için viewhidden yetkisine sahip.
    [Fact]
    public async Task Hidden_course_appears_for_a_caller_with_viewhidden_access()
    {
        var service = new PlanRecommendationService(
            new HiddenCourseCatalog(hiddenCourseId: 2), new FakePrerequisiteQuery(), new FakeCapacityQuery(),
            new StubAccessPolicy(canViewHiddenCourseIds: [2]));

        var plan = await service.BuildPlanAsync(studentId: 6, callerId: 50); // danışman görünümü

        Assert.Contains(plan.Recommended, c => c.CourseId == 2); // artık görünür ve önerilir
    }

    // Varlık sızdırılmaz: hedef ders (CENG301) çağırana görünür olsa da, onun gerektirdiği gizli bir ders
    // (SENG201) engellenme nedeninde kimliğiyle anılmaz — çağıranın o derse erişimi yoksa. Zorunlu kısıt
    // etkisi (Blocked durumu) korunur, yalnızca erişilemeyen dersin kimliği maskelenir.
    [Fact]
    public async Task Hidden_required_course_is_masked_for_a_caller_without_access_but_still_blocks()
    {
        var service = new PlanRecommendationService(
            new HiddenCourseCatalog(hiddenCourseId: 2), new FakePrerequisiteQuery(), new FakeCapacityQuery(), new StubAccessPolicy());

        var plan = await service.BuildPlanAsync(studentId: 7, callerId: 7); // hiçbir dersi tamamlamamış

        var blocked = Assert.Single(plan.Blocked, c => c.CourseId == 3); // CENG301: SENG201 (gizli) ister
        Assert.Equal(PlanStatus.Blocked, blocked.Status);
        Assert.DoesNotContain(blocked.Reasons, r => r.Contains("#2"));
        Assert.Contains(blocked.Reasons, r => r.Contains("you cannot access"));
    }

    // Aynı senaryo ama çağıranın (danışman) gizli SENG201'e course.viewhidden yetkisi var: artık maskelenmez,
    // kimliğiyle anılır — engelleme etkisi (Blocked) değişmeden.
    [Fact]
    public async Task Hidden_required_course_is_shown_by_id_for_a_caller_with_access()
    {
        var service = new PlanRecommendationService(
            new HiddenCourseCatalog(hiddenCourseId: 2), new FakePrerequisiteQuery(), new FakeCapacityQuery(),
            new StubAccessPolicy(canViewHiddenCourseIds: [2]));

        var plan = await service.BuildPlanAsync(studentId: 7, callerId: 50); // danışman görünümü

        var blocked = Assert.Single(plan.Blocked, c => c.CourseId == 3);
        Assert.Equal(PlanStatus.Blocked, blocked.Status);
        Assert.Contains(blocked.Reasons, r => r.Contains("#2"));
    }

    // Varlık sızdırılmaz: birden fazla gizli gerekli ders olsa bile TEK bir ortak satır eklenir — aksi
    // halde "erişiminiz olmayan..." satır sayısı gizli ön koşul adedini dolaylı sızdırırdı (Sinem'in ADV
    // tarafındaki toplam sayıyı ayrıca bildirmeme kararıyla aynı ilke).
    [Fact]
    public async Task Multiple_hidden_required_courses_collapse_into_a_single_masked_reason()
    {
        var service = new PlanRecommendationService(
            new HiddenCourseCatalog(hiddenCourseIds: [2, 3]), new TwoHardPrerequisites(target: 1, required: [2, 3]),
            new FakeCapacityQuery(), new StubAccessPolicy());

        var plan = await service.BuildPlanAsync(studentId: 999, callerId: 999);

        var blocked = Assert.Single(plan.Blocked, c => c.CourseId == 1);
        Assert.Single(blocked.Reasons, r => r.Contains("you cannot access")); // 2 gizli kural, 1 satır
    }

    /// <summary>FakeCourseCatalogQuery'nin aynısı, verilen dersler dışında — bunlar gizlenir (Visible=false).</summary>
    private sealed class HiddenCourseCatalog(params int[] hiddenCourseIds) : ICourseCatalogQuery
    {
        private readonly HashSet<int> _hidden = hiddenCourseIds.ToHashSet();

        public HiddenCourseCatalog(int hiddenCourseId) : this([hiddenCourseId]) { }

        public async Task<IReadOnlyList<CourseInfo>> ListAllAsync(CancellationToken ct = default) =>
            (await new FakeCourseCatalogQuery().ListAllAsync(ct))
                .Select(c => _hidden.Contains(c.Id) ? c with { Visible = false } : c)
                .ToList();
    }

    /// <summary>Tek bir hedef ders için sabit, birden çok zorunlu ön şart kuralı (gerçek fixture'da yok,
    /// yalnızca çoklu-gizli-kural senaryosunu izole test etmek için).</summary>
    private sealed class TwoHardPrerequisites(int target, IReadOnlyList<int> required) : IPrerequisiteQuery
    {
        public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(int courseId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PrerequisiteRuleInfo>>(courseId == target
                ? required.Select((id, i) => new PrerequisiteRuleInfo(i + 1, target, id, PrerequisiteKind.Hard, null, 1)).ToList()
                : []);

        public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PrerequisiteRuleInfo>>([]);

        public Task<IReadOnlyList<CompletedCourseInfo>> ListCompletedCoursesAsync(int studentUserId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CompletedCourseInfo>>([]);

        public async Task<PrerequisiteEvaluation> EvaluateAsync(int studentUserId, int courseId, CancellationToken ct = default)
        {
            var rules = await ListRulesAsync(courseId, ct);
            return new PrerequisiteEvaluation(studentUserId, courseId, PrerequisiteEvaluationStatus.Evaluated, rules, []);
        }

        public async Task<IReadOnlyList<PrerequisiteEvaluation>> EvaluateAsync(
            int studentUserId, IReadOnlyCollection<int> courseIds, CancellationToken ct = default)
        {
            var results = new List<PrerequisiteEvaluation>();
            foreach (var courseId in courseIds.Distinct())
                results.Add(await EvaluateAsync(studentUserId, courseId, ct));
            return results;
        }
    }

    /// <summary>Yalnızca listelenen ders kimlikleri için <c>course.viewhidden</c> döner; çağıran kimliğinden
    /// bağımsızdır (testte "bu dersin öğretmeni/yöneticisi olan biri" senaryosunu temsil etmek yeterli).</summary>
    private sealed class StubAccessPolicy(params int[] canViewHiddenCourseIds) : IAccessPolicy
    {
        private readonly HashSet<int> _canViewHidden = canViewHiddenCourseIds.ToHashSet();

        public Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default) =>
            Task.FromResult(capability == "course.viewhidden" && _canViewHidden.Contains(context.InstanceId));
    }

    /// <summary>Kurallar gerçek FakePrerequisiteQuery'den, tamamlama kümesi ise test senaryosundan gelir.</summary>
    private sealed class CompletedOnly(IReadOnlyList<int> completedCourseIds) : IPrerequisiteQuery
    {
        private readonly FakePrerequisiteQuery _rules = new();

        public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(int courseId, CancellationToken ct = default) =>
            _rules.ListRulesAsync(courseId, ct);

        public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default) =>
            _rules.ListRulesAsync(courseIds, ct);

        public Task<IReadOnlyList<CompletedCourseInfo>> ListCompletedCoursesAsync(int studentUserId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CompletedCourseInfo>>(
                completedCourseIds.Select(id => new CompletedCourseInfo(studentUserId, id, DateTimeOffset.UtcNow, CompletionSource.Manual)).ToList());

        public async Task<PrerequisiteEvaluation> EvaluateAsync(int studentUserId, int courseId, CancellationToken ct = default)
        {
            var completed = completedCourseIds.ToHashSet();
            var rules = await ListRulesAsync(courseId, ct);
            var unmetHard = rules.Where(r => r.Kind == PrerequisiteKind.Hard && !completed.Contains(r.RequiredCourseId)).ToList();
            var unmetSoft = rules.Where(r => r.Kind == PrerequisiteKind.Soft && !completed.Contains(r.RequiredCourseId)).ToList();
            return new PrerequisiteEvaluation(studentUserId, courseId, PrerequisiteEvaluationStatus.Evaluated, unmetHard, unmetSoft);
        }

        public async Task<IReadOnlyList<PrerequisiteEvaluation>> EvaluateAsync(
            int studentUserId, IReadOnlyCollection<int> courseIds, CancellationToken ct = default)
        {
            var results = new List<PrerequisiteEvaluation>();
            foreach (var courseId in courseIds.Distinct())
                results.Add(await EvaluateAsync(studentUserId, courseId, ct));
            return results;
        }
    }

    private sealed class AlwaysFullCapacity : ICapacityQuery
    {
        public Task<CourseCapacityInfo?> GetAsync(int courseId, CancellationToken ct = default) =>
            Task.FromResult<CourseCapacityInfo?>(new CourseCapacityInfo(courseId, MaxActiveStudents: 1, ActiveStudents: 1));

        public Task<IReadOnlyList<CourseCapacityInfo>> GetAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CourseCapacityInfo>>(
                courseIds.Distinct().Select(id => new CourseCapacityInfo(id, 1, 1)).ToList());
    }
}
