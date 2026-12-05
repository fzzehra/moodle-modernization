using Moodle.Application.Abstractions;

namespace Moodle.Infrastructure.Fakes;

/// <summary>
/// Sahte gerçekleme: örnek veri setindeki üç ders (SENG101, SENG201, CENG301). Üretimde CRS'nin gerçek
/// <see cref="ICourseCatalogQuery"/>'si (<c>CrsService</c>) kullanılır; bu sınıf yalnızca birim testlerde
/// kullanılır (gerçek Postgres'e bağlanmadan <c>PlanRecommendationService</c>'i sınamak için).
/// </summary>
public sealed class FakeCourseCatalogQuery : ICourseCatalogQuery
{
    private static readonly IReadOnlyList<CourseInfo> Courses =
    [
        new CourseInfo(1, 1, "Programlamaya Giriş", "SENG101", true, null, null),
        new CourseInfo(2, 1, "Veri Yapıları", "SENG201", true, null, null),
        new CourseInfo(3, 2, "Veritabanı Sistemleri", "CENG301", true, null, null),
    ];

    public Task<IReadOnlyList<CourseInfo>> ListAllAsync(CancellationToken ct = default) =>
        Task.FromResult(Courses);
}
