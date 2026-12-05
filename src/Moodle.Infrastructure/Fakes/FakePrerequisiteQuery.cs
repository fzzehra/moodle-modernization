using Moodle.Application.Abstractions;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;

namespace Moodle.Infrastructure.Fakes;

/// <summary>
/// Sahte gerçekleme: örnek veri setindeki (SENG101=1, SENG201=2, CENG301=3) zincire göre sabit ön şart ve
/// tamamlama verisi. Sinem/Fatma Zehra gerçek ADV'yi (WBS-4) bağlayınca bu sınıf ve DI kaydı kaldırılır.
/// Sözleşme: docs/ADV-Ortak-Sozlesmeler-v3.md §5.1 (Sinem).
/// </summary>
public sealed class FakePrerequisiteQuery : IPrerequisiteQuery
{
    private static readonly IReadOnlyList<PrerequisiteRuleInfo> Rules =
    [
        new PrerequisiteRuleInfo(1, CourseId: 2, RequiredCourseId: 1, PrerequisiteKind.Hard, null, Version: 1), // SENG201 <- SENG101
        new PrerequisiteRuleInfo(2, CourseId: 3, RequiredCourseId: 2, PrerequisiteKind.Hard, null, Version: 1), // CENG301 <- SENG201
        new PrerequisiteRuleInfo(3, CourseId: 3, RequiredCourseId: 1, PrerequisiteKind.Soft, null, Version: 1), // CENG301 <- SENG101 (önerilir)
    ];

    // ogrenci1 (kullanıcı kimliği 6, bkz. SeedDataset.UserId): SENG101'i tamamladı. Diğer örnek öğrenciler
    // henüz hiçbir dersi tamamlamadı.
    private static readonly IReadOnlyDictionary<int, IReadOnlyList<CompletedCourseInfo>> Completed =
        new Dictionary<int, IReadOnlyList<CompletedCourseInfo>>
        {
            [6] = [new CompletedCourseInfo(6, 1, DateTimeOffset.UtcNow.AddMonths(-6), CompletionSource.Manual)],
        };

    public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(int courseId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PrerequisiteRuleInfo>>(Rules.Where(r => r.CourseId == courseId).ToList());

    public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PrerequisiteRuleInfo>>(Rules.Where(r => courseIds.Contains(r.CourseId)).ToList());

    public Task<IReadOnlyList<CompletedCourseInfo>> ListCompletedCoursesAsync(int studentUserId, CancellationToken ct = default)
    {
        RequireStudent(studentUserId);
        return Task.FromResult(Completed.TryGetValue(studentUserId, out var list) ? list : (IReadOnlyList<CompletedCourseInfo>)[]);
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
