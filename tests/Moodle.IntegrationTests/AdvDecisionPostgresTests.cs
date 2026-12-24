using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Application.Events;
using Moodle.Domain.Advising;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.Courses;
using Npgsql;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): ADV 2 danışman kararı (<see cref="AdvAdvisorDecisionService"/>; ADV-FR-04, 05, ADV-NFR-01,
/// sözleşme §5.6, §6) gerçek PostgreSQL'de. Her kapsam DI'deki gibi tek ADV ve tek CRS bağlamını paylaşır;
/// eşzamanlı akışlar ayrı kapsamlardır.
/// </summary>
public sealed class AdvDecisionPostgresTests(CrsPostgresFixture fixture) : IClassFixture<CrsPostgresFixture>
{
    private static readonly TimeSpan NoDeadlock = TimeSpan.FromSeconds(20);
    private static int _nextUser = 90_000;
    private static int NextUser() => Interlocked.Increment(ref _nextUser);

    private sealed class TestUser(int? id) : ICurrentUser
    {
        public bool IsAuthenticated => id is not null;
        public int? UserId => id;
        public string? Username => id?.ToString();
    }

    /// <summary>adv.request.decide site bağlamında yalnızca site yöneticisine açıktır (CapabilityRules).</summary>
    private sealed class TestPolicy(params int[] managers) : IAccessPolicy
    {
        public Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default) =>
            Task.FromResult(capability == CapabilityRules.AdvRequestDecide && context == ContextRef.Site && managers.Contains(userId));
    }

    /// <summary>Gerçek komut CRS'ye kaydı commit ettikten SONRA hata verir: ADV commit'inden önce kısmi başarısızlık.</summary>
    private sealed class FailAfterCommand(ICourseEnrolmentCommand inner) : ICourseEnrolmentCommand
    {
        public async Task<StudentEnrolmentResult> EnrolStudentAsync(StudentEnrolmentCommand command, CancellationToken ct = default)
        {
            await inner.EnrolStudentAsync(command, ct);
            throw new InvalidOperationException("ADV commit öncesi geçici hata");
        }
    }

    private sealed class Scope : IAsyncDisposable
    {
        public required AdvDbContext Adv { get; init; }
        public required CrsDbContext Crs { get; init; }
        public required AdvAdvisorDecisionService Service { get; init; }
        public async ValueTask DisposeAsync() { await Adv.DisposeAsync(); await Crs.DisposeAsync(); }
    }

    /// <summary>Gerçek atama sorgusuna yönlendirir, çağrıları sayar (ADV-NFR-01 liste sorgu sayısı).</summary>
    private sealed class CountingAdvisors(IAdvisorAssignmentQuery inner) : IAdvisorAssignmentQuery
    {
        public int FindCalls;
        public int AdviseeCalls;

        public Task<int?> FindActiveAdvisorIdAsync(int studentId, CancellationToken ct = default)
        {
            Interlocked.Increment(ref FindCalls);
            return inner.FindActiveAdvisorIdAsync(studentId, ct);
        }

        public Task<IReadOnlyList<int>> GetAdviseeIdsAsync(int advisorId, CancellationToken ct = default)
        {
            Interlocked.Increment(ref AdviseeCalls);
            return inner.GetAdviseeIdsAsync(advisorId, ct);
        }
    }

    private Scope Open(int? user, int[]? managers = null, Func<ICourseEnrolmentCommand, ICourseEnrolmentCommand>? wrap = null,
        Func<IAdvisorAssignmentQuery, IAdvisorAssignmentQuery>? wrapAdvisors = null, TimeProvider? clock = null,
        bool failAfterWrite = false)
    {
        var adv = fixture.CreateAdvContext();
        var crs = fixture.CreateContext();
        ICourseEnrolmentCommand command = new CrsCourseEnrolmentCommand(crs, clock: clock);
        IAdvisorAssignmentQuery advisors = new AdvAdvisorAssignmentQuery(adv);
        var service = new AdvAdvisorDecisionService(new TestUser(user), new TestPolicy(managers ?? []), adv, crs,
            wrapAdvisors is null ? advisors : wrapAdvisors(advisors), new AdvPrerequisiteQuery(adv, crs), new AdvStudentCapacityGate(adv, crs),
            wrap is null ? command : wrap(command), clock ?? TimeProvider.System, new AdvTestEvents(fixture, failAfterWrite));
        return new Scope { Adv = adv, Crs = crs, Service = service };
    }

    private async Task<int> CourseAsync(int? max = null, string name = "ADV2 dersi", bool visible = true)
    {
        await using var db = fixture.CreateContext();
        var category = new CourseCategory { Name = "ADV2 " + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var course = new Course { CategoryId = category.Id, FullName = name, Visible = visible, ShortName = "A2-" + Guid.NewGuid().ToString("N")[..12] };
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        await using var adv = fixture.CreateAdvContext();
        adv.CourseCapacities.Add(new() { CourseId = course.Id, MaxActiveStudents = max, RequiresAdvisorApproval = true, Version = 1 });
        await adv.SaveChangesAsync();
        return course.Id;
    }

    private async Task AssignAsync(int advisor, int student, bool active = true)
    {
        await using var adv = fixture.CreateAdvContext();
        adv.AdvisorAssignments.Add(new() { AdvisorUserId = advisor, StudentUserId = student, AssignedAt = DateTimeOffset.UtcNow, Active = active });
        await adv.SaveChangesAsync();
    }

    private async Task<int> RequestAsync(int courseId, int student, bool requiresApproval = true,
        EnrolmentRequestStatus status = EnrolmentRequestStatus.Pending, int? decidedBy = null)
    {
        await using var adv = fixture.CreateAdvContext();
        var request = new EnrolmentRequest
        {
            CourseId = courseId, StudentUserId = student, Status = status, RequiresAdvisorApproval = requiresApproval,
            CreatedAt = DateTimeOffset.UtcNow, Version = 1,
            DecidedByUserId = decidedBy, DecidedAt = status == EnrolmentRequestStatus.Pending ? null : DateTimeOffset.UtcNow,
            Reason = status == EnrolmentRequestStatus.Rejected ? "eski" : null,
        };
        adv.EnrolmentRequests.Add(request);
        await adv.SaveChangesAsync();
        return request.Id;
    }

    private async Task EnrolAsync(int courseId, int userId, bool suspended = false)
    {
        await using var db = fixture.CreateContext();
        db.Enrolments.Add(new CourseEnrolment { CourseId = courseId, UserId = userId, Role = "Student", Suspended = suspended });
        await db.SaveChangesAsync();
    }

    private async Task<EnrolmentRequest> ReadAsync(int requestId)
    {
        await using var adv = fixture.CreateAdvContext();
        return await adv.EnrolmentRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
    }

    private async Task<CourseEnrolment?> EnrolmentAsync(int courseId, int userId)
    {
        await using var db = fixture.CreateContext();
        return await db.Enrolments.AsNoTracking().SingleOrDefaultAsync(e => e.CourseId == courseId && e.UserId == userId);
    }

    private async Task<int> StudentCountAsync(int courseId)
    {
        await using var db = fixture.CreateContext();
        return await db.Enrolments.CountAsync(e => e.CourseId == courseId && e.Role == "Student");
    }

    private static async Task<AppException> Fails(Func<Task> action, int status, string code)
    {
        var error = await Assert.ThrowsAsync<AppException>(action);
        Assert.Equal((status, code), (error.StatusCode, error.Code));
        return error;
    }

    private async Task AssertStillPendingAsync(int requestId)
    {
        var request = await ReadAsync(requestId);
        Assert.Equal((EnrolmentRequestStatus.Pending, 1L, (int?)null), (request.Status, request.Version, request.DecidedByUserId));
    }

    private static AdvisorDecisionRequest Approve(string? note = null, long version = 1) => new(AdvisorDecision.Approve, note, version);
    private static AdvisorDecisionRequest Reject(string? reason, long version = 1) => new(AdvisorDecision.Reject, reason, version);

    /// <summary>K1'i üçüncü bir bağlantıda tutar; <paramref name="waiters"/> istek kilitte beklerken bırakır.</summary>
    private async Task HoldCapacityLockUntilAsync(int courseId, int waiters, Func<Task[]> start)
    {
        await using var holder = fixture.CreateAdvContext();
        await using var tx = await holder.Database.BeginTransactionAsync();
        await AdvCourseCapacityLock.AcquireAsync(holder, courseId, CancellationToken.None);
        var tasks = start();
        await using (var probe = fixture.CreateAdvContext())
        {
            var deadline = DateTime.UtcNow + NoDeadlock;
            while (await probe.Database.SqlQuery<int>($"""
                       SELECT count(*)::int AS "Value" FROM pg_locks
                       WHERE locktype = 'advisory' AND NOT granted
                         AND classid = {AdvCourseCapacityLock.Namespace}::oid AND objid = {courseId}::oid
                       """).SingleAsync() < waiters)
            {
                Assert.True(DateTime.UtcNow < deadline, "İstekler K1 kilidinde beklemeye girmedi.");
                Assert.DoesNotContain(tasks, t => t.IsCompleted);
                await Task.Delay(25);
            }
        }
        await tx.RollbackAsync();
        await Task.WhenAll(tasks.Select(t => t.ContinueWith(_ => { }))).WaitAsync(NoDeadlock);
    }

    // ------------------------------------------------------------- ADV-FR-04: liste

    [Fact]
    public async Task ADV_FR_04_advisor_lists_only_pending_approval_requests_of_assigned_students()
    {
        int advisor = NextUser(), other = NextUser(), manager = NextUser(), s1 = NextUser(), s2 = NextUser(), s3 = NextUser();
        int course = await CourseAsync(), second = await CourseAsync();
        await AssignAsync(advisor, s1);
        await AssignAsync(advisor, s2, active: false); // geçmiş atama listeye girmez
        await AssignAsync(other, s2);
        await AssignAsync(advisor, s3);
        var visible = await RequestAsync(course, s1);
        await RequestAsync(second, s1, requiresApproval: false);                                   // yarım kalmış otomatik onay
        await RequestAsync(course, s3, status: EnrolmentRequestStatus.Rejected, decidedBy: advisor); // karara bağlanmış
        var othersRequest = await RequestAsync(course, s2);

        await using (var s = Open(advisor))
        {
            var mine = await s.Service.ListPendingAsync();
            Assert.Equal(visible, Assert.Single(mine).Id);
            Assert.Equal(visible, Assert.Single(await s.Service.ListPendingAsync(advisor)).Id);
            await Fails(() => s.Service.ListPendingAsync(other), 403, "forbidden");
            await Fails(() => s.Service.ListPendingAsync(0), 422, "invalid_user");
        }
        await using (var s = Open(other))
            Assert.Equal(othersRequest, Assert.Single(await s.Service.ListPendingAsync()).Id);
        await using (var s = Open(manager, [manager]))
        {
            Assert.Equal(othersRequest, Assert.Single(await s.Service.ListPendingAsync(other)).Id);
            // Site yöneticisi parametresiz listede bütün danışman onayı bekleyen talepleri görür; karara bağlanmış ve
            // yarım kalmış otomatik onay talepleri yine görünmez.
            var all = (await s.Service.ListPendingAsync()).Select(r => r.Id).ToList();
            Assert.Contains(visible, all);
            Assert.Contains(othersRequest, all);
            Assert.All(await s.Service.ListPendingAsync(), r =>
                Assert.True(r.Status == EnrolmentRequestStatus.Pending && r.RequiresAdvisorApproval));
        }
        await using (var s = Open(NextUser()))
            Assert.Empty(await s.Service.ListPendingAsync());
        await using (var s = Open(null))
            await Fails(() => s.Service.ListPendingAsync(), 401, "not_authenticated");
    }

    // ------------------------------------------------------------- ADV-FR-04, 05: karar ve kaydı

    [Fact]
    public async Task ADV_FR_04_ADV_FR_05_approval_enrols_via_command_and_records_decider_time_and_note()
    {
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync(max: 5);
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        await using var s = Open(advisor);
        var result = await s.Service.DecideAsync(id, Approve("  uygun  "));
        Assert.Equal(new EnrolmentRequestDecided(course, id, student, true, advisor),
            Assert.Single(await AdvTestEvents.ForCourseAsync(fixture, course)));

        Assert.Equal((EnrolmentRequestStatus.Approved, advisor, "uygun", 2L),
            (result.Status, result.DecidedByUserId!.Value, result.Reason!, result.Version));
        Assert.InRange(result.DecidedAt!.Value, before, DateTimeOffset.UtcNow.AddSeconds(1));
        var stored = await ReadAsync(id);
        Assert.Equal((result.Status, result.DecidedByUserId, result.DecidedAt, result.Reason, result.Version),
            (stored.Status, stored.DecidedByUserId, stored.DecidedAt, stored.Reason, stored.Version));
        var enrolment = await EnrolmentAsync(course, student);
        Assert.NotNull(enrolment);
        Assert.Equal(("Student", (int?)advisor), (enrolment.Role, enrolment.EnrolledBy)); // ADV-BR-01: kaydı yapan danışman
    }

    /// <summary>U-10: sabit sunucu saati; mikrosaniye altı kısım veritabanı hassasiyetine kırpılmalıdır.</summary>
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly DateTimeOffset ClockNow = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero).AddTicks(1_234_567);
    private static readonly DateTimeOffset ClockNowAtDatabasePrecision = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero).AddTicks(1_234_560);

    [Fact]
    public async Task ADV_BR_01_approval_records_the_deciding_advisor_and_EnrolledAt_from_the_same_TimeProvider_as_DecidedAt()
    {
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync(max: 5);
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);

        await using var s = Open(advisor, clock: new FixedClock(ClockNow));
        var result = await s.Service.DecideAsync(id, Approve());

        Assert.Equal((EnrolmentRequestStatus.Approved, ClockNowAtDatabasePrecision), (result.Status, result.DecidedAt!.Value));
        var enrolment = await EnrolmentAsync(course, student);
        Assert.NotNull(enrolment);
        Assert.Equal((advisor, ClockNowAtDatabasePrecision), (enrolment.EnrolledBy!.Value, enrolment.EnrolledAt!.Value));
    }

    [Fact]
    public async Task ADV_FR_05_reject_requires_a_reason_and_records_decider_time_and_reason()
    {
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync();
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);

        await using var s = Open(advisor);
        await Fails(() => s.Service.DecideAsync(id, Reject("   ")), 422, AdvErrorCodes.ReasonRequired);
        await AssertStillPendingAsync(id);

        var result = await s.Service.DecideAsync(id, Reject(" Ön koşul dersini önce alın. "));
        Assert.Equal((EnrolmentRequestStatus.Rejected, advisor, "Ön koşul dersini önce alın.", 2L),
            (result.Status, result.DecidedByUserId!.Value, result.Reason!, result.Version));
        Assert.Equal(result.DecidedAt, (await ReadAsync(id)).DecidedAt);
        Assert.Equal(new EnrolmentRequestDecided(course, id, student, false, advisor),
            Assert.Single(await AdvTestEvents.ForCourseAsync(fixture, course)));
        Assert.Null(await EnrolmentAsync(course, student));
    }

    [Fact]
    public async Task ADV_FR_04_approve_with_too_long_note_returns_422_and_does_not_enrol()
    {
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync();
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);
        var tooLong = new string('a', AdvDbContext.ReasonMaxLength + 1);

        await using var s = Open(advisor);
        await Fails(() => s.Service.DecideAsync(id, Approve(tooLong)), 422, AdvAdvisorDecisionService.ReasonTooLong);
        await Fails(() => s.Service.DecideAsync(id, Reject(tooLong)), 422, AdvAdvisorDecisionService.ReasonTooLong);
        await AssertStillPendingAsync(id);
        Assert.Null(await EnrolmentAsync(course, student));
    }

    // ------------------------------------------------------------- ADV-NFR-01: yetki

    [Fact]
    public async Task ADV_NFR_01_only_the_assigned_advisor_or_a_site_manager_can_decide()
    {
        int advisor = NextUser(), other = NextUser(), manager = NextUser(), student = NextUser(), course = await CourseAsync();
        await AssignAsync(advisor, student);
        await AssignAsync(other, NextUser());
        var id = await RequestAsync(course, student);

        await using (var s = Open(null))
            await Fails(() => s.Service.DecideAsync(id, Approve()), 401, "not_authenticated");
        await using (var s = Open(other))
            await Fails(() => s.Service.DecideAsync(id, Approve()), 403, "forbidden");
        await using (var s = Open(student)) // öğrenci kendi talebine karar veremez
            await Fails(() => s.Service.DecideAsync(id, Approve()), 403, "forbidden");
        await using (var s = Open(other))
            await Fails(() => s.Service.DecideAsync(int.MaxValue, Approve()), 404, "not_found");
        await AssertStillPendingAsync(id);
        Assert.Null(await EnrolmentAsync(course, student));

        await using (var s = Open(manager, [manager]))
            Assert.Equal(manager, (await s.Service.DecideAsync(id, Approve())).DecidedByUserId);
        Assert.NotNull(await EnrolmentAsync(course, student));
    }

    [Fact]
    public async Task ADV_NFR_01_auto_approval_pending_request_cannot_be_decided_and_keeps_its_version()
    {
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync();
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student, requiresApproval: false);

        await using var s = Open(advisor);
        await Fails(() => s.Service.DecideAsync(id, Approve()), 409, AdvErrorCodes.RequestNotPending);
        await Fails(() => s.Service.DecideAsync(id, Reject("hayır")), 409, AdvErrorCodes.RequestNotPending);
        await AssertStillPendingAsync(id);
    }

    [Fact]
    public async Task ADV_FR_04_stale_version_and_already_decided_requests_are_rejected_with_409()
    {
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync();
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);

        await using var s = Open(advisor);
        await Fails(() => s.Service.DecideAsync(id, Approve(version: 7)), 409, "version_conflict");
        var decided = await s.Service.DecideAsync(id, Reject("kontenjan planı"));
        await Fails(() => s.Service.DecideAsync(id, Approve(version: decided.Version)), 409, AdvErrorCodes.RequestNotPending);
        Assert.Equal(EnrolmentRequestStatus.Rejected, (await ReadAsync(id)).Status);
    }

    // ------------------------------------------------------------- K7 ve kontenjan (ADV-FR-06 ile birlikte)

    [Fact]
    public async Task ADV_FR_04_K7_approval_rechecks_hard_prerequisite_and_keeps_request_pending()
    {
        int advisor = NextUser(), student = NextUser(), basics = await CourseAsync(name: "HiddenK7Course", visible: false), course = await CourseAsync();
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);
        await using (var adv = fixture.CreateAdvContext())
        {
            adv.PrerequisiteRules.Add(new() { CourseId = course, RequiredCourseId = basics, Kind = PrerequisiteKind.Hard, Note = "HiddenK7Note", Version = 1 });
            await adv.SaveChangesAsync();
        }

        await using var s = Open(advisor);
        var error = await Fails(() => s.Service.DecideAsync(id, Approve()), 409, AdvErrorCodes.PrerequisiteNoLongerMet);
        Assert.Equal("A required prerequisite is no longer met; the request remains pending.", error.Message);
        await AssertStillPendingAsync(id);
        Assert.Null(await EnrolmentAsync(course, student));

        await using (var adv = fixture.CreateAdvContext())
        {
            adv.CompletedCourses.Add(new() { StudentUserId = student, CourseId = basics, CompletedAt = DateTimeOffset.UtcNow, Source = CompletionSource.Manual });
            await adv.SaveChangesAsync();
        }
        // Aynı kapsamda yeniden deneme: başarısız karardan izlenen eski varlık kalmamalı.
        Assert.Equal(EnrolmentRequestStatus.Approved, (await s.Service.DecideAsync(id, Approve())).Status);
    }

    [Fact]
    public async Task ADV_FR_06_full_course_or_conflicting_enrolment_returns_409_and_request_stays_pending()
    {
        int advisor = NextUser(), student = NextUser(), suspended = NextUser(), full = await CourseAsync(max: 1), course = await CourseAsync();
        await AssignAsync(advisor, student);
        await AssignAsync(advisor, suspended);
        await EnrolAsync(full, NextUser());
        await EnrolAsync(course, suspended, suspended: true);
        var fullId = await RequestAsync(full, student);
        var conflictId = await RequestAsync(course, suspended);

        await using var s = Open(advisor);
        await Fails(() => s.Service.DecideAsync(fullId, Approve()), 409, AdvErrorCodes.CourseFull);
        await Fails(() => s.Service.DecideAsync(conflictId, Approve()), 409, AdvErrorCodes.EnrolmentConflict);
        await AssertStillPendingAsync(fullId);
        await AssertStillPendingAsync(conflictId);
        Assert.Equal(1, await StudentCountAsync(full));
    }

    [Fact]
    public async Task ADV_FR_05_reject_is_refused_when_student_is_already_an_active_student()
    {
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync();
        await AssignAsync(advisor, student);
        await EnrolAsync(course, student);
        var id = await RequestAsync(course, student);

        await using var s = Open(advisor);
        await Fails(() => s.Service.DecideAsync(id, Reject("geç kaldı")), 409, AdvErrorCodes.AlreadyEnrolled);
        await AssertStillPendingAsync(id);
        // Onay ise AlreadyActiveStudent ile talebi tamamlar (§6).
        Assert.Equal(EnrolmentRequestStatus.Approved, (await s.Service.DecideAsync(id, Approve())).Status);
    }

    [Fact]
    public async Task Publication_failure_rolls_back_decision_and_event_then_reapproval_publishes_once()
    {
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync();
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);
        await using (var failed = Open(advisor, failAfterWrite: true))
            await Assert.ThrowsAsync<AdvTestEvents.WriteFailure>(() => failed.Service.DecideAsync(id, Approve()));
        await AssertStillPendingAsync(id);
        Assert.Empty(await AdvTestEvents.ForCourseAsync(fixture, course));

        await using var retry = Open(advisor);
        await retry.Service.DecideAsync(id, Approve());
        Assert.Equal(1, await StudentCountAsync(course));
        Assert.Equal(new EnrolmentRequestDecided(course, id, student, true, advisor),
            Assert.Single(await AdvTestEvents.ForCourseAsync(fixture, course)));
    }

    [Fact]
    public async Task ADV_FR_04_partial_failure_keeps_request_pending_and_reapproval_completes_it()
    {
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync(max: 3);
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);

        await using (var s = Open(advisor, wrap: inner => new FailAfterCommand(inner)))
            await Assert.ThrowsAsync<InvalidOperationException>(() => s.Service.DecideAsync(id, Approve()));
        await AssertStillPendingAsync(id);
        Assert.NotNull(await EnrolmentAsync(course, student)); // CRS commit edildi, ADV edilmedi

        await using (var s = Open(advisor))
            await Fails(() => s.Service.DecideAsync(id, Reject("vazgeçtim")), 409, AdvErrorCodes.AlreadyEnrolled);
        await using (var s = Open(advisor))
            Assert.Equal(EnrolmentRequestStatus.Approved, (await s.Service.DecideAsync(id, Approve())).Status);
        Assert.Equal(1, await StudentCountAsync(course));
    }

    // ------------------------------------------------------------- eşzamanlılık (K1)

    [Fact]
    public async Task ADV_FR_06_two_concurrent_approvals_for_the_last_seat_enrol_exactly_one()
    {
        int advisor = NextUser(), s1 = NextUser(), s2 = NextUser(), course = await CourseAsync(max: 2);
        await AssignAsync(advisor, s1);
        await AssignAsync(advisor, s2);
        await EnrolAsync(course, NextUser()); // tek boş yer kaldı
        int r1 = await RequestAsync(course, s1), r2 = await RequestAsync(course, s2);
        await using Scope a = Open(advisor), b = Open(advisor);

        Task<EnrolmentRequestInfo>[] decisions = [];
        await HoldCapacityLockUntilAsync(course, waiters: 2, () =>
        {
            decisions = [a.Service.DecideAsync(r1, Approve()), b.Service.DecideAsync(r2, Approve())];
            return decisions;
        });

        var succeeded = decisions.Where(t => t.IsCompletedSuccessfully).ToList();
        var failed = decisions.Where(t => t.IsFaulted).ToList();
        Assert.Single(succeeded);
        var error = Assert.IsType<AppException>(Assert.Single(failed).Exception!.InnerException);
        Assert.Equal((409, AdvErrorCodes.CourseFull), (error.StatusCode, error.Code));
        Assert.Equal(2, await StudentCountAsync(course));
        var states = new[] { (await ReadAsync(r1)).Status, (await ReadAsync(r2)).Status }.Order().ToArray();
        Assert.Equal([EnrolmentRequestStatus.Pending, EnrolmentRequestStatus.Approved], states);
    }

    [Fact]
    public async Task ADV_FR_06_approval_racing_a_manual_enrolment_finishes_without_deadlock_and_never_exceeds_capacity()
    {
        int advisor = NextUser(), student = NextUser(), manual = NextUser(), teacher = NextUser(), course = await CourseAsync(max: 1);
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);
        await using var a = Open(advisor);
        await using var crs = fixture.CreateContext();
        await using var adv = fixture.CreateAdvContext();
        var manualPath = new CrsService(crs, new AdvStudentCapacityGate(adv, crs));

        Task<EnrolmentRequestInfo> approval = Task.FromResult<EnrolmentRequestInfo>(null!);
        await HoldCapacityLockUntilAsync(course, waiters: 2, () =>
        {
            approval = a.Service.DecideAsync(id, Approve());
            var enrol = manualPath.EnrolAsync(new CourseEnrolment { CourseId = course, UserId = manual, Role = "Student" }, teacher);
            return [approval, enrol];
        });

        Assert.NotNull(await EnrolmentAsync(course, manual)); // yetkili elle kayıt (K3) her durumda yazılır
        if (approval.IsCompletedSuccessfully)
        {
            // Onay önce: kontenjan dolmadan kaydetti; elle kayıt K3 ile aştı.
            Assert.Equal(EnrolmentRequestStatus.Approved, (await ReadAsync(id)).Status);
            Assert.Equal(2, await StudentCountAsync(course));
        }
        else
        {
            // Elle kayıt önce: onay dolu kontenjanı aşmadı, talep beklemede.
            var error = Assert.IsType<AppException>(approval.Exception!.InnerException);
            Assert.Equal((409, AdvErrorCodes.CourseFull), (error.StatusCode, error.Code));
            await AssertStillPendingAsync(id);
            Assert.Equal(1, await StudentCountAsync(course));
        }
    }

    [Fact]
    public async Task ADV_FR_04_two_concurrent_decisions_on_the_same_request_apply_only_one()
    {
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync(max: 5);
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);
        await using Scope a = Open(advisor), b = Open(advisor);

        var both = new[] { a.Service.DecideAsync(id, Approve()), b.Service.DecideAsync(id, Reject("hayır")) };
        await Task.WhenAll(both.Select(t => t.ContinueWith(_ => { }))).WaitAsync(NoDeadlock);

        var winner = Assert.Single(both, t => t.IsCompletedSuccessfully).Result;
        var error = Assert.IsType<AppException>(Assert.Single(both, t => t.IsFaulted).Exception!.InnerException);
        Assert.Equal((409, "version_conflict"), (error.StatusCode, error.Code));
        Assert.Equal(winner.Status, (await ReadAsync(id)).Status);
        Assert.Equal(new EnrolmentRequestDecided(course, id, student, winner.Status == EnrolmentRequestStatus.Approved, advisor),
            Assert.Single(await AdvTestEvents.ForCourseAsync(fixture, course)));
        Assert.Equal(winner.Status == EnrolmentRequestStatus.Approved ? 1 : 0, await StudentCountAsync(course));
    }
    // ------------------------------------------------------------- ADV-NFR-01: liste sorgu sayısı (altıncı sözleşme)

    [Fact]
    public async Task ADV_NFR_01_pending_list_reads_advisees_once_without_per_student_queries()
    {
        int advisor = NextUser(), other = NextUser();
        var course = await CourseAsync();
        var students = Enumerable.Range(0, 4).Select(_ => NextUser()).ToArray();
        var expected = new List<int>();
        foreach (var student in students)
        {
            await AssignAsync(advisor, student);
            expected.Add(await RequestAsync(course, student));
        }
        var foreign = NextUser();
        await AssignAsync(other, foreign);
        await RequestAsync(course, foreign);

        CountingAdvisors? counter = null;
        await using var s = Open(advisor, wrapAdvisors: inner => counter = new CountingAdvisors(inner));
        var listed = (await s.Service.ListPendingAsync()).Select(r => r.Id).ToList();

        Assert.Equal(expected, listed);
        Assert.Equal((1, 0), (counter!.AdviseeCalls, counter.FindCalls));
    }

    // ------------------------------------------------------------- U-8: silinmiş ders (ADV-FR-04, 05)

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ADV_FR_04_approve_waits_for_course_deletion_and_returns_409_when_it_commits(bool commit)
    {
        using var timeout = new CancellationTokenSource(NoDeadlock * 2);
        var ct = timeout.Token;
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync(max: 5);
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);
        await using var deletion = await DeletionHold.StartAsync(fixture, course, ct);

        await using var s = Open(advisor);
        var approve = s.Service.DecideAsync(id, Approve(), ct);
        await WaitForLifecycleWaiterAsync(course, ct);
        Assert.False(approve.IsCompleted);

        await deletion.FinishAsync(commit, ct);
        if (commit)
        {
            await Fails(() => approve.WaitAsync(ct), 409, AdvAdvisorDecisionService.CourseDeleted);
            await AssertStillPendingAsync(id);
            Assert.Null(await EnrolmentAsync(course, student));
        }
        else
        {
            Assert.Equal(EnrolmentRequestStatus.Approved, (await approve.WaitAsync(ct)).Status);
            Assert.NotNull(await EnrolmentAsync(course, student));
        }
    }

    [Fact]
    public async Task ADV_FR_05_reject_waits_for_course_deletion_and_keeps_the_request_pending()
    {
        using var timeout = new CancellationTokenSource(NoDeadlock * 2);
        var ct = timeout.Token;
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync();
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);
        await using var deletion = await DeletionHold.StartAsync(fixture, course, ct);

        await using var s = Open(advisor);
        var reject = s.Service.DecideAsync(id, Reject("uygun değil"), ct);
        await WaitForLifecycleWaiterAsync(course, ct);
        Assert.False(reject.IsCompleted);

        await deletion.FinishAsync(commit: true, ct);
        await Fails(() => reject.WaitAsync(ct), 409, AdvAdvisorDecisionService.CourseDeleted);
        await AssertStillPendingAsync(id);
        Assert.Null((await ReadAsync(id)).Reason);
    }

    [Theory]
    [InlineData(AdvisorDecision.Approve)]
    [InlineData(AdvisorDecision.Reject)]
    public async Task ADV_FR_04_decision_on_a_course_with_a_pending_deletion_job_returns_409(AdvisorDecision kind)
    {
        int advisor = NextUser(), student = NextUser(), course = await CourseAsync();
        await AssignAsync(advisor, student);
        var id = await RequestAsync(course, student);
        await using (var db = fixture.CreateContext())
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO crs_course_deletion_jobs ("Id", "CourseId", "State") VALUES ({Guid.NewGuid()}, {course}, 1)
                """);

        await using var s = Open(advisor);
        var decision = kind == AdvisorDecision.Approve ? Approve() : Reject("ders kapanıyor");
        await Fails(() => s.Service.DecideAsync(id, decision), 409, AdvAdvisorDecisionService.CourseDeleted);
        Assert.Empty(await AdvTestEvents.ForCourseAsync(fixture, course));
        await AssertStillPendingAsync(id);
        Assert.Null(await EnrolmentAsync(course, student));
    }

    /// <summary>
    /// CRS silmesinin korunan bölümünü taklit eder (Sinem'in <c>AdvLifecycleWritePathsTests</c> yardımcısının kopyası):
    /// K1 (ADV) ve yaşam döngüsü (CRS) alınır, ders satırı silinir, ADV oturumu sonlandırılır (K1 bırakılır), CRS
    /// transaction'ı yaşam döngüsü kilidiyle açık kalır. Karar talep kilidini ve K1'i alır, yaşam döngüsünde bekler.
    /// </summary>
    private sealed class DeletionHold : IAsyncDisposable
    {
        private AdvDbContext _adv = null!;
        private CrsDbContext _crs = null!;
        private Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction _advTx = null!;
        private Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction _crsTx = null!;
        private bool _finished;

        public static async Task<DeletionHold> StartAsync(CrsPostgresFixture fixture, int courseId, CancellationToken ct)
        {
            var hold = new DeletionHold { _adv = fixture.CreateAdvContext(), _crs = fixture.CreateContext() };
            hold._advTx = await hold._adv.Database.BeginTransactionAsync(ct);
            hold._crsTx = await hold._crs.Database.BeginTransactionAsync(ct);
            await AdvCourseLifecycleLock.AcquireForDeletionAsync(hold._adv, hold._crs, courseId, ct);
            await hold._crs.Database.ExecuteSqlAsync($"""DELETE FROM crs_courses WHERE "Id" = {courseId}""", ct);
            var pid = await hold._adv.Database.SqlQuery<int>($"""SELECT pg_backend_pid() AS "Value" """).SingleAsync(ct);
            await using var admin = await OpenAdminAsync(fixture, ct);
            await using var terminate = new NpgsqlCommand("SELECT pg_terminate_backend($1, 5000)", admin);
            terminate.Parameters.AddWithValue(pid);
            Assert.True(Assert.IsType<bool>(await terminate.ExecuteScalarAsync(ct)));
            return hold;
        }

        public async Task FinishAsync(bool commit, CancellationToken ct)
        {
            _finished = true;
            if (commit) await _crsTx.CommitAsync(ct);
            else await _crsTx.RollbackAsync(ct);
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
            catch (Exception)
            {
                // ADV oturumu bilerek sonlandırıldı.
            }
        }
    }

    private static async Task<NpgsqlConnection> OpenAdminAsync(CrsPostgresFixture fixture, CancellationToken ct)
    {
        await using var db = fixture.CreateContext();
        var connection = new NpgsqlConnection(db.Database.GetConnectionString());
        await connection.OpenAsync(ct);
        return connection;
    }

    /// <summary>Bir oturum dersin yaşam döngüsü kilidini bekleyene kadar döner (iki tamsayılı anahtar: objsubid = 2).</summary>
    private async Task WaitForLifecycleWaiterAsync(int courseId, CancellationToken ct)
    {
        await using var admin = await OpenAdminAsync(fixture, ct);
        await using var query = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM pg_locks WHERE locktype = 'advisory' AND NOT granted
                    AND classid::bigint = $1 AND objid::bigint = $2 AND objsubid = 2
            )
            """, admin);
        query.Parameters.AddWithValue((long)AdvCourseLifecycleLock.Namespace);
        query.Parameters.AddWithValue((long)courseId);
        while (!(bool)(await query.ExecuteScalarAsync(ct))!)
            await Task.Delay(TimeSpan.FromMilliseconds(25), ct);
    }
}
