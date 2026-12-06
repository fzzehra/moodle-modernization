using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;

namespace Moodle.Infrastructure.Fakes;

/// <summary>
/// YZ destekli (Claude Code): <see cref="IEnrolmentRequestService"/> sahte gerçeklemesi (sözleşme §5.5), bellek içi.
/// Kontrol sırası sözleşmedeki gibidir. Danışman onayı ders bazlıdır, varsayılan false (K5):
/// <see cref="FakeAdvisingState.CoursesRequiringApproval"/>. Otomatik onayda ADV danışma kilidi (K1) yerine
/// komutun kapısı kullanılır; sınır anlık görüntüden alınır. Yönetici <see cref="FakeAdvisingState.ManagerUserIds"/> ile belirlenir (K4).
/// Etkin öğrenci sayısı, sahte dünyanın tutarlı kalması için paylaşılan durumdan alınır.
/// </summary>
public sealed class FakeEnrolmentRequestService(
    ICurrentUser currentUser,
    IPrerequisiteQuery prerequisites,
    ICapacityQuery capacity,
    ICourseEnrolmentCommand enrolments,
    IAdvisorAssignmentQuery advisors,
    FakeAdvisingState state) : IEnrolmentRequestService
{
    public async Task<EnrolmentEligibility> GetEligibilityAsync(int courseId, CancellationToken ct = default)
    {
        var userId = FakeAdvisingAccess.RequireUser(currentUser);
        var (evaluation, snapshot) = await LoadCourseAsync(userId, courseId, ct);
        var now = state.Time.GetUtcNow();
        var existing = state.FindEnrolment(courseId, userId);
        await state.RequestGate.WaitAsync(ct);
        try
        {
            var pending = PendingOf(courseId, userId);
            return new EnrolmentEligibility(courseId, evaluation, snapshot, state.CoursesRequiringApproval.Contains(courseId),
                existing?.IsActiveStudent(now) == true, existing is not null && !existing.IsActiveStudent(now),
                pending is null ? null : FakeAdvisingState.ToInfo(pending));
        }
        finally
        {
            state.RequestGate.Release();
        }
    }

    public async Task<EnrolmentRequestResult> SubmitAsync(int courseId, CancellationToken ct = default)
    {
        var userId = FakeAdvisingAccess.RequireUser(currentUser);
        var (evaluation, snapshot) = await LoadCourseAsync(userId, courseId, ct);
        var now = state.Time.GetUtcNow();
        var requiresApproval = state.CoursesRequiringApproval.Contains(courseId);

        EnrolmentRequest request;
        await state.RequestGate.WaitAsync(ct);
        try
        {
            var pending = PendingOf(courseId, userId);
            var existing = state.FindEnrolment(courseId, userId);
            if (existing is not null && existing.IsActiveStudent(now))
            {
                // Yarım kalmış otomatik onay: Pending satırı commit edilmiş, kayıt yapılmış, talep güncellenememiş.
                if (pending is { RequiresAdvisorApproval: false })
                    return Result(Complete(pending, now), evaluation);
                throw AppException.Conflict(AdvErrorCodes.AlreadyEnrolled, "Bu derse zaten kayıtlısınız.");
            }
            if (existing is not null)
                throw AppException.Conflict(AdvErrorCodes.EnrolmentConflict,
                    "Bu derste askıda, süresi dolmuş, henüz başlamamış ya da başka rolde bir kaydınız var.");
            if (pending is not null)
                throw AppException.Conflict(AdvErrorCodes.RequestPending, "Bu ders için bekleyen bir talebiniz var.");
            if (!evaluation.HardSatisfied)
                throw AppException.Validation(AdvErrorCodes.PrerequisiteNotMet,
                    // Sahte: ders adları yoktur; gerçek servis sağlanmayan dersleri adıyla sayar.
                    "Zorunlu ön şart sağlanmadı: " + string.Join(", ", evaluation.UnmetHard.Select(r => $"ders {r.RequiredCourseId}")) + ".");
            if (snapshot.IsFull)
                throw AppException.Conflict(AdvErrorCodes.CourseFull, "Dersin kontenjanı dolu.");

            request = state.AddRequest(courseId, userId, requiresApproval, now);
            if (requiresApproval)
                return Result(request, evaluation);
        }
        finally
        {
            state.RequestGate.Release();
        }

        // Otomatik onay: Pending satırı "commit edildi", ardından komut çağrılır.
        var outcome = await enrolments.EnrolStudentAsync(
            new StudentEnrolmentCommand(courseId, userId, EnrolledByUserId: userId, snapshot.MaxActiveStudents), ct);
        await state.RequestGate.WaitAsync(CancellationToken.None);
        try
        {
            switch (outcome.Outcome)
            {
                case StudentEnrolmentOutcome.Enrolled:
                case StudentEnrolmentOutcome.AlreadyActiveStudent:
                    return Result(Complete(request, state.Time.GetUtcNow()), evaluation);
                case StudentEnrolmentOutcome.CapacityReached:
                    state.RemoveRequest(request);
                    throw AppException.Conflict(AdvErrorCodes.CourseFull, "Dersin kontenjanı dolu.");
                default:
                    state.RemoveRequest(request);
                    throw AppException.Conflict(AdvErrorCodes.EnrolmentConflict,
                        "Bu derste askıda, süresi dolmuş, henüz başlamamış ya da başka rolde bir kaydınız var.");
            }
        }
        finally
        {
            state.RequestGate.Release();
        }
    }

    public async Task<IReadOnlyList<EnrolmentRequestInfo>> ListMineAsync(CancellationToken ct = default)
    {
        var userId = FakeAdvisingAccess.RequireUser(currentUser);
        await state.RequestGate.WaitAsync(ct);
        try
        {
            return state.Requests.Where(r => r.StudentUserId == userId).OrderBy(r => r.Id).Select(FakeAdvisingState.ToInfo).ToList();
        }
        finally
        {
            state.RequestGate.Release();
        }
    }

    public async Task<EnrolmentRequestInfo> GetAsync(int requestId, CancellationToken ct = default)
    {
        var userId = FakeAdvisingAccess.RequireUser(currentUser);
        EnrolmentRequestInfo? info;
        await state.RequestGate.WaitAsync(ct);
        try
        {
            info = state.Requests.FirstOrDefault(r => r.Id == requestId) is { } r ? FakeAdvisingState.ToInfo(r) : null;
        }
        finally
        {
            state.RequestGate.Release();
        }
        // Görme yetkisi olmayan için de 404: talebin varlığı sızdırılmaz.
        if (info is null || !await FakeAdvisingAccess.CanSeeAsync(userId, info.StudentUserId, advisors, state, ct))
            throw AppException.NotFound("Kayıt talebi bulunamadı.");
        return info;
    }

    private async Task<(PrerequisiteEvaluation, CourseCapacityInfo)> LoadCourseAsync(int userId, int courseId, CancellationToken ct)
    {
        var snapshot = await capacity.GetAsync(courseId, ct);
        var evaluation = await prerequisites.EvaluateAsync(userId, courseId, ct);
        if (snapshot is null || evaluation.Status == PrerequisiteEvaluationStatus.CourseNotFound)
            throw AppException.NotFound("Ders bulunamadı.");
        return (evaluation, snapshot with { ActiveStudents = state.CountActiveStudents(courseId, state.Time.GetUtcNow()) });
    }

    private EnrolmentRequest? PendingOf(int courseId, int userId) =>
        state.Requests.FirstOrDefault(r => r.CourseId == courseId && r.StudentUserId == userId
                                           && r.Status == EnrolmentRequestStatus.Pending);

    private static EnrolmentRequest Complete(EnrolmentRequest request, DateTimeOffset now)
    {
        request.Status = EnrolmentRequestStatus.AutoApproved;
        request.DecidedByUserId = null;
        request.DecidedAt = now;
        request.Version++;
        return request;
    }

    private static EnrolmentRequestResult Result(EnrolmentRequest request, PrerequisiteEvaluation evaluation) =>
        new(FakeAdvisingState.ToInfo(request), evaluation.UnmetSoft);
}

/// <summary>ADV sahtelerinin ortak oturum ve görünürlük kontrolleri.</summary>
internal static class FakeAdvisingAccess
{
    public static int RequireUser(ICurrentUser user) =>
        user.IsAuthenticated && user.UserId is int id && id > 0
            ? id
            : throw new AppException("not_authenticated", "Oturum açmanız gerekiyor.", 401);

    /// <summary>Talep sahibi, öğrencinin etkin danışmanı veya yönetici (sahtede yönetici listesi ayardır).</summary>
    public static async Task<bool> CanSeeAsync(int userId, int studentUserId, IAdvisorAssignmentQuery advisors,
        FakeAdvisingState state, CancellationToken ct) =>
        userId == studentUserId || state.ManagerUserIds.Contains(userId)
        || await advisors.FindActiveAdvisorIdAsync(studentUserId, ct) == userId;
}
