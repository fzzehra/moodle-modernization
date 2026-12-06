using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moodle.Application.Abstractions;
using Moodle.Application.Errors;

namespace Moodle.Infrastructure.Fakes;

/// <summary>
/// YZ destekli (Claude Code): <see cref="ICourseEnrolmentCommand"/> sahte gerçeklemesi (sözleşme §5.3).
/// Bellek içi; ders kilidi yerine <see cref="FakeAdvisingState.EnrolmentGate"/> kullanılır. Sıra sözleşmedeki gibidir:
/// (1) mevcut kayıt, (2) kontenjan, (3) ekleme; böylece tekrar denemeler idempotenttir. Yetki kontrolü yapmaz.
/// K3: AllowOverCapacity ile kontenjan aşılabilir; aşım uyarı olarak loglanır.
/// Gerçek CRS komutu (EnrolledBy/EnrolledAt yazan) bu aşamada yoktur.
/// </summary>
public sealed class FakeCourseEnrolmentCommand(FakeAdvisingState state, ILogger<FakeCourseEnrolmentCommand>? logger = null)
    : ICourseEnrolmentCommand
{
    private readonly ILogger _logger = logger ?? NullLogger<FakeCourseEnrolmentCommand>.Instance;

    public Task<StudentEnrolmentResult> EnrolStudentAsync(StudentEnrolmentCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ct.ThrowIfCancellationRequested();
        if (command.CourseId <= 0)
            throw AppException.Validation("invalid_course", "Geçersiz ders.");
        if (command.StudentUserId <= 0 || command.EnrolledByUserId <= 0)
            throw AppException.Validation("invalid_user", "Geçersiz kullanıcı.");
        if (command.MaxActiveStudents is < 1)
            throw AppException.Validation("invalid_capacity", "Kontenjan en az 1 olmalıdır.");
        if (state.KnownCourseIds is { } known && !known.Contains(command.CourseId))
            throw AppException.NotFound("Ders bulunamadı.");

        lock (state.EnrolmentGate)
        {
            var now = state.Time.GetUtcNow();
            var active = state.EnrolmentsLocked.Count(e => e.CourseId == command.CourseId && e.CountsTowardCapacity(now));
            var existing = state.EnrolmentsLocked.FirstOrDefault(e =>
                e.CourseId == command.CourseId && e.UserId == command.StudentUserId);
            if (existing is not null)
            {
                var info = new ExistingEnrolmentInfo(existing.Id, existing.Role, existing.Suspended, existing.StartsAt, existing.EndsAt);
                return Task.FromResult(existing.IsActiveStudent(now)
                    ? new StudentEnrolmentResult(StudentEnrolmentOutcome.AlreadyActiveStudent, existing.Id, existing.EnrolledAt, active, info)
                    : new StudentEnrolmentResult(StudentEnrolmentOutcome.ConflictingEnrolment, null, null, active, info));
            }

            var overCapacity = command.MaxActiveStudents is { } max && active >= max;
            if (overCapacity && !command.AllowOverCapacity)
                return Task.FromResult(new StudentEnrolmentResult(StudentEnrolmentOutcome.CapacityReached, null, null, active, null));

            var created = state.InsertEnrolmentLocked(command.CourseId, command.StudentUserId, command.EnrolledByUserId, now);
            if (overCapacity)
                _logger.LogWarning(
                    "ADV K3: yetkili manuel kayıt kontenjanı aştı (ders {CourseId}, öğrenci {StudentUserId}, kaydeden {EnrolledBy}, sayılan {Counted}/{Max})",
                    command.CourseId, command.StudentUserId, command.EnrolledByUserId, active + 1, command.MaxActiveStudents);
            return Task.FromResult(new StudentEnrolmentResult(
                StudentEnrolmentOutcome.Enrolled, created.Id, created.EnrolledAt, active + 1, null));
        }
    }
}
