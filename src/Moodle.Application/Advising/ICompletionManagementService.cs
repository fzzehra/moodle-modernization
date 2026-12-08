using Moodle.Application.Abstractions;

namespace Moodle.Application.Advising;

public interface ICompletionManagementService
{
    Task<IReadOnlyList<CompletedCourseInfo>> ListAsync(int courseId, CancellationToken ct = default);
    Task<CompletedCourseInfo> PutAsync(int courseId, int studentUserId, DateTimeOffset completedAt, CancellationToken ct = default);
    Task DeleteAsync(int courseId, int studentUserId, CancellationToken ct = default);
}
