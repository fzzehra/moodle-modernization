using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.Courses;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): ADV 1 gerçek servisleri (sözleşme §5.1, §5.2, §5.5, §6) gerçek PostgreSQL'de.
/// Her kapsam DI'deki gibi tek ADV ve tek CRS bağlamını paylaşır; eşzamanlı akışlar ayrı kapsamlardır.
/// </summary>
public sealed class AdvServicesPostgresTests(CrsPostgresFixture fixture) : IClassFixture<CrsPostgresFixture>
{
    private static readonly TimeSpan NoDeadlock = TimeSpan.FromSeconds(20);
    private static int _nextUser = 70_000;
    private static int NextUser() => Interlocked.Increment(ref _nextUser);

    private sealed class TestUser(int? id) : ICurrentUser
    {
        public bool IsAuthenticated => id is not null;
        public int? UserId => id;
        public string? Username => id?.ToString();
    }

    /// <summary>adv.request.decide site bağlamında yalnızca site yöneticisine açıktır (CapabilityRules varsayılanı).</summary>
    private sealed class TestPolicy(params int[] managers) : IAccessPolicy
    {
        public Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default) =>
            Task.FromResult(capability == CapabilityRules.AdvRequestDecide && managers.Contains(userId));
    }

    private sealed class ThrowingCommand : ICourseEnrolmentCommand
    {
        public Task<StudentEnrolmentResult> EnrolStudentAsync(StudentEnrolmentCommand command, CancellationToken ct = default) =>
            throw new InvalidOperationException("CRS geçici hata");
    }

    /// <summary>ADV kilidini almadan hemen önce bir kez <paramref name="before"/>'ı çalıştırır (yarışı deterministik kurar).</summary>
    private sealed class BeforeLockGate(IStudentCapacityGate inner, Func<Task> before) : IStudentCapacityGate
    {
        private Func<Task>? _before = before;

        public async Task<T> RunAsync<T>(int courseId, Func<int?, Task<T>> write, CancellationToken ct = default)
        {
            if (Interlocked.Exchange(ref _before, null) is { } action)
                await action();
            return await inner.RunAsync(courseId, write, ct);
        }
    }

    private sealed class Scope : IAsyncDisposable
    {
        public required AdvDbContext Adv { get; init; }
        public required CrsDbContext Crs { get; init; }
        public required AdvEnrolmentRequestService Service { get; init; }
        public async ValueTask DisposeAsync() { await Adv.DisposeAsync(); await Crs.DisposeAsync(); }
    }

    private Scope Open(int? user, int[]? managers = null, ICourseEnrolmentCommand? command = null,
        Func<Task>? beforeLock = null)
    {
        var adv = fixture.CreateAdvContext();
        var crs = fixture.CreateContext();
        var service = new AdvEnrolmentRequestService(new TestUser(user), new TestPolicy(managers ?? []), adv, crs,
            new CrsService(crs), new AdvPrerequisiteQuery(adv, crs), new AdvCapacityQuery(adv, crs), new AdvAdvisorAssignmentQuery(adv),
            beforeLock is null ? new AdvStudentCapacityGate(adv, crs) : new BeforeLockGate(new AdvStudentCapacityGate(adv, crs), beforeLock),
            command ?? new CrsCourseEnrolmentCommand(crs));
        return new Scope { Adv = adv, Crs = crs, Service = service };
    }

    private async Task<int> CourseAsync(string name = "ADV dersi", bool visible = true, int? max = null, bool approval = false)
    {
        await using var db = fixture.CreateContext();
        var category = new CourseCategory { Name = "ADV1 " + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var course = new Course { CategoryId = category.Id, FullName = name, ShortName = "A1-" + Guid.NewGuid().ToString("N")[..12], Visible = visible };
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        if (max is not null || approval)
        {
            await using var adv = fixture.CreateAdvContext();
            adv.CourseCapacities.Add(new() { CourseId = course.Id, MaxActiveStudents = max, RequiresAdvisorApproval = approval, Version = 1 });
            await adv.SaveChangesAsync();
        }
        return course.Id;
    }

    private async Task AdvAsync(Action<AdvDbContext> seed)
    {
        await using var adv = fixture.CreateAdvContext();
        seed(adv);
        await adv.SaveChangesAsync();
    }

    private async Task<int> EnrolAsync(int courseId, int userId, string role = "Student", bool suspended = false,
        DateTimeOffset? startsAt = null, DateTimeOffset? endsAt = null)
    {
        await using var db = fixture.CreateContext();
        var e = new CourseEnrolment { CourseId = courseId, UserId = userId, Role = role, Suspended = suspended, StartsAt = startsAt, EndsAt = endsAt };
        db.Enrolments.Add(e);
        await db.SaveChangesAsync();
        return e.Id;
    }

    /// <summary>Bir oturum adv_enrolment_requests satır kilidini (FOR UPDATE) bekleyene ya da <paramref name="task"/> bitene kadar döner.</summary>
    private async Task WaitForRequestRowLockWaiterAsync(Task task)
    {
        await using var db = fixture.CreateContext();
        await using var admin = new Npgsql.NpgsqlConnection(db.Database.GetConnectionString());
        await admin.OpenAsync();
        await using var query = new Npgsql.NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM pg_stat_activity
                WHERE wait_event_type = 'Lock' AND query LIKE '%adv_enrolment_requests%FOR UPDATE%'
            )
            """, admin);
        using var timeout = new CancellationTokenSource(NoDeadlock);
        while (!task.IsCompleted && !(bool)(await query.ExecuteScalarAsync(timeout.Token))!)
            await Task.Delay(TimeSpan.FromMilliseconds(25), timeout.Token);
    }

    private static async Task<AppException> Fails(Func<Task> action, int status, string code)
    {
        var error = await Assert.ThrowsAsync<AppException>(action);
        Assert.Equal((status, code), (error.StatusCode, error.Code));
        return error;
    }

    // ------------------------------------------------------------- IPrerequisiteQuery

    [Fact]
    public async Task Prerequisite_query_evaluates_direct_rules_against_completed_courses()
    {
        int basics = await CourseAsync("Temeller"), soft = await CourseAsync("Önerilen"), target = await CourseAsync("Hedef");
        var student = NextUser();
        await AdvAsync(a => a.PrerequisiteRules.AddRange(
            new PrerequisiteRule { CourseId = target, RequiredCourseId = basics, Kind = PrerequisiteKind.Hard, Note = "zorunlu", Version = 1 },
            new PrerequisiteRule { CourseId = target, RequiredCourseId = soft, Kind = PrerequisiteKind.Soft, Version = 1 }));
        await using var s = Open(student);
        var query = new AdvPrerequisiteQuery(s.Adv, s.Crs);

        var rules = await query.ListRulesAsync(target);
        Assert.Equal([basics, soft], rules.Select(r => r.RequiredCourseId).Order());
        Assert.Equal(2, (await query.ListRulesAsync([target, target, basics])).Count);

        var before = await query.EvaluateAsync(student, target);
        Assert.False(before.HardSatisfied);
        Assert.Equal(basics, Assert.Single(before.UnmetHard).RequiredCourseId);
        Assert.Equal(soft, Assert.Single(before.UnmetSoft).RequiredCourseId);

        await AdvAsync(a => a.CompletedCourses.Add(new() { StudentUserId = student, CourseId = basics, CompletedAt = DateTimeOffset.UtcNow, Source = CompletionSource.Manual }));
        var after = await query.EvaluateAsync(student, target);
        Assert.True(after.HardSatisfied);                               // yumuşak kısıt uygunluğu etkilemez
        Assert.Single(after.UnmetSoft);
        Assert.Equal(basics, Assert.Single(await query.ListCompletedCoursesAsync(student)).CourseId);

        // Toplu: her benzersiz ders için bir sonuç, bilinmeyen dahil (sıra korunur).
        var batch = await query.EvaluateAsync(student, [target, int.MaxValue, target, basics]);
        Assert.Equal([(target, PrerequisiteEvaluationStatus.Evaluated), (int.MaxValue, PrerequisiteEvaluationStatus.CourseNotFound),
            (basics, PrerequisiteEvaluationStatus.Evaluated)], batch.Select(e => (e.CourseId, e.Status)));
        Assert.False(batch[1].HardSatisfied);

        await Fails(() => query.EvaluateAsync(0, target), 422, "invalid_user");
        await Fails(() => query.ListCompletedCoursesAsync(-1), 422, "invalid_user");
    }

    // ------------------------------------------------------------- ICapacityQuery, IAdvisorAssignmentQuery

    [Fact]
    public async Task Capacity_query_counts_capacity_students_including_future_dated_and_omits_unknown_courses()
    {
        int limited = await CourseAsync(max: 2), open = await CourseAsync();
        var now = DateTimeOffset.UtcNow;
        await EnrolAsync(limited, NextUser());
        await EnrolAsync(limited, NextUser(), role: "Teacher");
        await EnrolAsync(limited, NextUser(), suspended: true);
        await EnrolAsync(limited, NextUser(), endsAt: now.AddDays(-1));
        await EnrolAsync(limited, NextUser(), startsAt: now.AddDays(5));  // K2 (güncel): ileri tarihli Student sayılır
        await using var s = Open(NextUser());
        var query = new AdvCapacityQuery(s.Adv, s.Crs);

        var info = (await query.GetAsync(limited))!;
        Assert.Equal((2, 2, true, (int?)0), (info.MaxActiveStudents!.Value, info.ActiveStudents, info.IsFull, info.Remaining));
        Assert.Equal((null, 0), ((await query.GetAsync(open))!.MaxActiveStudents, (await query.GetAsync(open))!.ActiveStudents));
        Assert.Null(await query.GetAsync(int.MaxValue));
        Assert.Equal([limited, open], (await query.GetAsync([limited, int.MaxValue, open, limited])).Select(c => c.CourseId));

        await EnrolAsync(limited, NextUser());
        Assert.Equal(3, (await query.GetAsync(limited))!.ActiveStudents);
    }

    [Fact]
    public async Task Advisor_query_returns_only_the_active_assignment()
    {
        int student = NextUser(), former = NextUser(), current = NextUser();
        await using var s = Open(student);
        var query = new AdvAdvisorAssignmentQuery(s.Adv);
        Assert.Null(await query.FindActiveAdvisorIdAsync(student));

        await AdvAsync(a => a.AdvisorAssignments.AddRange(
            new AdvisorAssignment { AdvisorUserId = former, StudentUserId = student, AssignedAt = DateTimeOffset.UtcNow.AddYears(-1), Active = false },
            new AdvisorAssignment { AdvisorUserId = current, StudentUserId = student, AssignedAt = DateTimeOffset.UtcNow, Active = true }));
        Assert.Equal(current, await query.FindActiveAdvisorIdAsync(student));
        Assert.Null(await query.FindActiveAdvisorIdAsync(0));
    }

    [Fact]
    public async Task Advisee_query_returns_only_students_of_active_assignments_in_ascending_order()
    {
        int advisor = NextUser(), other = NextUser();
        int first = NextUser(), second = NextUser(), moved = NextUser(), past = NextUser(), foreign = NextUser();
        await using var s = Open(advisor);
        var query = new AdvAdvisorAssignmentQuery(s.Adv);
        Assert.Empty(await query.GetAdviseeIdsAsync(advisor));

        var now = DateTimeOffset.UtcNow;
        await AdvAsync(a => a.AdvisorAssignments.AddRange(
            new AdvisorAssignment { AdvisorUserId = advisor, StudentUserId = second, AssignedAt = now, Active = true },
            new AdvisorAssignment { AdvisorUserId = advisor, StudentUserId = first, AssignedAt = now, Active = true },
            // Öğrenci başka danışmana geçti: eski atama pasif, etkin atama diğer danışmanda.
            new AdvisorAssignment { AdvisorUserId = advisor, StudentUserId = moved, AssignedAt = now.AddYears(-1), Active = false },
            new AdvisorAssignment { AdvisorUserId = other, StudentUserId = moved, AssignedAt = now, Active = true },
            // Etkin ataması kalmamış öğrenci.
            new AdvisorAssignment { AdvisorUserId = advisor, StudentUserId = past, AssignedAt = now.AddYears(-2), Active = false },
            new AdvisorAssignment { AdvisorUserId = other, StudentUserId = foreign, AssignedAt = now, Active = true }));

        Assert.Equal([first, second], await query.GetAdviseeIdsAsync(advisor));
        Assert.Equal([moved, foreign], await query.GetAdviseeIdsAsync(other));
        Assert.Empty(await query.GetAdviseeIdsAsync(first));       // öğrenci danışman değildir
        Assert.Empty(await query.GetAdviseeIdsAsync(0));
        Assert.Empty(await query.GetAdviseeIdsAsync(-1));

        // İki sorgu aynı veriden tutarlı yanıt verir.
        foreach (var student in await query.GetAdviseeIdsAsync(advisor))
            Assert.Equal(advisor, await query.FindActiveAdvisorIdAsync(student));
        Assert.Null(await query.FindActiveAdvisorIdAsync(past));
    }

    // ------------------------------------------------------------- IEnrolmentRequestService

    [Fact]
    public async Task Submit_checks_session_and_course_visibility_first()
    {
        var hidden = await CourseAsync(visible: false);
        await using (var anonymous = Open(null))
        {
            await Fails(() => anonymous.Service.SubmitAsync(hidden), 401, "not_authenticated");
            await Fails(() => anonymous.Service.ListMineAsync(), 401, "not_authenticated");
        }
        await using var s = Open(NextUser());
        await Fails(() => s.Service.SubmitAsync(hidden), 404, "not_found");
        await Fails(() => s.Service.SubmitAsync(int.MaxValue), 404, "not_found");
        await Fails(() => s.Service.GetEligibilityAsync(hidden), 404, "not_found");
    }

    [Fact]
    public async Task Unmet_hard_prerequisite_is_422_naming_the_course_then_auto_approval_enrols_with_soft_warnings()
    {
        int basics = await CourseAsync("Programlamaya Giriş"), soft = await CourseAsync("Matematik"), target = await CourseAsync();
        var student = NextUser();
        await AdvAsync(a => a.PrerequisiteRules.AddRange(
            new PrerequisiteRule { CourseId = target, RequiredCourseId = basics, Kind = PrerequisiteKind.Hard, Version = 1 },
            new PrerequisiteRule { CourseId = target, RequiredCourseId = soft, Kind = PrerequisiteKind.Soft, Version = 1 }));

        await using (var s = Open(student))
        {
            var error = await Fails(() => s.Service.SubmitAsync(target), 422, AdvErrorCodes.PrerequisiteNotMet);
            Assert.Contains("Programlamaya Giriş", error.Message);
            Assert.Empty(await s.Service.ListMineAsync());              // talep oluşturulmaz
            Assert.False((await s.Service.GetEligibilityAsync(target)).CanSubmit);
        }

        await AdvAsync(a => a.CompletedCourses.Add(new() { StudentUserId = student, CourseId = basics, CompletedAt = DateTimeOffset.UtcNow, Source = CompletionSource.MoodleImport }));
        await using (var s = Open(student))
        {
            var result = await s.Service.SubmitAsync(target);
            Assert.Equal((EnrolmentRequestStatus.AutoApproved, false, (int?)null, 2L),
                (result.Request.Status, result.Request.RequiresAdvisorApproval, result.Request.DecidedByUserId, result.Request.Version));
            Assert.NotNull(result.Request.DecidedAt);
            Assert.Equal(soft, Assert.Single(result.SoftWarnings).RequiredCourseId);
            var enrolment = await s.Crs.Enrolments.AsNoTracking().SingleAsync(e => e.CourseId == target && e.UserId == student);
            Assert.Equal(("Student", (int?)student), (enrolment.Role, enrolment.EnrolledBy));   // ADV-BR-01
            await Fails(() => s.Service.SubmitAsync(target), 409, AdvErrorCodes.AlreadyEnrolled);
            Assert.True((await s.Service.GetEligibilityAsync(target)).AlreadyActiveStudent);
        }
    }

    [Fact]
    public async Task K5_Course_requiring_approval_creates_one_pending_request_and_no_enrolment()
    {
        var course = await CourseAsync(approval: true);
        var student = NextUser();
        await using var s = Open(student);

        // Eşzamanlı iki gönderim: kısmi benzersiz indeks tek Pending'e izin verir.
        await using var other = Open(student);
        var attempts = await Task.WhenAll(Capture(() => s.Service.SubmitAsync(course)), Capture(() => other.Service.SubmitAsync(course)));
        var created = Assert.Single(attempts, a => a.Result is not null).Result!;
        Assert.Equal(AdvErrorCodes.RequestPending, Assert.Single(attempts, a => a.Error is not null).Error!.Code);

        Assert.Equal((EnrolmentRequestStatus.Pending, true, 1L), (created.Request.Status, created.Request.RequiresAdvisorApproval, created.Request.Version));
        Assert.False(await s.Crs.Enrolments.AnyAsync(e => e.CourseId == course && e.UserId == student));
        Assert.Equal(created.Request.Id, (await s.Service.GetEligibilityAsync(course)).PendingRequest!.Id);
        await Fails(() => s.Service.SubmitAsync(course), 409, AdvErrorCodes.RequestPending);
    }

    [Fact]
    public async Task Existing_enrolments_and_full_course_are_reported_in_contract_order()
    {
        var course = await CourseAsync(max: 1);
        int suspended = NextUser(), teacher = NextUser(), late = NextUser();
        await EnrolAsync(course, suspended, suspended: true);
        await EnrolAsync(course, teacher, role: "Teacher");
        await using (var s = Open(suspended)) await Fails(() => s.Service.SubmitAsync(course), 409, AdvErrorCodes.EnrolmentConflict);
        await using (var s = Open(teacher)) await Fails(() => s.Service.SubmitAsync(course), 409, AdvErrorCodes.EnrolmentConflict);

        await EnrolAsync(course, NextUser());
        await using (var s = Open(late))
        {
            await Fails(() => s.Service.SubmitAsync(course), 409, AdvErrorCodes.CourseFull);
            Assert.Empty(await s.Service.ListMineAsync());
        }
    }

    [Fact]
    public async Task K1_Concurrent_auto_approvals_fill_exactly_the_capacity_and_leave_no_pending_rows()
    {
        var course = await CourseAsync(max: 2);
        var students = Enumerable.Range(0, 8).Select(_ => NextUser()).ToArray();
        var attempts = await Task.WhenAll(students.Select(id => Task.Run(async () =>
        {
            await using var s = Open(id);
            return await Capture(() => s.Service.SubmitAsync(course));
        }))).WaitAsync(NoDeadlock);

        Assert.Equal(2, attempts.Count(a => a.Result?.Request.Status == EnrolmentRequestStatus.AutoApproved));
        Assert.All(attempts.Where(a => a.Error is not null), a => Assert.Equal(AdvErrorCodes.CourseFull, a.Error!.Code));
        await using var check = Open(students[0]);
        Assert.Equal(2, await check.Crs.Enrolments.CountAsync(e => e.CourseId == course && e.Role == "Student"));
        Assert.False(await check.Adv.EnrolmentRequests.AnyAsync(r => r.CourseId == course && r.Status == EnrolmentRequestStatus.Pending));
        Assert.Equal(2, await check.Adv.EnrolmentRequests.CountAsync(r => r.CourseId == course));
    }

    [Fact]
    public async Task Half_finished_auto_approval_is_completed_and_failed_command_leaves_no_blocking_row()
    {
        var course = await CourseAsync();
        var student = NextUser();
        await AdvAsync(a => a.EnrolmentRequests.Add(new EnrolmentRequest
        {
            CourseId = course, StudentUserId = student, Status = EnrolmentRequestStatus.Pending, RequiresAdvisorApproval = false,
            CreatedAt = DateTimeOffset.UtcNow, Version = 1,
        }));
        await EnrolAsync(course, student);
        await using (var s = Open(student))
            Assert.Equal(EnrolmentRequestStatus.AutoApproved, (await s.Service.SubmitAsync(course)).Request.Status);

        // Komut CRS'ye yazamadan başarısız: Pending satırı silinir, öğrenci yeniden deneyebilir.
        var other = NextUser();
        await using (var failing = Open(other, command: new ThrowingCommand()))
            await Assert.ThrowsAsync<InvalidOperationException>(() => failing.Service.SubmitAsync(course));
        await using (var s = Open(other))
        {
            Assert.Empty(await s.Service.ListMineAsync());
            Assert.Equal(EnrolmentRequestStatus.AutoApproved, (await s.Service.SubmitAsync(course)).Request.Status);
        }
    }

    [Fact]
    public async Task Auto_approval_completed_meanwhile_by_a_concurrent_submission_returns_it_without_error()
    {
        var course = await CourseAsync(max: 1);
        var student = NextUser();
        Task<EnrolmentRequestResult>? concurrent = null;
        await using var second = Open(student);

        // Talep eklendikten sonra, K1'den önce (§6: ilk gönderim talep satırını kilitlemiştir): öğrenci elle kaydedilir ve
        // ikinci gönderim yarım kalan onayı tamamlamaya çalışır. İkinci gönderim talep kilidinde bekler; ilk gönderim
        // tamamlayınca güncel durumu okur ve aynı talebi döndürür.
        await using (var first = Open(student, beforeLock: async () =>
                     {
                         await EnrolAsync(course, student);
                         concurrent = second.Service.SubmitAsync(course);
                         await WaitForRequestRowLockWaiterAsync(concurrent);
                     }))
        {
            var result = await first.Service.SubmitAsync(course).WaitAsync(NoDeadlock);
            Assert.Equal(EnrolmentRequestStatus.AutoApproved, result.Request.Status);
            var other = await concurrent!.WaitAsync(NoDeadlock);
            Assert.Equal(EnrolmentRequestStatus.AutoApproved, other.Request.Status);
            Assert.Equal(other.Request.Id, result.Request.Id);
        }

        await using var adv = fixture.CreateAdvContext();
        var row = await adv.EnrolmentRequests.AsNoTracking().SingleAsync(r => r.CourseId == course && r.StudentUserId == student);
        Assert.Equal((EnrolmentRequestStatus.AutoApproved, 2), (row.Status, row.Version));   // tek güncelleme
        await using var crs = fixture.CreateContext();
        Assert.Equal(1, await crs.Enrolments.CountAsync(e => e.CourseId == course));        // çift kayıt yok, sınır aşılmadı
    }

    [Fact]
    public async Task K4_Request_is_visible_to_owner_assigned_advisor_and_site_manager_only()
    {
        var course = await CourseAsync(approval: true);
        int student = NextUser(), advisor = NextUser(), manager = NextUser(), outsider = NextUser();
        await AdvAsync(a => a.AdvisorAssignments.Add(new() { AdvisorUserId = advisor, StudentUserId = student, AssignedAt = DateTimeOffset.UtcNow, Active = true }));
        int id;
        await using (var s = Open(student)) id = (await s.Service.SubmitAsync(course)).Request.Id;

        foreach (var reader in new[] { student, advisor, manager })
        {
            await using var s = Open(reader, managers: [manager]);
            Assert.Equal(id, (await s.Service.GetAsync(id)).Id);
        }
        await using (var s = Open(outsider, managers: [manager]))
        {
            await Fails(() => s.Service.GetAsync(id), 404, "not_found");
            await Fails(() => s.Service.GetAsync(id + 100_000), 404, "not_found");
            Assert.Empty(await s.Service.ListMineAsync());
        }
    }

    private static async Task<(EnrolmentRequestResult? Result, AppException? Error)> Capture(Func<Task<EnrolmentRequestResult>> action)
    {
        try { return (await action(), null); }
        catch (AppException e) { return (null, e); }
    }
}
