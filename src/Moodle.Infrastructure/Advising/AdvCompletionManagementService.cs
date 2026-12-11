using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Auth;
using Moodle.Infrastructure.Courses;
using Moodle.Infrastructure.Fakes;

namespace Moodle.Infrastructure.Advising;

public sealed partial class AdvCompletionManagementService(
    ICurrentUser user, IAccessPolicy access, AdvDbContext adv, CrsDbContext crs, AuthDbContext auth,
    TimeProvider clock, ILogger<AdvCompletionManagementService> logger) : ICompletionManagementService
{
    public async Task<IReadOnlyList<CompletedCourseInfo>> ListAsync(int courseId, CancellationToken ct = default)
    {
        await AuthorizeAsync(user, access, courseId, ct);
        await RequireAvailableCourseAsync(courseId, ct);
        return await adv.CompletedCourses.AsNoTracking().Where(row => row.CourseId == courseId)
            .OrderBy(row => row.StudentUserId)
            .Select(row => new CompletedCourseInfo(row.StudentUserId, row.CourseId, row.CompletedAt, row.Source))
            .ToListAsync(ct);
    }

    public async Task<CompletedCourseInfo> PutAsync(int courseId, int studentUserId, DateTimeOffset completedAt,
        CancellationToken ct = default)
    {
        // PostgreSQL timestamps have microsecond precision. Return the same value that is stored.
        var utc = completedAt.ToUniversalTime();
        utc = utc.AddTicks(-(utc.Ticks % 10));
        await WriteAsync(courseId, studentUserId, utc, ct);
        return new CompletedCourseInfo(studentUserId, courseId, utc, CompletionSource.Manual);
    }

    public Task DeleteAsync(int courseId, int studentUserId, CancellationToken ct = default) =>
        WriteAsync(courseId, studentUserId, null, ct);

    private async Task WriteAsync(int courseId, int studentUserId, DateTimeOffset? completedAt, CancellationToken ct)
    {
        var actorId = await AuthorizeAsync(user, access, courseId, ct);
        await using var transaction = await adv.Database.BeginTransactionAsync(ct);
        await AdvCourseLifecycleLock.AcquireForWriteAsync(adv, crs, [courseId], ct);
        await RequireAvailableCourseAsync(courseId, ct);

        var rows = adv.CompletedCourses.Where(row => row.CourseId == courseId && row.StudentUserId == studentUserId);
        var current = await rows.AsNoTracking().SingleOrDefaultAsync(ct);
        if (current?.Source == CompletionSource.MoodleImport)
            throw Imported();
        if (!await auth.Users.AnyAsync(target => studentUserId > 0 && target.Id == studentUserId && !target.Deleted, ct))
            throw AppException.NotFound("Target user not found.");

        var manual = rows.Where(row => row.Source == CompletionSource.Manual);
        string operation;
        if (completedAt is { } time)
        {
            if (current is null)
            {
                adv.CompletedCourses.Add(new CompletedCourse
                {
                    CourseId = courseId, StudentUserId = studentUserId, CompletedAt = time, Source = CompletionSource.Manual
                });
                await adv.SaveChangesAsync(ct);
                operation = "created";
            }
            else
            {
                if (await manual.ExecuteUpdateAsync(setters => setters.SetProperty(row => row.CompletedAt, time), ct) != 1)
                    throw Imported();
                operation = "updated";
            }
        }
        else
        {
            if (current is null)
                return;
            if (await manual.ExecuteDeleteAsync(ct) != 1)
                throw Imported();
            operation = "deleted";
        }

        await transaction.CommitAsync(ct);
        CompletionChanged(logger, operation, actorId, clock.GetUtcNow(), courseId, studentUserId);
    }

    internal static async Task<int> AuthorizeAsync(ICurrentUser user, IAccessPolicy access, int courseId,
        CancellationToken ct, bool allowDevelopmentIdentity = false)
    {
        if (user is UnavailableIdentity || access is UnavailableIdentity ||
            (!allowDevelopmentIdentity && (user is FakeCurrentUser || access is FakeAccessPolicy)))
            throw new AppException("auth_not_ready", "The real AUTH identity and permission services are not connected to the ADV API yet.", 503);
        if (!user.IsAuthenticated || user.UserId is not > 0)
            throw new AppException("not_authenticated", "You need to log in.", 401);
        var actorId = user.UserId.Value;
        if (!await access.HasCapabilityAsync(actorId, CapabilityRules.AdvCompletionManage, ContextRef.ForCourse(courseId), ct))
            throw new AppException("forbidden", "You do not have permission to do this.", 403);
        return actorId;
    }

    internal static AppException Imported() =>
        AppException.Conflict("adv_completion_imported", "A completion record imported from Moodle cannot be changed or deleted.");

    private async Task RequireAvailableCourseAsync(int courseId, CancellationToken ct)
    {
        if (!await AdvCourseLifecycleLock.IsCourseAvailableAsync(crs, courseId, ct))
            throw AppException.NotFound("Course not found.");
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "ADV completion {Operation} by user {ActorUserId} at {OccurredAt} for course {CourseId}, student {StudentUserId}")]
    private static partial void CompletionChanged(
        ILogger logger, string operation, int actorUserId, DateTimeOffset occurredAt, int courseId, int studentUserId);
}
