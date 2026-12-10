using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moodle.Application.Abstractions;
using Moodle.Application.Errors;
using Moodle.Domain.Courses;

namespace Moodle.Infrastructure.Courses;

/// <summary>
/// YZ destekli (Claude Code): gerçek <see cref="ICourseEnrolmentCommand"/> (sözleşme §5.3, §6). Tek CRS transaction'ında
/// mevcut CRS ders kilidi alınır; (1) mevcut kayıt, (2) kontenjandan sayılan Student kayıtlarının sayımı (K2), (3) ekleme ve EnrolledBy/EnrolledAt.
/// ADV kontenjan kilidini almaz ve ADV'yi çağırmaz: o kilit çağıranın ADV bağlantısındadır (K1).
/// </summary>
public sealed class CrsCourseEnrolmentCommand(CrsDbContext db, ILogger<CrsCourseEnrolmentCommand>? logger = null,
    TimeProvider? clock = null)
    : ICourseEnrolmentCommand
{
    internal const string StudentRole = "Student";
    private readonly ILogger _logger = logger ?? NullLogger<CrsCourseEnrolmentCommand>.Instance;
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public async Task<StudentEnrolmentResult> EnrolStudentAsync(StudentEnrolmentCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.CourseId <= 0)
            throw AppException.Validation("invalid_course", "Geçersiz ders.");
        if (command.StudentUserId <= 0 || command.EnrolledByUserId <= 0)
            throw AppException.Validation("invalid_user", "Geçersiz kullanıcı.");
        if (command.MaxActiveStudents is < 1)
            throw AppException.Validation("invalid_capacity", "Kontenjan en az 1 olmalıdır.");

        try
        {
            return await new CrsCourseOperationRegistry(db).WithCourseLockAsync(command.CourseId, async () =>
            {
                if (await db.Database.SqlQuery<int>($"""
                        SELECT 1 AS "Value" FROM crs_course_deletion_jobs
                        WHERE "CourseId" = {command.CourseId} AND "State" IN (1, 2)
                        """).AnyAsync(ct))
                    throw AppException.NotFound("Ders bulunamadı.");

                var now = DateTimeOffset.UtcNow;
                var active = await CountCapacityStudentsAsync(db, command.CourseId, now, excludingUserId: null, ct);
                var existing = await db.Enrolments.AsNoTracking()
                    .SingleOrDefaultAsync(x => x.CourseId == command.CourseId && x.UserId == command.StudentUserId, ct);
                if (existing is not null)
                {
                    var info = new ExistingEnrolmentInfo(existing.Id, existing.Role, existing.Suspended, existing.StartsAt, existing.EndsAt);
                    return IsActiveStudent(existing, now)
                        ? new StudentEnrolmentResult(StudentEnrolmentOutcome.AlreadyActiveStudent, existing.Id, existing.EnrolledAt, active, info)
                        : new StudentEnrolmentResult(StudentEnrolmentOutcome.ConflictingEnrolment, null, null, active, info);
                }

                var overCapacity = command.MaxActiveStudents is { } max && active >= max;
                if (overCapacity && !command.AllowOverCapacity)
                    return new StudentEnrolmentResult(StudentEnrolmentOutcome.CapacityReached, null, null, active, null);

                var enrolment = new CourseEnrolment
                {
                    CourseId = command.CourseId, UserId = command.StudentUserId, Role = StudentRole,
                    EnrolledBy = command.EnrolledByUserId, EnrolledAt = CrsService.UtcNowAtDatabasePrecision(_clock),
                };
                db.Enrolments.Add(enrolment);
                await db.SaveChangesAsync(ct);
                if (overCapacity)
                    LogOverCapacity(_logger, command.CourseId, command.StudentUserId, command.EnrolledByUserId, active + 1, command.MaxActiveStudents);
                return new StudentEnrolmentResult(StudentEnrolmentOutcome.Enrolled, enrolment.Id, enrolment.EnrolledAt, active + 1, null);
            }, ct);
        }
        catch (KeyNotFoundException)
        {
            throw AppException.NotFound("Ders bulunamadı.");
        }
        finally
        {
            db.ChangeTracker.Clear(); // Başarısız SaveChanges'ten kalan eklenmiş varlık sonraki çağrıyı bozmasın.
        }
    }

    /// <summary>Şu anda derse erişen öğrenci: "zaten kayıtlı" ve yarım kalan onay kararları bunu kullanır. Kontenjan sayımı değildir.</summary>
    internal static bool IsActiveStudent(CourseEnrolment e, DateTimeOffset now) =>
        e.Role == StudentRole && !e.Suspended && (e.StartsAt is null || e.StartsAt <= now) && (e.EndsAt is null || e.EndsAt > now);

    /// <summary>
    /// K2 (güncel): kontenjandan sayılan kayıt. Rol Student, askıda değil, süresi dolmamış; ileri tarihli (StartsAt &gt; now)
    /// kayıtlar da sayılır, çünkü yazım olmadan kendiliğinden etkinleşirler. <see cref="CountsTowardCapacityFilter"/> ile aynı koşul.
    /// </summary>
    internal static bool CountsTowardCapacity(CourseEnrolment e, DateTimeOffset now) =>
        e.Role == StudentRole && !e.Suspended && (e.EndsAt is null || e.EndsAt > now);

    /// <summary>Veritabanı sorguları için <see cref="CountsTowardCapacity"/> koşulu (komut ve AdvCapacityQuery ortak kullanır).</summary>
    internal static Expression<Func<CourseEnrolment, bool>> CountsTowardCapacityFilter(DateTimeOffset now) =>
        x => x.Role == StudentRole && !x.Suspended && (!x.EndsAt.HasValue || x.EndsAt > now);

    /// <summary>K2: kontenjandan sayılan Student kayıtları (<see cref="CountsTowardCapacity"/>). Çağıran CRS ders kilidini tutmalıdır.</summary>
    internal static Task<int> CountCapacityStudentsAsync(CrsDbContext db, int courseId, DateTimeOffset now, int? excludingUserId, CancellationToken ct) =>
        db.Enrolments.AsNoTracking().Where(CountsTowardCapacityFilter(now))
            .CountAsync(x => x.CourseId == courseId && (excludingUserId == null || x.UserId != excludingUserId), ct);

    /// <summary>K3: yalnızca tamsayı alanlar loglanır (kullanıcı metni yok, log enjeksiyonu yok).</summary>
    internal static void LogOverCapacity(ILogger logger, int courseId, int studentUserId, int? enrolledBy, int counted, int? max) =>
        logger.LogWarning(
            "ADV K3: yetkili kayıt kontenjanı aştı (ders {CourseId}, öğrenci {StudentUserId}, kaydeden {EnrolledBy}, sayılan {Counted}/{Max})",
            courseId, studentUserId, enrolledBy, counted, max);
}
