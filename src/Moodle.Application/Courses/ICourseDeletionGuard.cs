namespace Moodle.Application.Courses;

/// <summary>Protects a CRS course deletion or enqueue operation through its database transaction.</summary>
public interface ICourseDeletionGuard
{
    const string PrerequisiteConflict = "course_required_as_prerequisite";

    /// <summary>
    /// Runs the CRS operation after checking module constraints. The guard owns the CRS transaction;
    /// the callback uses the same scoped context and must not commit or roll it back.
    /// </summary>
    Task<T> RunAsync<T>(int courseId, Func<Task<T>> operation, CancellationToken ct);
}
