using Microsoft.EntityFrameworkCore;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Advising;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Moodle.IntegrationTests;

public sealed class AdvPostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    public AdvDbContext CreateContext() => new(
        new DbContextOptionsBuilder<AdvDbContext>().UseNpgsql(_container.GetConnectionString()).Options);

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

/// <summary>
/// YZ destekli (Claude Code): ADV şeması (K6, InitialAdv) ve K1 ders başına ADV kontenjan kilidi, gerçek PostgreSQL'de.
/// </summary>
public sealed class AdvPostgresTests(AdvPostgresFixture fixture) : IClassFixture<AdvPostgresFixture>
{
    private static int _nextId = 1000;
    private static int NextId() => Interlocked.Increment(ref _nextId);

    private static async Task AssertSqlStateAsync(Func<Task> action, string sqlState)
    {
        var error = await Assert.ThrowsAnyAsync<Exception>(action);
        var postgres = error as PostgresException ?? Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(sqlState, postgres.SqlState);
    }

    [Fact]
    public async Task Migration_is_applied_and_creates_the_adv_tables()
    {
        await using var db = fixture.CreateContext();
        Assert.Contains(await db.Database.GetAppliedMigrationsAsync(), m => m.EndsWith("_InitialAdv"));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());

        var tables = await db.Database.SqlQuery<string>(
                $"SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_name LIKE 'adv\\_%'")
            .ToListAsync();
        Assert.Equal(
            ["adv_advisor_assignments", "adv_completed_courses", "adv_course_capacities", "adv_course_deletion_receipts", "adv_enrolment_requests",
             "adv_prerequisite_rules"],
            tables.Order());
    }

    [Fact]
    public async Task K5_RequiresAdvisorApproval_defaults_to_false_and_unlimited_capacity_is_null()
    {
        await using var db = fixture.CreateContext();
        var courseId = NextId();
        await db.Database.ExecuteSqlAsync($"""INSERT INTO adv_course_capacities ("CourseId", "Version") VALUES ({courseId}, 1)""");

        var row = await db.CourseCapacities.AsNoTracking().SingleAsync(x => x.CourseId == courseId);
        Assert.False(row.RequiresAdvisorApproval);
        Assert.Null(row.MaxActiveStudents);
    }

    [Fact]
    public async Task Unique_indexes_reject_duplicate_rules_completions_pending_requests_and_active_advisors()
    {
        int course = NextId(), other = NextId(), student = NextId(), advisor = NextId();
        await using var db = fixture.CreateContext();

        db.PrerequisiteRules.Add(new() { CourseId = course, RequiredCourseId = other, Kind = PrerequisiteKind.Hard, Version = 1 });
        await db.SaveChangesAsync();
        db.PrerequisiteRules.Add(new() { CourseId = course, RequiredCourseId = other, Kind = PrerequisiteKind.Soft, Version = 1 });
        await AssertSqlStateAsync(() => db.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
        db.ChangeTracker.Clear();

        db.CompletedCourses.Add(new() { StudentUserId = student, CourseId = other, CompletedAt = DateTimeOffset.UtcNow, Source = CompletionSource.Manual });
        await db.SaveChangesAsync();
        db.CompletedCourses.Add(new() { StudentUserId = student, CourseId = other, CompletedAt = DateTimeOffset.UtcNow, Source = CompletionSource.MoodleImport });
        await AssertSqlStateAsync(() => db.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
        db.ChangeTracker.Clear();

        // Kısmi indeks: bekleyen talep tektir, sonuçlanmış talepler birikebilir.
        db.EnrolmentRequests.Add(Request(course, student, EnrolmentRequestStatus.Rejected, decidedBy: advisor, reason: "Gerekçe"));
        db.EnrolmentRequests.Add(Request(course, student, EnrolmentRequestStatus.Pending));
        await db.SaveChangesAsync();
        db.EnrolmentRequests.Add(Request(course, student, EnrolmentRequestStatus.Pending));
        await AssertSqlStateAsync(() => db.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
        db.ChangeTracker.Clear();

        // Kısmi indeks: öğrenci başına tek etkin danışman; geçmiş atamalar kalır.
        db.AdvisorAssignments.Add(new() { AdvisorUserId = advisor, StudentUserId = student, AssignedAt = DateTimeOffset.UtcNow, Active = false });
        db.AdvisorAssignments.Add(new() { AdvisorUserId = advisor, StudentUserId = student, AssignedAt = DateTimeOffset.UtcNow, Active = true });
        await db.SaveChangesAsync();
        db.AdvisorAssignments.Add(new() { AdvisorUserId = NextId(), StudentUserId = student, AssignedAt = DateTimeOffset.UtcNow, Active = true });
        await AssertSqlStateAsync(() => db.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
    }

    public static TheoryData<string> CheckViolations =>
    [
        "self-prerequisite", "unknown-kind", "zero-capacity", "reject-without-reason", "pending-with-decision-time",
        "auto-approved-with-decider", "approved-without-decider", "unknown-status", "self-advisor", "invalid-source",
    ];

    [Theory]
    [MemberData(nameof(CheckViolations))]
    public async Task Check_constraints_reject_invalid_rows(string violation)
    {
        int course = NextId(), student = NextId(), advisor = NextId();
        await using var db = fixture.CreateContext();
        var now = DateTimeOffset.UtcNow;
        switch (violation)
        {
            case "self-prerequisite":
                db.PrerequisiteRules.Add(new() { CourseId = course, RequiredCourseId = course, Kind = PrerequisiteKind.Hard, Version = 1 });
                break;
            case "unknown-kind":
                db.PrerequisiteRules.Add(new() { CourseId = course, RequiredCourseId = NextId(), Kind = (PrerequisiteKind)3, Version = 1 });
                break;
            case "zero-capacity":
                db.CourseCapacities.Add(new() { CourseId = course, MaxActiveStudents = 0, Version = 1 });
                break;
            case "reject-without-reason":
                db.EnrolmentRequests.Add(Request(course, student, EnrolmentRequestStatus.Rejected, decidedBy: advisor, reason: "   "));
                break;
            case "pending-with-decision-time":
                var pending = Request(course, student, EnrolmentRequestStatus.Pending);
                pending.DecidedAt = now;
                db.EnrolmentRequests.Add(pending);
                break;
            case "auto-approved-with-decider":
                db.EnrolmentRequests.Add(Request(course, student, EnrolmentRequestStatus.AutoApproved, decidedBy: advisor));
                break;
            case "approved-without-decider":
                db.EnrolmentRequests.Add(Request(course, student, EnrolmentRequestStatus.Approved));
                break;
            case "unknown-status":
                db.EnrolmentRequests.Add(Request(course, student, (EnrolmentRequestStatus)9, decidedBy: advisor));
                break;
            case "self-advisor":
                db.AdvisorAssignments.Add(new() { AdvisorUserId = student, StudentUserId = student, AssignedAt = now, Active = true });
                break;
            case "invalid-source":
                db.CompletedCourses.Add(new() { StudentUserId = student, CourseId = course, CompletedAt = now, Source = 0 });
                break;
        }

        await AssertSqlStateAsync(() => db.SaveChangesAsync(), PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task Valid_decided_requests_are_accepted()
    {
        int course = NextId(), advisor = NextId();
        await using var db = fixture.CreateContext();
        db.EnrolmentRequests.AddRange(
            Request(course, NextId(), EnrolmentRequestStatus.AutoApproved),
            Request(course, NextId(), EnrolmentRequestStatus.Approved, decidedBy: advisor),
            Request(course, NextId(), EnrolmentRequestStatus.Rejected, decidedBy: advisor, reason: "Kontenjan politikası"));
        Assert.Equal(3, await db.SaveChangesAsync());
    }

    // ------------------------------------------------------------- K1 kilit

    [Fact]
    public async Task K1_Capacity_lock_requires_an_open_adv_transaction()
    {
        await using var db = fixture.CreateContext();
        await Assert.ThrowsAsync<InvalidOperationException>(() => AdvCourseCapacityLock.AcquireAsync(db, NextId(), default));
    }

    [Fact]
    public async Task K1_Capacity_lock_serializes_the_same_course_until_commit_without_needing_a_capacity_row()
    {
        int course = NextId(), otherCourse = NextId();
        await using var holder = fixture.CreateContext();
        await using var contender = fixture.CreateContext();

        await using (var tx = await holder.Database.BeginTransactionAsync())
        {
            await AdvCourseCapacityLock.AcquireAsync(holder, course, default);

            await using (await contender.Database.BeginTransactionAsync())
            {
                Assert.False(await TryLockAsync(contender, course));      // aynı ders: bekler
                Assert.True(await TryLockAsync(contender, otherCourse));  // başka ders: bağımsız
            }

            // Aynı bağlantıda yeniden almak kendini kilitlemez (danışma kilitleri oturum içinde yeniden girilebilir).
            await AdvCourseCapacityLock.AcquireAsync(holder, course, default);
            await tx.CommitAsync();
        }

        await using (await contender.Database.BeginTransactionAsync())
            Assert.True(await TryLockAsync(contender, course));           // commit kilidi bıraktı
    }

    private static async Task<bool> TryLockAsync(AdvDbContext db, int courseId) =>
        await db.Database.SqlQuery<bool>(
                $"SELECT pg_try_advisory_xact_lock({AdvCourseCapacityLock.Namespace}, {courseId}) AS \"Value\"")
            .SingleAsync();

    private static EnrolmentRequest Request(int courseId, int studentUserId, EnrolmentRequestStatus status,
        int? decidedBy = null, string? reason = null) => new()
    {
        CourseId = courseId, StudentUserId = studentUserId, Status = status, RequiresAdvisorApproval = decidedBy is not null,
        DecidedByUserId = decidedBy, DecidedAt = status == EnrolmentRequestStatus.Pending ? null : DateTimeOffset.UtcNow,
        Reason = reason, CreatedAt = DateTimeOffset.UtcNow, Version = 1,
    };
}
