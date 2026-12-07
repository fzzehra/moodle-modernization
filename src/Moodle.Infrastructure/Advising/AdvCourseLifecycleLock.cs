using Microsoft.EntityFrameworkCore;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// U-8 deletion and ADV writes share these transaction locks in the same PostgreSQL database.
/// The deletion lock belongs to the CRS transaction, so losing the ADV session does not release it.
/// Acquire before reading the prerequisite graph for deletion or validating course existence for writes.
/// </summary>
public static class AdvCourseLifecycleLock
{
    public const int Namespace = 0x55384C43; // U8LC; distinct from K1 (ADVC).

    public static async Task AcquireForDeletionAsync(
        AdvDbContext adv, CrsDbContext crs, int courseId, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(courseId);
        RequireTransaction(adv);
        RequireTransaction(crs);
        AdvStudentCapacityGate.EnsureSameDatabase(adv.Database.GetConnectionString(), crs.Database.GetConnectionString());

        // Only the ADV connection acquires K1. CRS retains its own fence until commit or rollback.
        await AdvCourseCapacityLock.AcquireAsync(adv, courseId, ct);
        await AcquireAsync(crs, courseId, ct);
    }

    public static async Task AcquireForWriteAsync(
        AdvDbContext adv, CrsDbContext crs, IReadOnlyCollection<int> courseIds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(courseIds);
        var ordered = courseIds.Distinct().Order().ToArray();
        if (ordered.Length == 0 || ordered[0] <= 0)
            throw new ArgumentException("At least one positive course ID is required.", nameof(courseIds));
        RequireTransaction(adv);
        AdvStudentCapacityGate.EnsureSameDatabase(adv.Database.GetConnectionString(), crs.Database.GetConnectionString());

        // Finish each lock tier before entering the next. Call once with the entire set.
        foreach (var id in ordered)
            await AdvCourseCapacityLock.AcquireAsync(adv, id, ct);
        foreach (var id in ordered)
            await AcquireAsync(adv, id, ct);
    }

    internal static async Task<bool> TryAcquireForCleanupAsync(
        AdvDbContext adv, CrsDbContext crs, int courseId, CancellationToken ct)
    {
        RequireTransaction(adv);
        AdvStudentCapacityGate.EnsureSameDatabase(adv.Database.GetConnectionString(), crs.Database.GetConnectionString());

        // An older writer can hold K1 before touching a request row. Retry without waiting on its K1.
        if (!await AdvCourseCapacityLock.TryAcquireAsync(adv, courseId, ct))
            return false;
        await AcquireAsync(adv, courseId, ct);
        return true;
    }

    /// <summary>
    /// Same criterion as the CRS enrolment command: the course row exists and no deletion job is pending or running.
    /// Call after <see cref="AcquireForWriteAsync"/>; the CRS read runs outside a transaction (READ COMMITTED), so it
    /// sees a deletion that committed while the writer waited for the lifecycle lock.
    /// </summary>
    internal static async Task<bool> IsCourseAvailableAsync(CrsDbContext crs, int courseId, CancellationToken ct) =>
        courseId > 0
        && await crs.Courses.AnyAsync(course => course.Id == courseId, ct)
        && !await crs.Database.SqlQuery<int>($"""
            SELECT 1 AS "Value" FROM crs_course_deletion_jobs
            WHERE "CourseId" = {courseId} AND "State" IN (1, 2)
            """).AnyAsync(ct);

    private static void RequireTransaction(DbContext db)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A course lifecycle lock requires an explicit database transaction.");
    }

    private static Task AcquireAsync(DbContext owner, int courseId, CancellationToken ct) =>
        owner.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Namespace}, {courseId})", ct);
}
