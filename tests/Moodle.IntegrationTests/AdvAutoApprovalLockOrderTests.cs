using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.Courses;
using Npgsql;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): §6 kilit sırası ADV 1 otomatik onayında da talep satırı (FOR UPDATE) → K1 → U-8 yaşam döngüsü
/// → CRS'dir (ADV 2 danışman kararıyla aynı). Talep kilidini bekleyen bir otomatik onay K1'i tutmaz; gerçek danışman onayı ile
/// eşzamanlı otomatik onay deadlock'suz sıralanır ve kontenjanı aşmaz.
/// </summary>
public sealed class AdvAutoApprovalLockOrderTests(CrsPostgresFixture fixture) : IClassFixture<CrsPostgresFixture>
{
    private static readonly TimeSpan NoDeadlock = TimeSpan.FromSeconds(30);
    private static int _nextUser = 95_000;
    private static int NextUser() => Interlocked.Increment(ref _nextUser);

    private sealed class TestUser(int id) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public int? UserId => id;
        public string? Username => id.ToString();
    }

    private sealed class NoCapabilities : IAccessPolicy
    {
        public Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default) =>
            Task.FromResult(false);
    }

    /// <summary>Kapıya girerken talep satırının bu akış tarafından kilitli olduğunu başka bir bağlantıdan (NOWAIT) doğrular.</summary>
    private sealed class RowLockProbeGate(IStudentCapacityGate inner, Func<Task<bool>> rowIsLocked) : IStudentCapacityGate
    {
        public bool? RowLockedOnEntry { get; private set; }

        public async Task<T> RunAsync<T>(int courseId, Func<int?, Task<T>> write, CancellationToken ct = default)
        {
            RowLockedOnEntry ??= await rowIsLocked();
            return await inner.RunAsync(courseId, write, ct);
        }
    }

    [Fact]
    public async Task Auto_approval_holds_the_request_row_when_it_enters_the_capacity_gate()
    {
        var course = await CourseAsync();
        var student = NextUser();
        await using var adv = fixture.CreateAdvContext();
        await using var crs = fixture.CreateContext();
        var probe = new RowLockProbeGate(new AdvStudentCapacityGate(adv, crs), async () =>
        {
            var id = await PendingIdAsync(course, student);
            return id is not null && await IsRowLockedAsync(id.Value);
        });
        var service = Service(student, adv, crs, probe);

        var result = await service.SubmitAsync(course).WaitAsync(NoDeadlock);

        Assert.Equal(EnrolmentRequestStatus.AutoApproved, result.Request.Status);
        Assert.True(probe.RowLockedOnEntry);
    }

    [Fact]
    public async Task Half_finished_completion_waits_for_the_request_row_without_holding_k1()
    {
        using var timeout = new CancellationTokenSource(NoDeadlock);
        var ct = timeout.Token;
        var course = await CourseAsync();
        var student = NextUser();
        await EnrolAsync(course, student);
        var requestId = await AddRequestAsync(course, student, requiresApproval: false);

        // Başka bir akış talep satırını tutuyor (ör. danışman kararı ya da ADV temizliği).
        await using var holder = fixture.CreateAdvContext();
        await using var holderTx = await holder.Database.BeginTransactionAsync(ct);
        await holder.Database.SqlQuery<int>($"""
            SELECT "Id" AS "Value" FROM adv_enrolment_requests WHERE "Id" = {requestId} FOR UPDATE
            """).ToListAsync(ct);

        await using var adv = fixture.CreateAdvContext();
        await using var crs = fixture.CreateContext();
        var submit = Service(student, adv, crs).SubmitAsync(course, ct);
        await WaitForRowLockWaiterAsync(ct);
        Assert.False(submit.IsCompleted);
        // Talep kilidini bekleyen akış K1'i ve yaşam döngüsü kilidini almamıştır: başkası ikisini de hemen alabilir.
        Assert.True(await CanTakeAdvisoryLockAsync(AdvCourseCapacityLock.Namespace, course, ct));
        Assert.True(await CanTakeAdvisoryLockAsync(AdvCourseLifecycleLock.Namespace, course, ct));

        await holderTx.CommitAsync(ct);
        Assert.Equal(EnrolmentRequestStatus.AutoApproved, (await submit.WaitAsync(ct)).Request.Status);
        await using var check = fixture.CreateAdvContext();
        var row = await check.EnrolmentRequests.AsNoTracking().SingleAsync(r => r.Id == requestId, ct);
        Assert.Equal((EnrolmentRequestStatus.AutoApproved, 2L), (row.Status, row.Version));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task Concurrent_advisor_approval_and_auto_approval_do_not_deadlock_or_exceed_capacity(int round)
    {
        _ = round;
        var course = await CourseAsync(max: 1, requiresApproval: true);
        int waiting = NextUser(), auto = NextUser(), advisor = NextUser();
        await AdvAsync(a => a.AdvisorAssignments.Add(new()
        {
            AdvisorUserId = advisor, StudentUserId = waiting, AssignedAt = DateTimeOffset.UtcNow, Active = true,
        }));
        var approvalRequest = await AddRequestAsync(course, waiting, requiresApproval: true);
        await AdvAsync(a => a.CourseCapacities.Where(c => c.CourseId == course)
            .ExecuteUpdate(u => u.SetProperty(c => c.RequiresAdvisorApproval, false)));

        await using var decisionAdv = fixture.CreateAdvContext();
        await using var decisionCrs = fixture.CreateContext();
        var decisions = new AdvAdvisorDecisionService(new TestUser(advisor), new NoCapabilities(), decisionAdv, decisionCrs,
            new AdvAdvisorAssignmentQuery(decisionAdv), new AdvPrerequisiteQuery(decisionAdv, decisionCrs),
            new AdvStudentCapacityGate(decisionAdv, decisionCrs), new CrsCourseEnrolmentCommand(decisionCrs), TimeProvider.System,
            new AdvTestEvents(fixture));
        await using var autoAdv = fixture.CreateAdvContext();
        await using var autoCrs = fixture.CreateContext();
        var requests = Service(auto, autoAdv, autoCrs);

        var approve = Outcome(() => decisions.DecideAsync(approvalRequest, new(AdvisorDecision.Approve, null, 1)));
        var submit = Outcome(() => requests.SubmitAsync(course));
        var results = await Task.WhenAll(approve, submit).WaitAsync(NoDeadlock);

        // Tam olarak biri kaydolur; diğeri kontenjan doluyu (409 course_full) alır.
        Assert.Single(results, r => r is null);
        Assert.Single(results, r => r == AdvErrorCodes.CourseFull);
        await using var crs = fixture.CreateContext();
        Assert.Equal(1, await crs.Enrolments.CountAsync(e => e.CourseId == course));
        await using var adv = fixture.CreateAdvContext();
        var approval = await adv.EnrolmentRequests.AsNoTracking().SingleAsync(r => r.Id == approvalRequest);
        Assert.Equal(results[0] is null ? EnrolmentRequestStatus.Approved : EnrolmentRequestStatus.Pending, approval.Status);
        // Otomatik onay kontenjan dolunca talebini siler (yeniden denenebilir); kazandıysa AutoApproved'dur.
        var autoRows = await adv.EnrolmentRequests.AsNoTracking().Where(r => r.StudentUserId == auto).ToListAsync();
        Assert.Equal(results[1] is null ? 1 : 0, autoRows.Count(r => r.Status == EnrolmentRequestStatus.AutoApproved));
        Assert.DoesNotContain(autoRows, r => r.Status == EnrolmentRequestStatus.Pending);
    }

    // ------------------------------------------------------------- yardımcılar

    private static async Task<string?> Outcome(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (AppException ex)
        {
            return ex.Code;
        }
    }

    private AdvEnrolmentRequestService Service(int user, AdvDbContext adv, CrsDbContext crs, IStudentCapacityGate? gate = null) =>
        new(new TestUser(user), new NoCapabilities(), adv, crs, new CrsService(crs), new AdvPrerequisiteQuery(adv, crs),
            new AdvCapacityQuery(adv, crs), new AdvAdvisorAssignmentQuery(adv), gate ?? new AdvStudentCapacityGate(adv, crs),
            new CrsCourseEnrolmentCommand(crs), new AdvTestEvents(fixture));

    private async Task<int> CourseAsync(int? max = null, bool requiresApproval = false)
    {
        await using var db = fixture.CreateContext();
        var category = new CourseCategory { Name = "K1 sıra " + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var course = new Course
        {
            CategoryId = category.Id, FullName = "K1 sıra", ShortName = "KS-" + Guid.NewGuid().ToString("N")[..12], Visible = true,
        };
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        if (max is not null || requiresApproval)
            await AdvAsync(a => a.CourseCapacities.Add(new()
            {
                CourseId = course.Id, MaxActiveStudents = max, RequiresAdvisorApproval = requiresApproval, Version = 1,
            }));
        return course.Id;
    }

    private async Task AdvAsync(Action<AdvDbContext> seed)
    {
        await using var adv = fixture.CreateAdvContext();
        seed(adv);
        await adv.SaveChangesAsync();
    }

    private async Task EnrolAsync(int courseId, int userId)
    {
        await using var db = fixture.CreateContext();
        db.Enrolments.Add(new CourseEnrolment { CourseId = courseId, UserId = userId, Role = "Student" });
        await db.SaveChangesAsync();
    }

    private async Task<int> AddRequestAsync(int courseId, int studentUserId, bool requiresApproval)
    {
        await using var adv = fixture.CreateAdvContext();
        var request = new EnrolmentRequest
        {
            CourseId = courseId, StudentUserId = studentUserId, Status = EnrolmentRequestStatus.Pending,
            RequiresAdvisorApproval = requiresApproval, CreatedAt = DateTimeOffset.UtcNow, Version = 1,
        };
        adv.EnrolmentRequests.Add(request);
        await adv.SaveChangesAsync();
        return request.Id;
    }

    private async Task<int?> PendingIdAsync(int courseId, int studentUserId)
    {
        await using var adv = fixture.CreateAdvContext();
        return await adv.EnrolmentRequests.AsNoTracking()
            .Where(r => r.CourseId == courseId && r.StudentUserId == studentUserId && r.Status == EnrolmentRequestStatus.Pending)
            .Select(r => (int?)r.Id).SingleOrDefaultAsync();
    }

    private async Task<NpgsqlConnection> OpenAdminAsync(CancellationToken ct = default)
    {
        await using var db = fixture.CreateContext();
        var connection = new NpgsqlConnection(db.Database.GetConnectionString());
        await connection.OpenAsync(ct);
        return connection;
    }

    private async Task<bool> IsRowLockedAsync(int requestId)
    {
        await using var admin = await OpenAdminAsync();
        await using var tx = await admin.BeginTransactionAsync();
        await using var probe = new NpgsqlCommand(
            """SELECT 1 FROM adv_enrolment_requests WHERE "Id" = $1 FOR UPDATE NOWAIT""", admin, tx);
        probe.Parameters.AddWithValue(requestId);
        try
        {
            await probe.ExecuteScalarAsync();
            return false;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.LockNotAvailable)
        {
            return true;
        }
    }

    private async Task<bool> CanTakeAdvisoryLockAsync(int lockNamespace, int courseId, CancellationToken ct)
    {
        await using var admin = await OpenAdminAsync(ct);
        await using var tx = await admin.BeginTransactionAsync(ct);
        await using var probe = new NpgsqlCommand("SELECT pg_try_advisory_xact_lock($1, $2)", admin, tx);
        probe.Parameters.AddWithValue(lockNamespace);
        probe.Parameters.AddWithValue(courseId);
        return (bool)(await probe.ExecuteScalarAsync(ct))!;
    }

    private async Task WaitForRowLockWaiterAsync(CancellationToken ct)
    {
        await using var admin = await OpenAdminAsync(ct);
        await using var query = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM pg_stat_activity
                WHERE wait_event_type = 'Lock' AND query LIKE '%adv_enrolment_requests%FOR UPDATE%'
            )
            """, admin);
        while (!(bool)(await query.ExecuteScalarAsync(ct))!)
            await Task.Delay(TimeSpan.FromMilliseconds(25), ct);
    }
}
