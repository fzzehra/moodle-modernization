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
/// YZ destekli (Claude Code): U-8 aşama 4. Mevcut ADV yazım yolları (kontenjan ayarı, yeni talep, otomatik onay kapısı,
/// yarım kalan onay) ders yaşam döngüsü kilidine katılır ve kilit altında dersi yeniden doğrular. Silme, CRS
/// transaction'ında yaşam döngüsü kilidini tutar; ADV bağlantısı koparıldığında (K1 bırakılır) yazımı yalnızca bu kilit
/// bekletir. Silme commit edilirse yazım 404 verir ve hiçbir şey bırakmaz; geri alınırsa yazım normal tamamlanır.
/// </summary>
public sealed class AdvLifecycleWritePathsTests(CrsPostgresFixture fixture) : IClassFixture<CrsPostgresFixture>
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(45);
    private static int _nextUser = 90_000;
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

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Settings_update_waits_for_deletion_and_rechecks_the_course(bool commit, bool disconnectAdv)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        var ct = timeout.Token;
        var course = await CourseAsync();
        await using var deletion = await DeletionHold.StartAsync(fixture, course, disconnectAdv, ct);

        await using var adv = fixture.CreateAdvContext();
        await using var crs = fixture.CreateContext();
        var write = new AdvCourseAdvisingSettingsService(adv, crs).UpdateAsync(course, new(5, true, 0), ct);
        await WaitForWaiterAsync(disconnectAdv ? AdvCourseLifecycleLock.Namespace : AdvCourseCapacityLock.Namespace, course, ct);
        Assert.False(write.IsCompleted);

        await deletion.FinishAsync(commit, ct);
        await using var check = fixture.CreateAdvContext();
        if (commit)
        {
            Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => write.WaitAsync(ct))).StatusCode);
            Assert.False(await check.CourseCapacities.AnyAsync(x => x.CourseId == course, ct));
        }
        else
        {
            var saved = await write.WaitAsync(ct);
            Assert.Equal((5, true, 1L), (saved.MaxActiveStudents, saved.RequiresAdvisorApproval, saved.Version));
            Assert.True(await check.CourseCapacities.AnyAsync(x => x.CourseId == course, ct));
        }
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task New_request_waits_for_deletion_and_is_not_left_on_a_deleted_course(bool requiresApproval, bool commit)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        var ct = timeout.Token;
        var course = await CourseAsync(requiresApproval);
        var student = NextUser();
        await using var deletion = await DeletionHold.StartAsync(fixture, course, disconnectAdv: true, ct);

        await using var scope = Open(student);
        var submit = scope.Service.SubmitAsync(course, ct);
        await WaitForWaiterAsync(AdvCourseLifecycleLock.Namespace, course, ct);
        Assert.False(submit.IsCompleted);

        await deletion.FinishAsync(commit, ct);
        await using var adv = fixture.CreateAdvContext();
        await using var crs = fixture.CreateContext();
        if (commit)
        {
            Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => submit.WaitAsync(ct))).StatusCode);
            Assert.False(await adv.EnrolmentRequests.AnyAsync(r => r.CourseId == course && r.StudentUserId == student, ct));
            Assert.False(await crs.Enrolments.AnyAsync(e => e.CourseId == course, ct));
            return;
        }

        var result = await submit.WaitAsync(ct);
        var expected = requiresApproval ? EnrolmentRequestStatus.Pending : EnrolmentRequestStatus.AutoApproved;
        Assert.Equal(expected, result.Request.Status);
        Assert.Equal(expected, Assert.Single(await adv.EnrolmentRequests.AsNoTracking()
            .Where(r => r.CourseId == course && r.StudentUserId == student).ToListAsync(ct)).Status);
        Assert.Equal(!requiresApproval, await crs.Enrolments.AnyAsync(e => e.CourseId == course && e.UserId == student, ct));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Capacity_gate_runs_the_crs_write_only_after_the_deletion_outcome(bool commit)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        var ct = timeout.Token;
        var course = await CourseAsync();
        var student = NextUser();
        await using var deletion = await DeletionHold.StartAsync(fixture, course, disconnectAdv: true, ct);

        await using var adv = fixture.CreateAdvContext();
        await using var crs = fixture.CreateContext();
        var started = false;
        var command = new CrsCourseEnrolmentCommand(crs);
        var write = new AdvStudentCapacityGate(adv, crs).RunAsync(course, max =>
        {
            started = true;
            return command.EnrolStudentAsync(new(course, student, student, max), ct);
        }, ct);
        await WaitForWaiterAsync(AdvCourseLifecycleLock.Namespace, course, ct);
        Assert.False(started);

        await deletion.FinishAsync(commit, ct);
        await using var check = fixture.CreateContext();
        if (commit)
        {
            Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => write.WaitAsync(ct))).StatusCode);
            Assert.False(await check.Enrolments.AnyAsync(e => e.CourseId == course, ct));
        }
        else
        {
            Assert.Equal(StudentEnrolmentOutcome.Enrolled, (await write.WaitAsync(ct)).Outcome);
            Assert.True(await check.Enrolments.AnyAsync(e => e.CourseId == course && e.UserId == student, ct));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Half_finished_auto_approval_is_not_completed_for_a_deleted_course(bool commit)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        var ct = timeout.Token;
        var course = await CourseAsync();
        var student = NextUser();
        await using (var crs = fixture.CreateContext())
        {
            crs.Enrolments.Add(new CourseEnrolment { CourseId = course, UserId = student, Role = "Student" });
            await crs.SaveChangesAsync(ct);
        }
        int requestId;
        await using (var adv = fixture.CreateAdvContext())
        {
            var pending = new EnrolmentRequest
            {
                CourseId = course, StudentUserId = student, Status = EnrolmentRequestStatus.Pending,
                RequiresAdvisorApproval = false, CreatedAt = DateTimeOffset.UtcNow, Version = 1,
            };
            adv.EnrolmentRequests.Add(pending);
            await adv.SaveChangesAsync(ct);
            requestId = pending.Id;
        }
        await using var deletion = await DeletionHold.StartAsync(fixture, course, disconnectAdv: true, ct);

        await using var scope = Open(student);
        var submit = scope.Service.SubmitAsync(course, ct);
        await WaitForWaiterAsync(AdvCourseLifecycleLock.Namespace, course, ct);
        Assert.False(submit.IsCompleted);

        await deletion.FinishAsync(commit, ct);
        if (commit)
        {
            // Var olan talebin dersi silindi: ADV 2 kararıyla aynı 409 adv_course_deleted (ekip kararı, sözleşme §6).
            var error = await Assert.ThrowsAsync<AppException>(() => submit.WaitAsync(ct));
            Assert.Equal((409, AdvErrorCodes.CourseDeleted), (error.StatusCode, error.Code));
        }
        else
            Assert.Equal(EnrolmentRequestStatus.AutoApproved, (await submit.WaitAsync(ct)).Request.Status);

        await using var check = fixture.CreateAdvContext();
        var row = await check.EnrolmentRequests.AsNoTracking().SingleAsync(r => r.Id == requestId, ct);
        // Silinen dersin talebi Pending kalır; commit sonrası ADV temizliği onu CourseDeleted yapar.
        Assert.Equal(commit ? (EnrolmentRequestStatus.Pending, 1L) : (EnrolmentRequestStatus.AutoApproved, 2L),
            (row.Status, row.Version));
    }

    // ------------------------------------------------------------- yardımcılar

    /// <summary>
    /// CRS silmesinin korunan bölümünü taklit eder: K1 (ADV) ve yaşam döngüsü (CRS) alınır, ders satırı silinir ve
    /// transaction açık tutulur. İstenirse ADV oturumu sonlandırılır: K1 bırakılır, yaşam döngüsü kilidi CRS'de kalır.
    /// </summary>
    private sealed class DeletionHold : IAsyncDisposable
    {
        private AdvDbContext _adv = null!;
        private CrsDbContext _crs = null!;
        private Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction _advTx = null!;
        private Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction _crsTx = null!;
        private bool _advAlive = true;
        private bool _finished;

        public static async Task<DeletionHold> StartAsync(CrsPostgresFixture fixture, int courseId, bool disconnectAdv,
            CancellationToken ct)
        {
            var hold = new DeletionHold { _adv = fixture.CreateAdvContext(), _crs = fixture.CreateContext() };
            hold._advTx = await hold._adv.Database.BeginTransactionAsync(ct);
            hold._crsTx = await hold._crs.Database.BeginTransactionAsync(ct);
            await AdvCourseLifecycleLock.AcquireForDeletionAsync(hold._adv, hold._crs, courseId, ct);
            await hold._crs.Database.ExecuteSqlAsync($"""DELETE FROM crs_courses WHERE "Id" = {courseId}""", ct);
            if (disconnectAdv)
            {
                var pid = await hold._adv.Database.SqlQuery<int>($"""SELECT pg_backend_pid() AS "Value" """).SingleAsync(ct);
                await using var admin = await OpenAdminAsync(fixture, ct);
                await using var terminate = new NpgsqlCommand("SELECT pg_terminate_backend($1, 5000)", admin);
                terminate.Parameters.AddWithValue(pid);
                Assert.True(Assert.IsType<bool>(await terminate.ExecuteScalarAsync(ct)));
                hold._advAlive = false;
            }
            return hold;
        }

        public async Task FinishAsync(bool commit, CancellationToken ct)
        {
            _finished = true;
            if (commit) await _crsTx.CommitAsync(ct);
            else await _crsTx.RollbackAsync(ct);
            if (_advAlive) await _advTx.CommitAsync(ct);
        }

        public async ValueTask DisposeAsync()
        {
            if (!_finished) await _crsTx.RollbackAsync();
            await _crsTx.DisposeAsync();
            await _crs.DisposeAsync();
            try
            {
                await _advTx.DisposeAsync();
                await _adv.DisposeAsync();
            }
            catch (Exception) when (!_advAlive)
            {
                // The ADV backend was terminated on purpose.
            }
        }
    }

    private sealed class Scope : IAsyncDisposable
    {
        public required AdvDbContext Adv { get; init; }
        public required CrsDbContext Crs { get; init; }
        public required AdvEnrolmentRequestService Service { get; init; }
        public async ValueTask DisposeAsync() { await Adv.DisposeAsync(); await Crs.DisposeAsync(); }
    }

    private Scope Open(int user)
    {
        var adv = fixture.CreateAdvContext();
        var crs = fixture.CreateContext();
        var service = new AdvEnrolmentRequestService(new TestUser(user), new NoCapabilities(), adv, crs,
            new CrsService(crs), new AdvPrerequisiteQuery(adv, crs), new AdvCapacityQuery(adv, crs),
            new AdvAdvisorAssignmentQuery(adv), new AdvStudentCapacityGate(adv, crs), new CrsCourseEnrolmentCommand(crs), new AdvTestEvents(fixture));
        return new Scope { Adv = adv, Crs = crs, Service = service };
    }

    private async Task<int> CourseAsync(bool requiresApproval = false)
    {
        await using var db = fixture.CreateContext();
        var category = new CourseCategory { Name = "U8 " + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var course = new Course
        {
            CategoryId = category.Id, FullName = "U-8 yazım", ShortName = "U8-" + Guid.NewGuid().ToString("N")[..12], Visible = true,
        };
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        if (requiresApproval)
        {
            await using var adv = fixture.CreateAdvContext();
            adv.CourseCapacities.Add(new() { CourseId = course.Id, RequiresAdvisorApproval = true, Version = 1 });
            await adv.SaveChangesAsync();
        }
        return course.Id;
    }

    private static async Task<NpgsqlConnection> OpenAdminAsync(CrsPostgresFixture fixture, CancellationToken ct)
    {
        await using var db = fixture.CreateContext();
        var connection = new NpgsqlConnection(db.Database.GetConnectionString());
        await connection.OpenAsync(ct);
        return connection;
    }

    /// <summary>Bir oturum verilen danışma kilidini bekleyene kadar döner (iki tamsayılı anahtar: objsubid = 2).</summary>
    private async Task WaitForWaiterAsync(int lockNamespace, int courseId, CancellationToken ct)
    {
        await using var admin = await OpenAdminAsync(fixture, ct);
        await using var query = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM pg_locks WHERE locktype = 'advisory' AND NOT granted
                    AND classid::bigint = $1 AND objid::bigint = $2 AND objsubid = 2
            )
            """, admin);
        query.Parameters.AddWithValue((long)lockNamespace);
        query.Parameters.AddWithValue((long)courseId);
        while (!(bool)(await query.ExecuteScalarAsync(ct))!)
            await Task.Delay(TimeSpan.FromMilliseconds(25), ct);
    }
}
