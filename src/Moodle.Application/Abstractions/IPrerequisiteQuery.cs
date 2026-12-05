namespace Moodle.Application.Abstractions;

/// <summary>Bir ön şart kuralı (WBS-2 §3.3.1 "Ön şart kuralı"). <see cref="Kind"/>: <c>"hard"</c> veya <c>"soft"</c>.</summary>
public sealed record PrerequisiteRule(int CourseId, int RequiredCourseId, string Kind);

/// <summary>
/// ADV'nin ön şart ve ders-tamamlama verisini PLAN'a sunar (WBS-1 §5.2, §5.4; WBS-2 §3.3.1). ADV henüz
/// yazılmadığından (WBS-4 iş dağılımı: Sinem/Fatma Zehra) gerçek gerçekleme yoktur; bu arayüz
/// <c>Moodle.Infrastructure.Fakes.FakePrerequisiteQuery</c> ile karşılanır — CRS hazır olmadan önce
/// <see cref="IEnrolmentQuery"/>'nin <c>FakeEnrolmentQuery</c> ile karşılanmasıyla aynı desen. ADV'nin
/// gerçek servisi bağlandığında DI kaydı ona yönlendirilecektir, bu arayüzün kendisi değişmeyecektir
/// (tüketiciler zaten arayüze bağlıdır, uygulamaya değil).
/// </summary>
public interface IPrerequisiteQuery
{
    /// <summary>Bir dersin zorunlu/yumuşak ön şart kuralları.</summary>
    Task<IReadOnlyList<PrerequisiteRule>> ListForCourseAsync(int courseId, CancellationToken ct = default);

    /// <summary>Öğrencinin tamamladığı derslerin kimlikleri (Moodle <c>course_completions</c> karşılığı).</summary>
    Task<IReadOnlyList<int>> ListCompletedCourseIdsAsync(int studentId, CancellationToken ct = default);
}
