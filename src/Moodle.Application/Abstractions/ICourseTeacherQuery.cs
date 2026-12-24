namespace Moodle.Application.Abstractions;

public interface ICourseTeacherQuery
{
    Task<IReadOnlyList<int>> ListActiveTeacherIdsAsync(int courseId, CancellationToken ct = default);
}
