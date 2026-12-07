using Microsoft.EntityFrameworkCore;
using Moodle.Application.Courses;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.Advising;

public sealed class AdvCourseDeletedExtension(AdvDbContext adv, CrsDbContext crs) : ICrsEventExtension
{
    public const string ExtensionId = "adv.course-deleted.v1";
    public string Id => ExtensionId;
    public int Order => 400;

    public async Task HandleAsync(CrsChangeEvent notification, CancellationToken ct = default)
    {
        if (notification.Kind != "course.deleted") return;
        if (notification.Version != 1 || notification.CourseId <= 0 || notification.Id <= 0)
            throw new InvalidOperationException("Unsupported CRS course deletion event.");

        var courseId = notification.CourseId;
        await using var transaction = await adv.Database.BeginTransactionAsync(ct);

        // Lock only known rows before K1. Never wait on newly discovered request rows while holding K1.
        var requestIds = await adv.Database.SqlQuery<int>($"""
            SELECT "Id" AS "Value" FROM adv_enrolment_requests
            WHERE "CourseId" = {courseId} AND "CourseDeletedAt" IS NULL
            ORDER BY "Id" FOR UPDATE
            """).ToArrayAsync(ct);
        if (!await AdvCourseLifecycleLock.TryAcquireForCleanupAsync(adv, crs, courseId, ct))
            throw new InvalidOperationException($"ADV cleanup must be retried: K1 is busy for course {courseId}.");

        if (await adv.CourseDeletionReceipts.AnyAsync(receipt => receipt.EventId == notification.Id, ct))
            return;

        if (await adv.PrerequisiteRules.AnyAsync(rule =>
            rule.RequiredCourseId == courseId && rule.CourseId != courseId, ct))
        {
            throw new CrsConflictException(ICourseDeletionGuard.PrerequisiteConflict,
                $"ADV cleanup conflict: deleted course {courseId} is still a prerequisite.");
        }

        var unmarked = adv.EnrolmentRequests.Where(request => request.CourseId == courseId && request.CourseDeletedAt == null);
        if (await unmarked.AnyAsync(request => !requestIds.Contains(request.Id), ct))
            throw new InvalidOperationException($"ADV cleanup must be retried: requests changed while locking course {courseId}.");

        var deletedAt = notification.OccurredAt.ToUniversalTime();
        await unmarked.Where(request => requestIds.Contains(request.Id)).ExecuteUpdateAsync(update => update
            .SetProperty(request => request.CourseDeletedAt, deletedAt)
            .SetProperty(request => request.Status, request => request.Status == EnrolmentRequestStatus.Pending
                ? EnrolmentRequestStatus.CourseDeleted : request.Status)
            .SetProperty(request => request.Reason, request => request.Status == EnrolmentRequestStatus.Pending
                ? null : request.Reason)
            .SetProperty(request => request.Version, request => request.Version + 1), ct);

        await adv.PrerequisiteRules.Where(rule => rule.CourseId == courseId).ExecuteDeleteAsync(ct);
        await adv.CourseCapacities.Where(capacity => capacity.CourseId == courseId).ExecuteDeleteAsync(ct);
        await adv.CompletedCourses.Where(completion => completion.CourseId == courseId).ExecuteDeleteAsync(ct);
        await adv.Database.ExecuteSqlAsync($"""
            INSERT INTO adv_course_deletion_receipts ("EventId", "CourseId") VALUES ({notification.Id}, {courseId})
            """, ct);
        await transaction.CommitAsync(ct);
    }
}
