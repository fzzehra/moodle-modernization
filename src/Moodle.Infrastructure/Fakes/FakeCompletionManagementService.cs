using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Advising;

namespace Moodle.Infrastructure.Fakes;

public sealed class FakeCompletionManagementService(
    ICurrentUser user, IAccessPolicy access, FakeAdvisingState state) : ICompletionManagementService
{
    public async Task<IReadOnlyList<CompletedCourseInfo>> ListAsync(int courseId, CancellationToken ct = default)
    {
        await AdvCompletionManagementService.AuthorizeAsync(user, access, courseId, ct, allowDevelopmentIdentity: true);
        RequireCourse(courseId);
        lock (state.EnrolmentGate)
            return state.Completions.Values.Where(row => row.CourseId == courseId).OrderBy(row => row.StudentUserId).ToArray();
    }

    public async Task<CompletedCourseInfo> PutAsync(int courseId, int studentUserId, DateTimeOffset completedAt,
        CancellationToken ct = default)
    {
        await AdvCompletionManagementService.AuthorizeAsync(user, access, courseId, ct, allowDevelopmentIdentity: true);
        RequireCourse(courseId);
        lock (state.EnrolmentGate)
        {
            var key = RequireWritable(courseId, studentUserId);
            var utc = completedAt.ToUniversalTime();
            return state.Completions[key] = new(studentUserId, courseId, utc.AddTicks(-(utc.Ticks % 10)), CompletionSource.Manual);
        }
    }

    public async Task DeleteAsync(int courseId, int studentUserId, CancellationToken ct = default)
    {
        await AdvCompletionManagementService.AuthorizeAsync(user, access, courseId, ct, allowDevelopmentIdentity: true);
        RequireCourse(courseId);
        lock (state.EnrolmentGate)
            state.Completions.Remove(RequireWritable(courseId, studentUserId));
    }

    private void RequireCourse(int courseId)
    {
        if (courseId <= 0 || (state.KnownCourseIds is { } known && !known.Contains(courseId)))
            throw AppException.NotFound("Ders bulunamadı.");
    }

    private (int CourseId, int StudentUserId) RequireWritable(int courseId, int studentUserId)
    {
        var key = (courseId, studentUserId);
        if (state.Completions.TryGetValue(key, out var row) && row.Source == CompletionSource.MoodleImport)
            throw AdvCompletionManagementService.Imported();
        // Sample AUTH identities (SeedDataset.UserId).
        if (studentUserId is < 1 or > 15)
            throw AppException.NotFound("Hedef kullanıcı bulunamadı.");
        return key;
    }
}
