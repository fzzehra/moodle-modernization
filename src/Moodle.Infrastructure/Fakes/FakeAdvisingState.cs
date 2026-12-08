using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Domain.Advising;

namespace Moodle.Infrastructure.Fakes;

/// <summary>
/// YZ destekli (Claude Code): ADV sahtelerinin (<see cref="FakeCourseEnrolmentCommand"/>,
/// <see cref="FakeEnrolmentRequestService"/>, <see cref="FakeAdvisorDecisionService"/>) paylaştığı bellek içi durum.
/// Yalnızca geliştirme ve test içindir; DI'de yalnızca <c>useDevelopmentFakes</c> açıkken çözülür.
/// Gerçek ADV/CRS gerçeklemeleri gelince bu sınıf ve sahteler kaldırılır.
/// Ayarlar: <see cref="CoursesRequiringApproval"/> (K5: ders bazlı, varsayılan false) ve
/// <see cref="ManagerUserIds"/> (sahte yönetici listesi; gerçek servis AUTH sistem rolünü kullanır, K4).
/// </summary>
public sealed class FakeAdvisingState
{
    internal sealed class Enrolment
    {
        public int Id { get; init; }
        public int CourseId { get; init; }
        public int UserId { get; init; }
        public string Role { get; init; } = "Student";
        public bool Suspended { get; init; }
        public DateTimeOffset? StartsAt { get; init; }
        public DateTimeOffset? EndsAt { get; init; }
        public int? EnrolledBy { get; init; }
        public DateTimeOffset? EnrolledAt { get; init; }

        public bool IsActiveStudent(DateTimeOffset now) =>
            Role == "Student" && !Suspended && (StartsAt is null || StartsAt <= now) && (EndsAt is null || now < EndsAt);

        /// <summary>K2: kontenjandan sayılır (ileri tarihli dahil; askıdaki ve süresi dolan hariç).</summary>
        public bool CountsTowardCapacity(DateTimeOffset now) =>
            Role == "Student" && !Suspended && (EndsAt is null || now < EndsAt);
    }

    private readonly List<Enrolment> _enrolments = [];
    private readonly List<EnrolmentRequest> _requests = [];
    internal Dictionary<(int CourseId, int StudentUserId), CompletedCourseInfo> Completions { get; } = new()
    {
        [(1, 6)] = new(6, 1, DateTimeOffset.UtcNow.AddMonths(-6), CompletionSource.Manual)
    };

    private int _nextEnrolmentId = 1;
    private int _nextRequestId = 1;

    public FakeAdvisingState(TimeProvider? time = null) => Time = time ?? TimeProvider.System;

    public TimeProvider Time { get; }

    /// <summary>Kayıt komutunun ders kilidi yerine geçer (sözleşme §5.3).</summary>
    internal object EnrolmentGate { get; } = new();

    /// <summary>Talep satırı kilidinin (FOR UPDATE) yerine geçer. Kilit sırası sözleşme §6'daki gibi: talep → kayıt.</summary>
    internal SemaphoreSlim RequestGate { get; } = new(1, 1);

    /// <summary>K5: danışman onayı gereken dersler (CourseCapacity.RequiresAdvisorApproval karşılığı). Varsayılan boş: hiçbir ders onay istemez.</summary>
    public HashSet<int> CoursesRequiringApproval { get; } = [];

    /// <summary>Sahte yönetici listesi. Varsayılan: geliştirme oturumundaki site yöneticisi (2).</summary>
    public HashSet<int> ManagerUserIds { get; } = [2];

    /// <summary>Null ise her ders bilinir; doluysa listedekiler dışındaki dersler için komut 404 verir.</summary>
    public HashSet<int>? KnownCourseIds { get; set; }

    /// <summary>Test ve geliştirme verisi: mevcut bir CRS kaydını taklit eder.</summary>
    public int AddEnrolment(int courseId, int userId, string role = "Student", bool suspended = false,
        DateTimeOffset? startsAt = null, DateTimeOffset? endsAt = null)
    {
        lock (EnrolmentGate)
        {
            var id = _nextEnrolmentId++;
            _enrolments.Add(new Enrolment
            {
                Id = id, CourseId = courseId, UserId = userId, Role = role, Suspended = suspended,
                StartsAt = startsAt, EndsAt = endsAt,
            });
            return id;
        }
    }

    internal Enrolment? FindEnrolment(int courseId, int userId)
    {
        lock (EnrolmentGate) return _enrolments.FirstOrDefault(e => e.CourseId == courseId && e.UserId == userId);
    }

    internal int CountActiveStudents(int courseId, DateTimeOffset now)
    {
        lock (EnrolmentGate) return _enrolments.Count(e => e.CourseId == courseId && e.CountsTowardCapacity(now));
    }

    /// <summary>Çağıran <see cref="EnrolmentGate"/>'i tutmalıdır.</summary>
    internal Enrolment InsertEnrolmentLocked(int courseId, int userId, int enrolledBy, DateTimeOffset now)
    {
        var enrolment = new Enrolment
        {
            Id = _nextEnrolmentId++, CourseId = courseId, UserId = userId, EnrolledBy = enrolledBy, EnrolledAt = now,
        };
        _enrolments.Add(enrolment);
        return enrolment;
    }

    /// <summary>Çağıran <see cref="EnrolmentGate"/>'i tutmalıdır.</summary>
    internal IReadOnlyList<Enrolment> EnrolmentsLocked => _enrolments;

    /// <summary>Kaydı yapanı ve zamanı (CRS EnrolledBy/EnrolledAt) testler için döndürür.</summary>
    public (int? EnrolledBy, DateTimeOffset? EnrolledAt)? GetEnrolmentAudit(int courseId, int userId) =>
        FindEnrolment(courseId, userId) is { } e ? (e.EnrolledBy, e.EnrolledAt) : null;

    // Talepler: çağıran RequestGate'i tutmalıdır.
    internal IEnumerable<EnrolmentRequest> Requests => _requests;

    internal EnrolmentRequest AddRequest(int courseId, int studentUserId, bool requiresApproval, DateTimeOffset now)
    {
        var request = new EnrolmentRequest
        {
            Id = _nextRequestId++, CourseId = courseId, StudentUserId = studentUserId,
            Status = EnrolmentRequestStatus.Pending, RequiresAdvisorApproval = requiresApproval,
            CreatedAt = now, Version = 1,
        };
        _requests.Add(request);
        return request;
    }

    internal void RemoveRequest(EnrolmentRequest request) => _requests.Remove(request);

    internal static EnrolmentRequestInfo ToInfo(EnrolmentRequest r) => new(
        r.Id, r.CourseId, r.StudentUserId, r.Status, r.RequiresAdvisorApproval,
        r.DecidedByUserId, r.DecidedAt, r.Reason, r.CreatedAt, r.Version);
}
