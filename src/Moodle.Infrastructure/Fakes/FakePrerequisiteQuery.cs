using Moodle.Application.Abstractions;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;

namespace Moodle.Infrastructure.Fakes;

/// <summary>
/// Sahte gerçekleme: örnek veri setindeki (SENG101=1, SENG201=2, CENG301=3) zincire göre sabit ön şart ve
/// tamamlama verisi. Sinem/Fatma Zehra gerçek ADV'yi (WBS-4) bağlayınca bu sınıf ve DI kaydı kaldırılır.
/// Sözleşme: docs/ADV-Ortak-Sozlesmeler-v3.md §5.1 (Sinem).
/// </summary>
public sealed class FakePrerequisiteQuery(FakePrerequisiteState rules, FakeAdvisingState? state = null) : IPrerequisiteQuery
{
    /// <summary>Kendi başlangıç verisiyle (SENG101 → SENG201 → CENG301 zinciri) bağımsız örnek.</summary>
    public FakePrerequisiteQuery() : this(new FakePrerequisiteState()) { }

    /// <summary>Kendi kural verisiyle, tamamlamaları paylaşılan sahte ADV durumundan okuyan örnek (tamamlama yönetimi sahtesi).</summary>
    public FakePrerequisiteQuery(FakeAdvisingState state) : this(new FakePrerequisiteState(), state) { }

    // Kurallar ön koşul yönetimi sahtesiyle paylaşılır (FakePrerequisiteState); başlangıç verisi aynı zincirdir.
    private IReadOnlyList<PrerequisiteRuleInfo> Rules => rules.Snapshot();

    private readonly FakeAdvisingState _state = state ?? new();

    public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(int courseId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PrerequisiteRuleInfo>>(Rules.Where(r => r.CourseId == courseId).ToList());

    public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PrerequisiteRuleInfo>>(Rules.Where(r => courseIds.Contains(r.CourseId)).ToList());

    public Task<IReadOnlyList<CompletedCourseInfo>> ListCompletedCoursesAsync(int studentUserId, CancellationToken ct = default)
    {
        RequireStudent(studentUserId);
        lock (_state.EnrolmentGate)
            return Task.FromResult<IReadOnlyList<CompletedCourseInfo>>(_state.Completions.Values
                .Where(row => row.StudentUserId == studentUserId).OrderBy(row => row.CourseId).ToArray());
    }

    // Sözleşme §5.1: studentUserId ≤ 0 ise AppException.Validation("invalid_user", ...). EvaluateAsync de buradan geçer.
    private static void RequireStudent(int studentUserId)
    {
        if (studentUserId <= 0)
            throw AppException.Validation("invalid_user", "Geçersiz kullanıcı.");
    }

    public async Task<PrerequisiteEvaluation> EvaluateAsync(int studentUserId, int courseId, CancellationToken ct = default)
    {
        var completedIds = (await ListCompletedCoursesAsync(studentUserId, ct)).Select(c => c.CourseId).ToHashSet();
        var rules = await ListRulesAsync(courseId, ct);
        var unmetHard = rules.Where(r => r.Kind == PrerequisiteKind.Hard && !completedIds.Contains(r.RequiredCourseId)).ToList();
        var unmetSoft = rules.Where(r => r.Kind == PrerequisiteKind.Soft && !completedIds.Contains(r.RequiredCourseId)).ToList();
        return new PrerequisiteEvaluation(studentUserId, courseId, PrerequisiteEvaluationStatus.Evaluated, unmetHard, unmetSoft);
    }

    public async Task<IReadOnlyList<PrerequisiteEvaluation>> EvaluateAsync(
        int studentUserId, IReadOnlyCollection<int> courseIds, CancellationToken ct = default)
    {
        RequireStudent(studentUserId);
        var results = new List<PrerequisiteEvaluation>();
        foreach (var courseId in courseIds.Distinct())
            results.Add(await EvaluateAsync(studentUserId, courseId, ct));
        return results;
    }
}
