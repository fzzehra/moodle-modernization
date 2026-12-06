using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moodle.Application.Abstractions;
using Moodle.Application.Errors;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.Courses;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): gerçek <see cref="CrsCourseEnrolmentCommand"/> ve K1 kontenjan protokolü
/// (docs/ADV-Ortak-Sozlesmeler-v3.md §6), gerçek PostgreSQL'de. Her akış kendi CRS ve ADV bağlamını (ayrı bağlantı) kullanır.
/// </summary>
public sealed class CrsCourseEnrolmentCommandPostgresTests(CrsPostgresFixture fixture) : IClassFixture<CrsPostgresFixture>
{
    private static readonly TimeSpan NoDeadlock = TimeSpan.FromSeconds(20);
    private static int _nextUser = 50_000;
    private static int NextUser() => Interlocked.Increment(ref _nextUser);

    private sealed class ListLogger<T> : ILogger<T>
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Warnings { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning) Warnings.Enqueue(formatter(state, exception));
        }
    }

    private async Task<int> CourseAsync(int? max = null)
    {
        await using var db = fixture.CreateContext();
        var category = new CourseCategory { Name = "ADV " + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var course = new Course { CategoryId = category.Id, FullName = "ADV dersi", ShortName = "ADV-" + Guid.NewGuid().ToString("N")[..12] };
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        if (max is not null)
        {
            await using var adv = fixture.CreateAdvContext();
            adv.CourseCapacities.Add(new() { CourseId = course.Id, MaxActiveStudents = max, Version = 1 });
            await adv.SaveChangesAsync();
        }
        return course.Id;
    }

    private async Task<int> AddEnrolmentAsync(int courseId, int userId, string role = "Student", bool suspended = false,
        DateTimeOffset? endsAt = null, DateTimeOffset? startsAt = null)
    {
        await using var db = fixture.CreateContext();
        var e = new CourseEnrolment { CourseId = courseId, UserId = userId, Role = role, Suspended = suspended, StartsAt = startsAt, EndsAt = endsAt };
        db.Enrolments.Add(e);
        await db.SaveChangesAsync();
        return e.Id;
    }

    /// <summary>K2 (güncel) sayımının bağımsız tanımı: Student, askıda değil, süresi dolmamış; ileri tarihli dahil.</summary>
    private async Task<int> ActiveStudentsAsync(int courseId)
    {
        await using var db = fixture.CreateContext();
        var now = DateTimeOffset.UtcNow;
        return await db.Enrolments.CountAsync(x => x.CourseId == courseId && x.Role == "Student" && !x.Suspended
            && (x.EndsAt == null || x.EndsAt > now));
    }

    /// <summary>ADV akışı: kendi ADV bağlantısında kilit + sınır, kendi CRS bağlantısında komut.</summary>
    private async Task<StudentEnrolmentResult> AdvEnrolAsync(int courseId, int studentId, bool allowOver = false,
        ILogger<CrsCourseEnrolmentCommand>? logger = null)
    {
        await using var adv = fixture.CreateAdvContext();
        await using var crs = fixture.CreateContext();
        var command = new CrsCourseEnrolmentCommand(crs, logger);
        return await new AdvStudentCapacityGate(adv, crs).RunAsync(courseId,
            max => command.EnrolStudentAsync(new StudentEnrolmentCommand(courseId, studentId, 2, max, allowOver)));
    }

    /// <summary>Elle kayıt ucu yolu: CrsService + gerçek kapı, ayrı bağlantılar.</summary>
    private async Task<CourseEnrolment> ManualEnrolAsync(int courseId, int userId, ILogger<CrsService>? logger = null,
        DateTimeOffset? startsAt = null)
    {
        await using var adv = fixture.CreateAdvContext();
        await using var crs = fixture.CreateContext();
        return await new CrsService(crs, new AdvStudentCapacityGate(adv, crs), logger)
            .EnrolAsync(new CourseEnrolment { CourseId = courseId, UserId = userId, Role = "Student", StartsAt = startsAt }, 3);
    }

    // ------------------------------------------------------------- komut davranışı

    [Fact]
    public async Task Command_enrols_with_audit_counts_only_active_students_and_retries_idempotently()
    {
        var course = await CourseAsync();
        await AddEnrolmentAsync(course, NextUser(), role: "Teacher");
        await AddEnrolmentAsync(course, NextUser(), suspended: true);
        await AddEnrolmentAsync(course, NextUser(), endsAt: DateTimeOffset.UtcNow.AddDays(-1));
        int student = NextUser(), other = NextUser();

        await using var db = fixture.CreateContext();
        var command = new CrsCourseEnrolmentCommand(db);
        var first = await command.EnrolStudentAsync(new(course, student, 77, MaxActiveStudents: 1));
        Assert.Equal((StudentEnrolmentOutcome.Enrolled, 1), (first.Outcome, first.ActiveStudents)); // K2: diğer üçü sayılmaz

        var stored = await db.Enrolments.AsNoTracking().SingleAsync(x => x.Id == first.EnrolmentId);
        Assert.Equal(("Student", 77, first.EnrolledAt), (stored.Role, stored.EnrolledBy, stored.EnrolledAt));

        // Mevcut kayıt kontenjandan önce: dolu derste tekrar deneme onay sayılır, kayıt değişmez.
        var retry = await command.EnrolStudentAsync(new(course, student, 99, MaxActiveStudents: 1));
        Assert.Equal((StudentEnrolmentOutcome.AlreadyActiveStudent, first.EnrolmentId, first.EnrolledAt),
            (retry.Outcome, retry.EnrolmentId, retry.EnrolledAt));
        Assert.Equal(77, (await db.Enrolments.AsNoTracking().SingleAsync(x => x.Id == first.EnrolmentId)).EnrolledBy);

        Assert.Equal(StudentEnrolmentOutcome.CapacityReached,
            (await command.EnrolStudentAsync(new(course, other, 77, MaxActiveStudents: 1))).Outcome);
        Assert.Equal(1, await ActiveStudentsAsync(course));
    }

    // ------------------------------------------------------------- K2: ileri tarihli Student kayıtları

    [Fact]
    public async Task K2_Future_dated_student_counts_toward_capacity_but_is_not_an_active_student()
    {
        var course = await CourseAsync(max: 1);
        var future = NextUser();
        await AddEnrolmentAsync(course, future, startsAt: DateTimeOffset.UtcNow.AddDays(7));

        // Bağlayıcı sayım ve anlık görüntü aynı koşulu kullanır.
        await using (var adv = fixture.CreateAdvContext())
        await using (var crs = fixture.CreateContext())
        {
            var snapshot = (await new AdvCapacityQuery(adv, crs).GetAsync(course))!;
            Assert.Equal((1, true), (snapshot.ActiveStudents, snapshot.IsFull));
        }
        var other = await AdvEnrolAsync(course, NextUser());
        Assert.Equal((StudentEnrolmentOutcome.CapacityReached, 1), (other.Outcome, other.ActiveStudents));

        // IsActiveStudent değişmedi: ileri tarihli kayıt "zaten etkin" değil, çakışan kayıttır.
        var same = await AdvEnrolAsync(course, future);
        Assert.Equal(StudentEnrolmentOutcome.ConflictingEnrolment, same.Outcome);
        Assert.NotNull(same.Existing!.StartsAt);
        Assert.Equal(1, await ActiveStudentsAsync(course));
    }

    [Fact]
    public async Task K2_Suspended_and_expired_students_are_still_not_counted()
    {
        var course = await CourseAsync(max: 1);
        await AddEnrolmentAsync(course, NextUser(), suspended: true, startsAt: DateTimeOffset.UtcNow.AddDays(7));
        await AddEnrolmentAsync(course, NextUser(), endsAt: DateTimeOffset.UtcNow.AddDays(-1));
        await AddEnrolmentAsync(course, NextUser(), role: "Teacher", startsAt: DateTimeOffset.UtcNow.AddDays(7));

        var result = await AdvEnrolAsync(course, NextUser());
        Assert.Equal((StudentEnrolmentOutcome.Enrolled, 1), (result.Outcome, result.ActiveStudents));
    }

    [Fact]
    public async Task K2_K3_Manual_future_dated_enrolment_joins_the_protocol_and_overflow_is_logged()
    {
        var course = await CourseAsync(max: 1);
        await AdvEnrolAsync(course, NextUser());
        var log = new ListLogger<CrsService>();

        await ManualEnrolAsync(course, NextUser(), log, startsAt: DateTimeOffset.UtcNow.AddDays(7));

        Assert.Contains("sayılan 2/1", Assert.Single(log.Warnings));   // sınır kapıdan geldi: protokole katıldı
        Assert.Equal(2, await ActiveStudentsAsync(course));
        Assert.Equal(StudentEnrolmentOutcome.CapacityReached, (await AdvEnrolAsync(course, NextUser())).Outcome);
    }

    [Fact]
    public async Task K2_Update_that_makes_a_future_dated_student_counted_joins_the_protocol_and_logs_overflow()
    {
        var course = await CourseAsync(max: 1);
        await AdvEnrolAsync(course, NextUser());
        var starts = DateTimeOffset.UtcNow.AddDays(7);
        var suspendedId = await AddEnrolmentAsync(course, NextUser(), suspended: true, startsAt: starts);
        var teacherId = await AddEnrolmentAsync(course, NextUser(), role: "Teacher", startsAt: starts);
        var log = new ListLogger<CrsService>();

        await using (var adv = fixture.CreateAdvContext())
        await using (var crs = fixture.CreateContext())
        {
            var service = new CrsService(crs, new AdvStudentCapacityGate(adv, crs), log);
            await service.UpdateEnrolmentAsync(suspendedId, suspended: false, "Student");   // askıdan çıkan ileri tarihli Student
            await service.UpdateEnrolmentAsync(teacherId, suspended: false, "Student");     // rolü Student olan ileri tarihli kayıt
            await service.UpdateEnrolmentAsync(suspendedId, suspended: false, "Student", DateTimeOffset.UtcNow.AddMinutes(-1), null); // zaten sayılıyor: yeni aşım değil
            await service.UpdateEnrolmentAsync(teacherId, suspended: true, "Student");      // sayımdan çıkar: aşım değil
        }

        Assert.Equal(2, log.Warnings.Count);
        Assert.All(log.Warnings, w => Assert.Contains("/1)", w));
        Assert.Equal(2, await ActiveStudentsAsync(course));
    }

    [Theory]
    [InlineData("Teacher", false, false)]
    [InlineData("Student", true, false)]
    [InlineData("Student", false, true)]
    public async Task Command_reports_conflicting_enrolment_and_changes_nothing(string role, bool suspended, bool expired)
    {
        var course = await CourseAsync();
        var student = NextUser();
        var id = await AddEnrolmentAsync(course, student, role, suspended, expired ? DateTimeOffset.UtcNow.AddDays(-1) : null);

        await using var db = fixture.CreateContext();
        var result = await new CrsCourseEnrolmentCommand(db).EnrolStudentAsync(new(course, student, 77, null));

        Assert.Equal(StudentEnrolmentOutcome.ConflictingEnrolment, result.Outcome);
        Assert.Equal((id, role, suspended), (result.Existing!.EnrolmentId, result.Existing.Role, result.Existing.Suspended));
        var stored = await db.Enrolments.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal((role, suspended, (int?)null), (stored.Role, stored.Suspended, stored.EnrolledBy));
    }

    [Fact]
    public async Task Command_errors_are_app_exceptions_for_invalid_input_missing_or_deleting_course()
    {
        await using var db = fixture.CreateContext();
        var command = new CrsCourseEnrolmentCommand(db);
        async Task Fails(StudentEnrolmentCommand c, int status, string code)
        {
            var e = await Assert.ThrowsAsync<AppException>(() => command.EnrolStudentAsync(c));
            Assert.Equal((status, code), (e.StatusCode, e.Code));
        }

        await Fails(new(0, 1, 1, null), 422, "invalid_course");
        await Fails(new(1, 0, 1, null), 422, "invalid_user");
        await Fails(new(1, 1, 0, null), 422, "invalid_user");
        await Fails(new(1, 1, 1, 0), 422, "invalid_capacity");
        await Fails(new(int.MaxValue, NextUser(), 1, null), 404, "not_found");

        var deleting = await CourseAsync();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO crs_course_deletion_jobs ("Id", "CourseId", "CategoryId", "State")
            SELECT {Guid.NewGuid()}, "Id", "CategoryId", 1 FROM crs_courses WHERE "Id" = {deleting}
            """);
        await Fails(new(deleting, NextUser(), 1, null), 404, "not_found");
        Assert.Equal(0, await ActiveStudentsAsync(deleting));
    }

    [Fact]
    public async Task Failed_insert_rolls_back_the_transaction_and_releases_the_course_lock()
    {
        var course = await CourseAsync();
        var poisoned = NextUser();
        await using (var setup = fixture.CreateContext())
            await setup.Database.ExecuteSqlRawAsync($"""
                CREATE OR REPLACE FUNCTION adv_test_reject() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN IF NEW."UserId" = {poisoned} THEN RAISE EXCEPTION 'test failure'; END IF; RETURN NEW; END $$;
                DROP TRIGGER IF EXISTS adv_test_reject ON crs_enrolments;
                CREATE TRIGGER adv_test_reject BEFORE INSERT ON crs_enrolments FOR EACH ROW EXECUTE FUNCTION adv_test_reject();
                """);
        try
        {
            await using var db = fixture.CreateContext();
            var command = new CrsCourseEnrolmentCommand(db);
            await Assert.ThrowsAsync<DbUpdateException>(() => command.EnrolStudentAsync(new(course, poisoned, 1, null)));
            Assert.Null(db.Database.CurrentTransaction);

            // Kilit bırakıldı ve bağlam temiz: aynı bağlamla ve başka bağlantıyla sonraki kayıt hemen yapılır.
            Assert.Equal(StudentEnrolmentOutcome.Enrolled,
                (await command.EnrolStudentAsync(new(course, NextUser(), 1, null)).WaitAsync(NoDeadlock)).Outcome);
            Assert.Equal(StudentEnrolmentOutcome.Enrolled, (await AdvEnrolAsync(course, NextUser()).WaitAsync(NoDeadlock)).Outcome);
            await using var check = fixture.CreateContext();
            Assert.False(await check.Enrolments.AnyAsync(x => x.UserId == poisoned));
        }
        finally
        {
            await using var cleanup = fixture.CreateContext();
            await cleanup.Database.ExecuteSqlRawAsync("DROP TRIGGER IF EXISTS adv_test_reject ON crs_enrolments");
        }
    }

    // ------------------------------------------------------------- K1 eşzamanlılık

    [Fact]
    public async Task K1_Concurrent_adv_enrolments_never_exceed_capacity_and_last_seat_has_one_winner()
    {
        var course = await CourseAsync(max: 3);
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Task.Run(() => AdvEnrolAsync(course, NextUser()))))
            .WaitAsync(NoDeadlock);

        Assert.Equal(3, results.Count(r => r.Outcome == StudentEnrolmentOutcome.Enrolled));
        Assert.Equal(9, results.Count(r => r.Outcome == StudentEnrolmentOutcome.CapacityReached));
        Assert.Equal(3, await ActiveStudentsAsync(course));

        // Son koltuk: ders 1 kişilik, iki öğrenci aynı anda.
        var lastSeat = await CourseAsync(max: 1);
        var duel = await Task.WhenAll(Task.Run(() => AdvEnrolAsync(lastSeat, NextUser())), Task.Run(() => AdvEnrolAsync(lastSeat, NextUser())))
            .WaitAsync(NoDeadlock);
        Assert.Single(duel, r => r.Outcome == StudentEnrolmentOutcome.Enrolled);
        Assert.Equal(1, await ActiveStudentsAsync(lastSeat));
    }

    [Fact]
    public async Task K1_K3_Manual_enrolment_racing_adv_enrolment_is_serialized_and_overflow_is_logged()
    {
        for (var i = 0; i < 10; i++)
        {
            var course = await CourseAsync(max: 1);
            var manualLog = new ListLogger<CrsService>();
            var adv = Task.Run(() => AdvEnrolAsync(course, NextUser()));
            var manual = Task.Run(() => ManualEnrolAsync(course, NextUser(), manualLog));
            await Task.WhenAll(adv, manual).WaitAsync(NoDeadlock);

            // Yetkili elle kayıt her zaman yapılır. ADV ancak elle kayıttan önce sıralandıysa kaydolur; o zaman elle kayıt aşımı loglar.
            if ((await adv).Outcome == StudentEnrolmentOutcome.Enrolled)
            {
                Assert.Equal(1, (await adv).ActiveStudents);
                Assert.Single(manualLog.Warnings);
                Assert.Equal(2, await ActiveStudentsAsync(course));
            }
            else
            {
                Assert.Equal(StudentEnrolmentOutcome.CapacityReached, (await adv).Outcome);
                Assert.Empty(manualLog.Warnings);
                Assert.Equal(1, await ActiveStudentsAsync(course));
            }
        }
    }

    [Fact]
    public async Task K3_Authorized_over_capacity_via_command_and_reactivation_are_logged_with_integers_only()
    {
        var course = await CourseAsync(max: 1);
        await AddEnrolmentAsync(course, NextUser());
        var commandLog = new ListLogger<CrsCourseEnrolmentCommand>();
        var over = await AdvEnrolAsync(course, NextUser(), allowOver: true, commandLog);
        Assert.Equal((StudentEnrolmentOutcome.Enrolled, 2), (over.Outcome, over.ActiveStudents));
        Assert.Contains("sayılan 2/1", Assert.Single(commandLog.Warnings));

        // Askıdaki öğrenciyi yeniden etkinleştirme protokole katılır ve aşım loglanır; rol değişikliği de aynı.
        var suspendedId = await AddEnrolmentAsync(course, NextUser(), suspended: true);
        var teacherId = await AddEnrolmentAsync(course, NextUser(), role: "Teacher");
        var serviceLog = new ListLogger<CrsService>();
        await using (var adv = fixture.CreateAdvContext())
        await using (var crs = fixture.CreateContext())
        {
            var service = new CrsService(crs, new AdvStudentCapacityGate(adv, crs), serviceLog);
            await service.UpdateEnrolmentAsync(suspendedId, suspended: false, "Student");
            await service.UpdateEnrolmentAsync(teacherId, suspended: false, "Student");
            await service.UpdateEnrolmentAsync(suspendedId, suspended: false, "Student"); // zaten etkin: yeni aşım değil
        }
        Assert.Equal(2, serviceLog.Warnings.Count);
        Assert.Equal(4, await ActiveStudentsAsync(course));
    }

    [Fact]
    public async Task K1_Reactivation_waits_for_the_adv_lock_holder()
    {
        var course = await CourseAsync(max: 5);
        var suspendedId = await AddEnrolmentAsync(course, NextUser(), suspended: true);

        await using var holder = fixture.CreateAdvContext();
        await using var tx = await holder.Database.BeginTransactionAsync();
        await AdvCourseCapacityLock.AcquireAsync(holder, course, default); // ör. kontenjan değiştirme sürüyor

        var update = Task.Run(async () =>
        {
            await using var adv = fixture.CreateAdvContext();
            await using var crs = fixture.CreateContext();
            await new CrsService(crs, new AdvStudentCapacityGate(adv, crs)).UpdateEnrolmentAsync(suspendedId, false, "Student");
        });
        await Task.Delay(500);
        Assert.False(update.IsCompleted);
        Assert.Equal(0, await ActiveStudentsAsync(course));

        await tx.CommitAsync();
        await update.WaitAsync(NoDeadlock);
        Assert.Equal(1, await ActiveStudentsAsync(course));
    }

    [Fact]
    public async Task K1_Update_of_a_stale_active_read_still_joins_the_protocol_and_rechecks_under_the_lock()
    {
        // Açık konu 2: servis kaydı etkin okudu; aynı anda başka biri askıya aldı. Sonucu etkin Student olan yazım
        // yine kilitten geçer, önceki durum kilit altında yeniden okunur ve yeniden etkinleştirme aşım olarak loglanır.
        var course = await CourseAsync(max: 1);
        await AddEnrolmentAsync(course, NextUser());
        var student = NextUser();
        var id = await AddEnrolmentAsync(course, student);
        await using var crs = fixture.CreateContext();
        var stale = await crs.Enrolments.SingleAsync(x => x.Id == id);   // izlenen, etkin görünen kopya
        await using (var other = fixture.CreateContext())
            await other.Enrolments.Where(x => x.Id == id).ExecuteUpdateAsync(x => x.SetProperty(e => e.Suspended, true));

        await using var holder = fixture.CreateAdvContext();
        var tx = await holder.Database.BeginTransactionAsync();
        await AdvCourseCapacityLock.AcquireAsync(holder, course, default);

        var log = new ListLogger<CrsService>();
        await using var adv = fixture.CreateAdvContext();
        var update = new CrsService(crs, new AdvStudentCapacityGate(adv, crs), log)
            .UpdateEnrolmentAsync(id, false, "Student", null, DateTimeOffset.UtcNow.AddDays(30));
        await Task.Delay(500);
        Assert.False(update.IsCompleted);                                  // kilitsiz yoldan geçmedi

        await tx.CommitAsync();
        await tx.DisposeAsync();
        await update.WaitAsync(NoDeadlock);
        Assert.Single(log.Warnings);                                       // kilit altında askıda okundu → aşım
        Assert.Equal(2, await ActiveStudentsAsync(course));
        Assert.False(stale.Suspended);
    }

    [Fact]
    public async Task K1_Gate_refuses_an_adv_connection_to_a_different_database_before_any_write()
    {
        var course = await CourseAsync(max: 5);
        await using var crs = fixture.CreateContext();
        var builder = new Npgsql.NpgsqlConnectionStringBuilder(crs.Database.GetConnectionString()) { Database = "another_db" };
        await using var adv = new AdvDbContext(new DbContextOptionsBuilder<AdvDbContext>().UseNpgsql(builder.ConnectionString).Options);

        var service = new CrsService(crs, new AdvStudentCapacityGate(adv, crs));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.EnrolAsync(new CourseEnrolment { CourseId = course, UserId = NextUser(), Role = "Student" }, 3));
        Assert.Equal(AdvStudentCapacityGate.DifferentDatabaseMessage, error.Message);
        Assert.Equal(0, await ActiveStudentsAsync(course));
    }

    [Fact]
    public async Task K1_Lock_order_adv_then_crs_has_no_self_deadlock_and_crs_lock_holder_never_needs_adv()
    {
        var course = await CourseAsync(max: 10);

        // (1) Aynı akış: ADV kilidi bir bağlantıda tutulurken komut başka bir bağlantıda CRS ders kilidini alır, bitirir.
        Assert.Equal(StudentEnrolmentOutcome.Enrolled, (await AdvEnrolAsync(course, NextUser()).WaitAsync(NoDeadlock)).Outcome);

        // (2) CRS ders kilidini tutan işlem (ör. ders silme) ADV kilidini istemez: ADV kilidini tutan akış CRS'yi bekler,
        // CRS tarafı bitince ilerler. Ters sıra (CRS → ADV) hiçbir yolda olmadığından döngü oluşmaz.
        await using var crsHolder = fixture.CreateContext();
        await using var crsTx = await crsHolder.Database.BeginTransactionAsync();
        await crsHolder.Database.ExecuteSqlAsync($"SELECT \"Id\" FROM crs_courses WHERE \"Id\" = {course} FOR UPDATE");

        var waiting = Task.Run(() => AdvEnrolAsync(course, NextUser()));
        await Task.Delay(500);
        Assert.False(waiting.IsCompleted);

        // ADV kilidi bekleyen akışta tutulurken, başka bir ders için ADV+CRS akışı bağımsız ilerler.
        var otherCourse = await CourseAsync(max: 1);
        Assert.Equal(StudentEnrolmentOutcome.Enrolled, (await AdvEnrolAsync(otherCourse, NextUser()).WaitAsync(NoDeadlock)).Outcome);

        await crsTx.CommitAsync();
        Assert.Equal(StudentEnrolmentOutcome.Enrolled, (await waiting.WaitAsync(NoDeadlock)).Outcome);
    }
}
