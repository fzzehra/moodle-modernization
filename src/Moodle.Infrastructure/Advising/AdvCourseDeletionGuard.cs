using Microsoft.EntityFrameworkCore;
using Moodle.Application.Courses;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.Advising;

public sealed class AdvCourseDeletionGuard(AdvDbContext adv, CrsDbContext crs) : ICourseDeletionGuard
{
    public async Task<T> RunAsync<T>(int courseId, Func<Task<T>> operation, CancellationToken ct)
    {
        if (courseId <= 0)
            throw new KeyNotFoundException("Course not found.");

        AdvStudentCapacityGate.EnsureSameDatabase(adv.Database.GetConnectionString(), crs.Database.GetConnectionString());
        // Dispose the CRS transaction (including rollback on failure) before releasing K1.
        await using var advTransaction = await adv.Database.BeginTransactionAsync(ct);
        await using var crsTransaction = await crs.Database.BeginTransactionAsync(ct);
        await AdvCourseLifecycleLock.AcquireForDeletionAsync(adv, crs, courseId, ct);
        if (!await crs.Courses.AnyAsync(course => course.Id == courseId, ct))
            throw new KeyNotFoundException("Course not found.");
        if (await adv.PrerequisiteRules.AnyAsync(
            rule => rule.RequiredCourseId == courseId && rule.CourseId != courseId, ct))
        {
            throw new CrsConflictException(ICourseDeletionGuard.PrerequisiteConflict,
                "The course cannot be deleted because it is a prerequisite of another course.");
        }

        var result = await operation();
        await crsTransaction.CommitAsync(ct);
        return result;
    }
}
