using Moodle.Application.Abstractions;

namespace Moodle.Infrastructure.Fakes;

/// <summary>
/// Sahte gerçekleme: örnek veride hiçbir dersin kontenjanı sınırlı değildir. ADV/CRS gerçek kontenjan
/// verisini sunana kadar. Sözleşme: docs/ADV-Ortak-Sozlesmeler-v3.md §5.2 (Sinem).
/// </summary>
public sealed class FakeCapacityQuery : ICapacityQuery
{
    public Task<CourseCapacityInfo?> GetAsync(int courseId, CancellationToken ct = default) =>
        Task.FromResult<CourseCapacityInfo?>(new CourseCapacityInfo(courseId, MaxActiveStudents: null, ActiveStudents: 0));

    public Task<IReadOnlyList<CourseCapacityInfo>> GetAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CourseCapacityInfo>>(
            courseIds.Distinct().Select(id => new CourseCapacityInfo(id, null, 0)).ToList());
}
