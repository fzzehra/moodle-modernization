using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Advising;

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
        var max = snapshot.MaxActiveStudents;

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
                {
                    EnsureCourseNotDeleted(courseId);
                    return Result(Reconcile(pending, evaluation, max, now), evaluation, created: false);
                }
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

    /// <summary>
    /// Gerçek servisle aynı dar kurtarma (§5.5): yönetici hariç, yalnızca oturum sahibinin danışman onayı gerektirmeyen
    /// Pending talebi ve öğrenci <see cref="FakeAdvisingState.RequestGate"/> altında etkin Student ise. Yeni talep eklemez,
    /// kayıt yazmaz. Ders silinmişse (<see cref="FakeAdvisingState.KnownCourseIds"/> dışında) 409 adv_course_deleted.
    /// </summary>
    public async Task<EnrolmentRequestResult?> CompleteOwnHalfFinishedAsync(int courseId, CancellationToken ct = default)
    {
        var userId = FakeAdvisingAccess.RequireUser(currentUser);
        if (courseId <= 0 || state.ManagerUserIds.Contains(userId))
            return null;
        var evaluation = await prerequisites.EvaluateAsync(userId, courseId, ct);
        var max = (await capacity.GetAsync(courseId, ct))?.MaxActiveStudents;
        await state.RequestGate.WaitAsync(ct);
        try
        {
            var now = state.Time.GetUtcNow();
            var pending = PendingOf(courseId, userId);
            if (pending is not { RequiresAdvisorApproval: false })
                return null;
            EnsureCourseNotDeleted(courseId);
            if (state.FindEnrolment(courseId, userId)?.IsActiveStudent(now) != true)
                return null;
            return Result(Reconcile(pending, evaluation, max, now), evaluation, created: false);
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

    /// <summary>
    /// Kurtarma (§6): etkin Student kaydı doğrulandıktan sonra talep AutoApproved yapılır. Kontenjan (öğrenci zaten sayıldığı
    /// için bir kez) ve zorunlu ön koşul ihlali engellemez, gerçek servisle aynı metinle <c>Reason</c>'a yazılır.
    /// Çağıran <see cref="FakeAdvisingState.RequestGate"/>'i tutmalıdır.
    /// </summary>
    private EnrolmentRequest Reconcile(EnrolmentRequest pending, PrerequisiteEvaluation evaluation, int? max, DateTimeOffset now)
    {
        var counted = state.CountActiveStudents(pending.CourseId, now);   // etkin Student olarak öğrenci dahil
        var reason = AdvRecoveryReason.Format(counted, max,
            evaluation.HardSatisfied ? [] : evaluation.UnmetHard.Select(r => $"ders {r.RequiredCourseId}").ToList());
        Complete(pending, now);
        pending.Reason = reason;
        return pending;
    }

    /// <summary>Gerçek servisteki kilit altı U-8 okumasının karşılığı: var olan talebin dersi silinmişse talep değişmez.</summary>
    private void EnsureCourseNotDeleted(int courseId)
    {
        if (state.KnownCourseIds is { } known && !known.Contains(courseId))
            throw AppException.Conflict(AdvErrorCodes.CourseDeleted, "Ders silinmiş ya da silinmekte; talep beklemede kaldı.");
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

    private static EnrolmentRequestResult Result(EnrolmentRequest request, PrerequisiteEvaluation evaluation, bool created = true) =>
        new(FakeAdvisingState.ToInfo(request), evaluation.UnmetSoft, created);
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
