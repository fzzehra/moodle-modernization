using Moodle.Domain.Advising;

namespace Moodle.Application.Abstractions;

public sealed record PrerequisiteRuleInfo(
    int Id, int CourseId, int RequiredCourseId, PrerequisiteKind Kind, string? Note, long Version);

public sealed record CompletedCourseInfo(
    int StudentUserId, int CourseId, DateTimeOffset CompletedAt, CompletionSource Source);

public enum CompletionSource { Manual = 1, MoodleImport = 2 }

public enum PrerequisiteEvaluationStatus { Evaluated = 1, CourseNotFound = 2 }

/// <summary>Yalnızca doğrudan kurallar değerlendirilir; geçişli zinciri PLAN kendisi kurar.</summary>
public sealed record PrerequisiteEvaluation(
    int StudentUserId,
    int CourseId,
    PrerequisiteEvaluationStatus Status,
    IReadOnlyList<PrerequisiteRuleInfo> UnmetHard,
    IReadOnlyList<PrerequisiteRuleInfo> UnmetSoft)
{
    /// <summary>CourseNotFound durumunda her zaman false. Soft kısıtlar bunu etkilemez.</summary>
    public bool HardSatisfied => Status == PrerequisiteEvaluationStatus.Evaluated && UnmetHard.Count == 0;
}

/// <summary>
/// ADV (Sinem, bkz. docs/ADV-Ortak-Sozlesmeler-v3.md §5.1 — bu dosya o öneriyle birebir aynıdır): ön şartlar
/// ve tamamlanan dersler. Kullananlar: ADV servisleri ve PLAN (İrem). Salt okunurdur, yetki kontrolü yapmaz;
/// öğrenci kimliğini çağıran doğrulamış olmalıdır. Bir ön şart, (öğrenci, gerekli ders) için CompletedCourse
/// kaydı varsa sağlanmış sayılır. GRD'ye bağımlılık yoktur. Uygunluk kararı yalnızca EvaluateAsync ile
/// verilir; ListRulesAsync'in boş dönmesi uygunluk anlamına gelmez.
/// ADV henüz yazılmadığından (WBS-4) gerçek gerçekleme yoktur; bu arayüz
/// <see cref="Moodle.Infrastructure.Fakes.FakePrerequisiteQuery"/> ile karşılanır.
/// </summary>
public interface IPrerequisiteQuery
{
    Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(int courseId, CancellationToken ct = default);
    Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default);
    Task<IReadOnlyList<CompletedCourseInfo>> ListCompletedCoursesAsync(int studentUserId, CancellationToken ct = default);
    Task<PrerequisiteEvaluation> EvaluateAsync(int studentUserId, int courseId, CancellationToken ct = default);

    /// <summary>Her benzersiz ders için, bilinmeyenler dahil (CourseNotFound), bir sonuç döner.</summary>
    Task<IReadOnlyList<PrerequisiteEvaluation>> EvaluateAsync(
        int studentUserId, IReadOnlyCollection<int> courseIds, CancellationToken ct = default);
}
