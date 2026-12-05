using Moodle.Application.Abstractions;

namespace Moodle.Infrastructure.Fakes;

/// <summary>
/// Sahte gerçekleme: örnek veri setindeki (SENG101=1, SENG201=2, CENG301=3) zincire göre sabit ön şart ve
/// tamamlama verisi. Sinem/Fatma Zehra gerçek ADV'yi (WBS-4) bağlayınca bu sınıf ve DI kaydı kaldırılır.
/// </summary>
public sealed class FakePrerequisiteQuery : IPrerequisiteQuery
{
    private static readonly IReadOnlyList<PrerequisiteRule> Rules =
    [
        new PrerequisiteRule(CourseId: 2, RequiredCourseId: 1, Kind: "hard"), // SENG201 <- SENG101
        new PrerequisiteRule(CourseId: 3, RequiredCourseId: 2, Kind: "hard"), // CENG301 <- SENG201
        new PrerequisiteRule(CourseId: 3, RequiredCourseId: 1, Kind: "soft"), // CENG301 <- SENG101 (önerilir)
    ];

    // ogrenci1 (kullanıcı kimliği 6, bkz. SeedDataset.UserId): SENG101'i tamamladı. Diğer örnek öğrenciler
    // henüz hiçbir dersi tamamlamadı.
    private static readonly IReadOnlyDictionary<int, IReadOnlyList<int>> Completed =
        new Dictionary<int, IReadOnlyList<int>> { [6] = [1] };

    public Task<IReadOnlyList<PrerequisiteRule>> ListForCourseAsync(int courseId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PrerequisiteRule>>(Rules.Where(r => r.CourseId == courseId).ToList());

    public Task<IReadOnlyList<int>> ListCompletedCourseIdsAsync(int studentId, CancellationToken ct = default) =>
        Task.FromResult(Completed.TryGetValue(studentId, out var ids) ? ids : (IReadOnlyList<int>)[]);
}
