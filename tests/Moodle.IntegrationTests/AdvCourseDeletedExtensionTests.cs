using Microsoft.EntityFrameworkCore;
using Moodle.Application.Courses;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.Courses;
using Npgsql;

namespace Moodle.IntegrationTests;

public sealed class AdvCourseDeletedExtensionTests : IAsyncLifetime
{
    private readonly CrsPostgresFixture _database = new();
    private static readonly DateTimeOffset DecisionTime = DateTimeOffset.UnixEpoch.AddDays(10);

    public Task InitializeAsync() => _database.InitializeAsync();

    public Task DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task Committed_deletion_preserves_history_and_dispatch_replay_is_idempotent()
    {
        var (deleted, other) = await SeedAsync();
        await using var writer = _database.CreateContext();
        await using var adv = _database.CreateAdvContext();

        await using (var tx = await writer.Database.BeginTransactionAsync())
        {
            await writer.Courses.Where(course => course.Id == deleted).ExecuteDeleteAsync();
            await DispatchAsync();
            Assert.Equal(0, await ReceiptCountAsync(adv));
            Assert.All(await adv.EnrolmentRequests.AsNoTracking().ToListAsync(), row => Assert.Null(row.CourseDeletedAt));
            await tx.CommitAsync();
        }

        await DispatchAsync();
        var eventId = await writer.Database.SqlQuery<long>($"""
            SELECT "Id" AS "Value" FROM crs_events WHERE "CourseId" = {deleted} AND "Kind" = 'course.deleted'
            """).SingleAsync();
        var deletedAt = await writer.Database.SqlQuery<DateTimeOffset>($"""
            SELECT "OccurredAt" AS "Value" FROM crs_events WHERE "Id" = {eventId}
            """).SingleAsync();
        var rows = await adv.EnrolmentRequests.AsNoTracking().OrderBy(row => row.StudentUserId).ToListAsync();

        Assert.Equal(5, (int)rows[0].Status);
        Assert.Null(rows[0].DecidedAt);
        Assert.Null(rows[0].DecidedByUserId);
        Assert.Null(rows[0].Reason);
        Assert.Equal(EnrolmentRequestStatus.Approved, rows[1].Status);
        Assert.Equal(EnrolmentRequestStatus.Rejected, rows[2].Status);
        Assert.Equal(EnrolmentRequestStatus.AutoApproved, rows[3].Status);
        Assert.All(rows.Skip(1).Take(3), row => Assert.Equal(DecisionTime, row.DecidedAt));
        Assert.Equal(90, rows[1].DecidedByUserId);
        Assert.Equal(90, rows[2].DecidedByUserId);
        Assert.Null(rows[3].DecidedByUserId);
        Assert.Equal("Approval note", rows[1].Reason);
        Assert.Equal("Reject reason", rows[2].Reason);
        Assert.All(rows.Take(4), row =>
        {
            Assert.Equal(deletedAt, row.CourseDeletedAt);
            Assert.Equal(8, row.Version);
        });
        Assert.Equal(EnrolmentRequestStatus.Pending, rows[4].Status);
        Assert.Null(rows[4].CourseDeletedAt);
        Assert.Equal(7, rows[4].Version);
        Assert.False(await adv.PrerequisiteRules.AnyAsync(rule => rule.CourseId == deleted));
        Assert.Equal(other, (await adv.CourseCapacities.AsNoTracking().SingleAsync()).CourseId);
        Assert.Equal(other, (await adv.CompletedCourses.AsNoTracking().SingleAsync()).CourseId);
        Assert.Equal(90, (await adv.AdvisorAssignments.AsNoTracking().SingleAsync()).AdvisorUserId);
        Assert.Equal(1, await ReceiptCountAsync(adv));

        // Replay the actual event as if the CRS-side acknowledgement did not commit.
        await writer.Database.ExecuteSqlAsync($"""
            DELETE FROM crs_event_receipts WHERE "EventId" = {eventId} AND "ExtensionId" = {AdvCourseDeletedExtension.ExtensionId}
            """);
        await DispatchAsync();
        Assert.Equal(1, await ReceiptCountAsync(adv));
        var replayed = await adv.EnrolmentRequests.AsNoTracking().OrderBy(row => row.StudentUserId).ToListAsync();
        Assert.Equal(rows.Select(row => (row.Status, row.CourseDeletedAt, row.Version)),
            replayed.Select(row => (row.Status, row.CourseDeletedAt, row.Version)));
        Assert.Empty(await AdvTestEvents.ForCourseAsync(_database, deleted));
    }

    [Fact]
    public async Task Receipt_insert_failure_rolls_back_cleanup_and_delivery_can_be_retried()
    {
        var (deleted, _) = await SeedAsync();
        await DeleteCourseAsync(deleted);
        await using var adv = _database.CreateAdvContext();
        await adv.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION reject_adv_cleanup_receipt() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'fixture: receipt insert failed';
            END;
            $$;
            CREATE TRIGGER reject_adv_cleanup_receipt BEFORE INSERT ON adv_course_deletion_receipts
            FOR EACH ROW EXECUTE FUNCTION reject_adv_cleanup_receipt();
            """);

        await Assert.ThrowsAsync<PostgresException>(() => DispatchAsync());
        Assert.Equal(0, await ReceiptCountAsync(adv));
        Assert.Equal(0, await AcknowledgementCountAsync(deleted));
        Assert.True(await adv.PrerequisiteRules.AnyAsync(rule => rule.CourseId == deleted));
        Assert.True(await adv.CourseCapacities.AnyAsync(capacity => capacity.CourseId == deleted));
        Assert.Equal(2, await adv.CompletedCourses.CountAsync(row => row.CourseId == deleted));
        Assert.All(await adv.EnrolmentRequests.AsNoTracking().Where(row => row.CourseId == deleted).ToListAsync(),
            row => Assert.Null(row.CourseDeletedAt));

        await adv.Database.ExecuteSqlRawAsync("DROP TRIGGER reject_adv_cleanup_receipt ON adv_course_deletion_receipts");
        await DispatchAsync();
        Assert.Equal(1, await ReceiptCountAsync(adv));
        Assert.Equal(1, await AcknowledgementCountAsync(deleted));
        Assert.False(await adv.CompletedCourses.AnyAsync(row => row.CourseId == deleted));
    }

    [Fact]
    public async Task An_unexpected_incoming_prerequisite_blocks_cleanup_without_acknowledgement()
    {
        var (deleted, other) = await SeedAsync();
        await DeleteCourseAsync(deleted);
        await using var adv = _database.CreateAdvContext();
        adv.PrerequisiteRules.Add(new() { CourseId = other, RequiredCourseId = deleted, Kind = PrerequisiteKind.Hard });
        await adv.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<CrsConflictException>(() => DispatchAsync());
        Assert.Equal(ICourseDeletionGuard.PrerequisiteConflict, error.Code);
        Assert.Equal(2, await adv.PrerequisiteRules.CountAsync());
        Assert.True(await adv.CourseCapacities.AnyAsync(row => row.CourseId == deleted));
        Assert.Equal(0, await ReceiptCountAsync(adv));
        Assert.Equal(0, await AcknowledgementCountAsync(deleted));
    }

    [Fact]
    public async Task Cleanup_waits_for_request_row_before_taking_k1()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        var (deleted, _) = await SeedAsync();
        await DeleteCourseAsync(deleted);
        await using var requestWriter = _database.CreateAdvContext();
        await using var reference = _database.CreateContext();
        await using var transaction = await requestWriter.Database.BeginTransactionAsync(ct);
        await requestWriter.Database.SqlQuery<int>($"""
            SELECT "Id" AS "Value" FROM adv_enrolment_requests
            WHERE "CourseId" = {deleted} AND "StudentUserId" = {10} FOR UPDATE
            """).ToListAsync(ct);
        var writerPid = await requestWriter.Database.SqlQuery<int>($"""
            SELECT pg_backend_pid() AS "Value"
            """).SingleAsync(ct);

        var cleanup = DispatchAsync();
        while (!await reference.Database.SqlQuery<int>($"""
            SELECT 1 AS "Value" FROM pg_stat_activity
            WHERE {writerPid} = ANY(pg_blocking_pids(pid)) AND query LIKE '%adv_enrolment_requests%'
            """).AnyAsync(ct))
            await Task.Delay(TimeSpan.FromMilliseconds(25), ct);
        Assert.False(cleanup.IsCompleted);
        await AdvCourseLifecycleLock.AcquireForWriteAsync(requestWriter, reference, [deleted], ct);
        await transaction.CommitAsync(ct);
        await cleanup.WaitAsync(ct);
        Assert.Equal(1, await AcknowledgementCountAsync(deleted));
    }

    [Fact]
    public async Task Cleanup_retries_without_waiting_on_a_legacy_k1_owner()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var ct = timeout.Token;
        var (deleted, _) = await SeedAsync();
        await DeleteCourseAsync(deleted);
        await using var writer = _database.CreateAdvContext();
        await using var transaction = await writer.Database.BeginTransactionAsync(ct);
        await AdvCourseCapacityLock.AcquireAsync(writer, deleted, ct);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => DispatchAsync().WaitAsync(ct));
        Assert.Contains("K1 is busy", error.Message);
        // The failed cleanup transaction released the request lock without leaving an ADV receipt.
        await writer.Database.SqlQuery<int>($"""
            SELECT "Id" AS "Value" FROM adv_enrolment_requests
            WHERE "CourseId" = {deleted} AND "StudentUserId" = {10} FOR UPDATE NOWAIT
            """).ToListAsync(ct);
        Assert.Equal(0, await ReceiptCountAsync(writer));
        await transaction.CommitAsync(ct);
        await DispatchAsync();
        Assert.Equal(1, await AcknowledgementCountAsync(deleted));
    }

    private async Task DispatchAsync()
    {
        await using var crs = _database.CreateContext();
        await using var adv = _database.CreateAdvContext();
        await new CrsEventDispatcher(crs, new([new AdvCourseDeletedExtension(adv, crs)])).DispatchAsync();
    }

    private async Task DeleteCourseAsync(int id)
    {
        await using var crs = _database.CreateContext();
        await using var adv = _database.CreateAdvContext();
        await new CrsService(crs, deletionGuard: new AdvCourseDeletionGuard(adv, crs)).DeleteCourseAsync(id);
    }

    private async Task<int> AcknowledgementCountAsync(int courseId)
    {
        await using var crs = _database.CreateContext();
        return await crs.Database.SqlQuery<int>($"""
            SELECT count(*)::integer AS "Value" FROM crs_event_receipts r
            JOIN crs_events e ON e."Id" = r."EventId"
            WHERE e."Kind" = 'course.deleted' AND e."CourseId" = {courseId}
                AND r."ExtensionId" = {AdvCourseDeletedExtension.ExtensionId}
            """).SingleAsync();
    }

    private static Task<int> ReceiptCountAsync(AdvDbContext adv) => adv.Database.SqlQuery<int>($"""
        SELECT count(*)::integer AS "Value" FROM adv_course_deletion_receipts
        """).SingleAsync();

    private async Task<(int Deleted, int Other)> SeedAsync()
    {
        await using var crs = _database.CreateContext();
        var service = new CrsService(crs);
        var category = await service.SaveCategoryAsync(new() { Name = "U-8" });
        var deleted = (await service.SaveCourseAsync(new()
            { CategoryId = category.Id, FullName = "Deleted", ShortName = "DEL" })).Id;
        var other = (await service.SaveCourseAsync(new()
            { CategoryId = category.Id, FullName = "Other", ShortName = "OTHER" })).Id;
        await using var adv = _database.CreateAdvContext();
        adv.PrerequisiteRules.Add(new() { CourseId = deleted, RequiredCourseId = other, Kind = PrerequisiteKind.Hard });
        adv.CourseCapacities.AddRange(new CourseCapacity { CourseId = deleted }, new CourseCapacity { CourseId = other });
        adv.CompletedCourses.AddRange(
            new CompletedCourse { CourseId = deleted, StudentUserId = 10, Source = CompletionSource.Manual, CompletedAt = DecisionTime },
            new CompletedCourse { CourseId = deleted, StudentUserId = 11, Source = CompletionSource.MoodleImport, CompletedAt = DecisionTime },
            new CompletedCourse { CourseId = other, StudentUserId = 10, Source = CompletionSource.Manual, CompletedAt = DecisionTime });
        adv.AdvisorAssignments.Add(new() { AdvisorUserId = 90, StudentUserId = 10, AssignedAt = DecisionTime, Active = true });
        adv.EnrolmentRequests.AddRange(
            Request(deleted, 10, EnrolmentRequestStatus.Pending),
            Request(deleted, 11, EnrolmentRequestStatus.Approved, 90, "Approval note"),
            Request(deleted, 12, EnrolmentRequestStatus.Rejected, 90, "Reject reason"),
            Request(deleted, 13, EnrolmentRequestStatus.AutoApproved),
            Request(other, 14, EnrolmentRequestStatus.Pending));
        await adv.SaveChangesAsync();
        return (deleted, other);
    }

    private static EnrolmentRequest Request(int course, int student, EnrolmentRequestStatus status,
        int? advisor = null, string? note = null) => new()
    {
        CourseId = course, StudentUserId = student, Status = status, DecidedByUserId = advisor, Reason = note,
        DecidedAt = status == EnrolmentRequestStatus.Pending ? null : DecisionTime,
        CreatedAt = DecisionTime, Version = 7
    };
}
