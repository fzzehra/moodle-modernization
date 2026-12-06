using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Courses;
using Npgsql;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code): gerçek <see cref="IEnrolmentRequestService"/> (ADV 1; sözleşme §5.5, §6).
/// Kimlik <see cref="ICurrentUser"/>'dan okunur. Sözleşmedeki kontrol sırasında 403 yoktur: oturumu olan her kullanıcı
/// kendi adına talep verebilir. Bilinmeyen ya da gizli ders 404'tür. Danışman onayı ders bazlıdır, varsayılan false (K5).
/// Otomatik onay: Pending satırı commit edilir; ardından K1 kapısı altında (ADV kilidi → bağlayıcı sınır) komut çağrılır
/// ve talep aynı ADV transaction'ında güncellenir. Kilit sırası ADV → CRS korunur.
/// </summary>
public sealed class AdvEnrolmentRequestService(
    ICurrentUser user,
    IAccessPolicy policy,
    AdvDbContext adv,
    CrsDbContext crs,
    ICourseDirectory courses,
    IPrerequisiteQuery prerequisites,
    ICapacityQuery capacity,
    IAdvisorAssignmentQuery advisors,
    IStudentCapacityGate gate,
    ICourseEnrolmentCommand command) : IEnrolmentRequestService
{
    private const string ConflictMessage =
        "Bu derste askıda, süresi dolmuş, henüz başlamamış ya da başka rolde bir kaydınız var.";

    public async Task<EnrolmentEligibility> GetEligibilityAsync(int courseId, CancellationToken ct = default)
    {
        var userId = RequireUser();
        var (evaluation, snapshot) = await LoadCourseAsync(userId, courseId, ct);
        var existing = await FindEnrolmentAsync(courseId, userId, ct);
        var active = existing is not null && CrsCourseEnrolmentCommand.IsActiveStudent(existing, DateTimeOffset.UtcNow);
        var pending = await FindPendingAsync(courseId, userId, ct);
        return new EnrolmentEligibility(courseId, evaluation, snapshot, await RequiresApprovalAsync(courseId, ct),
            active, existing is not null && !active, pending is null ? null : ToInfo(pending));
    }

    public async Task<EnrolmentRequestResult> SubmitAsync(int courseId, CancellationToken ct = default)
    {
        var userId = RequireUser();
        var (evaluation, snapshot) = await LoadCourseAsync(userId, courseId, ct);
        var existing = await FindEnrolmentAsync(courseId, userId, ct);
        var pending = await FindPendingAsync(courseId, userId, ct);

        if (existing is not null && CrsCourseEnrolmentCommand.IsActiveStudent(existing, DateTimeOffset.UtcNow))
        {
            // Yarım kalmış otomatik onay: CRS kaydı yapıldı, talep güncellenemedi. Kapı altında tamamlanır.
            if (pending is { RequiresAdvisorApproval: false })
                return Result(await CompleteHalfFinishedAsync(pending, ct), evaluation);
            throw AppException.Conflict(AdvErrorCodes.AlreadyEnrolled, "Bu derse zaten kayıtlısınız.");
        }
        if (existing is not null)
            throw AppException.Conflict(AdvErrorCodes.EnrolmentConflict, ConflictMessage);
        if (pending is not null)
            throw AppException.Conflict(AdvErrorCodes.RequestPending, "Bu ders için bekleyen bir talebiniz var.");
        if (!evaluation.HardSatisfied)
            throw AppException.Validation(AdvErrorCodes.PrerequisiteNotMet,
                "Zorunlu ön şart sağlanmadı: " + string.Join(", ", await NamesAsync(evaluation.UnmetHard, ct)) + ".");
        if (snapshot.IsFull)
            throw AppException.Conflict(AdvErrorCodes.CourseFull, "Dersin kontenjanı dolu.");

        var requiresApproval = await RequiresApprovalAsync(courseId, ct);
        var request = new EnrolmentRequest
        {
            CourseId = courseId, StudentUserId = userId, Status = EnrolmentRequestStatus.Pending,
            RequiresAdvisorApproval = requiresApproval, CreatedAt = DateTimeOffset.UtcNow, Version = 1,
        };
        adv.EnrolmentRequests.Add(request);
        try
        {
            await adv.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            adv.Entry(request).State = EntityState.Detached;
            throw AppException.Conflict(AdvErrorCodes.RequestPending, "Bu ders için bekleyen bir talebiniz var.");
        }
        if (requiresApproval)
            return Result(request, evaluation);

        return Result(await AutoApproveAsync(request, ct), evaluation);
    }

    public async Task<IReadOnlyList<EnrolmentRequestInfo>> ListMineAsync(CancellationToken ct = default)
    {
        var userId = RequireUser();
        return await adv.EnrolmentRequests.AsNoTracking().Where(r => r.StudentUserId == userId)
            .OrderBy(r => r.Id).Select(r => ToInfo(r)).ToListAsync(ct);
    }

    public async Task<EnrolmentRequestInfo> GetAsync(int requestId, CancellationToken ct = default)
    {
        var userId = RequireUser();
        var request = await adv.EnrolmentRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == requestId, ct);
        // Görme yetkisi olmayana da 404: talebin varlığı sızdırılmaz.
        if (request is null || !await CanSeeAsync(userId, request.StudentUserId, ct))
            throw AppException.NotFound("Kayıt talebi bulunamadı.");
        return ToInfo(request);
    }

    // ------------------------------------------------------------- otomatik onay (§6)

    private async Task<EnrolmentRequest> AutoApproveAsync(EnrolmentRequest request, CancellationToken ct)
    {
        StudentEnrolmentResult? outcome;
        try
        {
            outcome = await gate.RunAsync<StudentEnrolmentResult?>(request.CourseId, async max =>
            {
                // Kilit beklenirken aynı öğrencinin başka bir gönderimi bu talebi yarım kalan onay olarak tamamlamış
                // olabilir (§6: tutarsızlık yalnızca onaya dönüşür). Eski kopyayla yazılmaz; güncel durum kilit altında okunur.
                await adv.Entry(request).ReloadAsync(ct);
                if (adv.Entry(request).State == EntityState.Detached
                    || request.Status is not (EnrolmentRequestStatus.Pending or EnrolmentRequestStatus.AutoApproved))
                    throw AppException.Conflict(AdvErrorCodes.RequestNotPending, "Talep artık beklemede değil.");
                if (request.Status == EnrolmentRequestStatus.AutoApproved)
                    return null;

                var result = await command.EnrolStudentAsync(
                    new StudentEnrolmentCommand(request.CourseId, request.StudentUserId, request.StudentUserId, max), ct);
                if (result.Outcome is StudentEnrolmentOutcome.Enrolled or StudentEnrolmentOutcome.AlreadyActiveStudent)
                    Complete(request);
                else
                    adv.EnrolmentRequests.Remove(request);
                await adv.SaveChangesAsync(CancellationToken.None); // kapının ADV transaction'ında
                return result;
            }, ct);
        }
        catch
        {
            await CleanupAfterFailureAsync(request);
            throw;
        }

        if (outcome is null)
            return request;
        return outcome.Outcome switch
        {
            StudentEnrolmentOutcome.Enrolled or StudentEnrolmentOutcome.AlreadyActiveStudent => request,
            StudentEnrolmentOutcome.CapacityReached => throw AppException.Conflict(AdvErrorCodes.CourseFull, "Dersin kontenjanı dolu."),
            _ => throw AppException.Conflict(AdvErrorCodes.EnrolmentConflict, ConflictMessage),
        };
    }

    /// <summary>
    /// Komut ya da ADV commit'i başarısız olduysa: öğrenci etkin Student değilse Pending satırı silinir (yeniden denenebilir);
    /// etkinse satır kalır ve sonraki gönderim onu tamamlar (§6: tutarsızlık yalnızca onaya dönüşebilir).
    /// </summary>
    private async Task CleanupAfterFailureAsync(EnrolmentRequest request)
    {
        try
        {
            adv.ChangeTracker.Clear();
            var enrolment = await FindEnrolmentAsync(request.CourseId, request.StudentUserId, CancellationToken.None);
            if (enrolment is not null && CrsCourseEnrolmentCommand.IsActiveStudent(enrolment, DateTimeOffset.UtcNow))
                return;
            await adv.EnrolmentRequests.Where(r => r.Id == request.Id && r.Status == EnrolmentRequestStatus.Pending)
                .ExecuteDeleteAsync(CancellationToken.None);
        }
        catch (Exception)
        {
            // Temizlik en iyi çabadır; asıl hata yeniden fırlatılır. Kalan satır kendi Pending talebi olarak görünür.
        }
    }

    private async Task<EnrolmentRequest> CompleteHalfFinishedAsync(EnrolmentRequest pending, CancellationToken ct) =>
        await gate.RunAsync(pending.CourseId, async _ =>
        {
            // Devam eden otomatik onayla aynı kilit altında: önce o commit eder, burada güncel durum okunur.
            await adv.Entry(pending).ReloadAsync(ct);
            if (adv.Entry(pending).State == EntityState.Detached)
                throw AppException.Conflict(AdvErrorCodes.RequestNotPending, "Talep artık beklemede değil.");
            if (pending.Status == EnrolmentRequestStatus.Pending)
            {
                Complete(pending);
                await adv.SaveChangesAsync(CancellationToken.None);
            }
            return pending;
        }, ct);

    private static void Complete(EnrolmentRequest request)
    {
        request.Status = EnrolmentRequestStatus.AutoApproved;
        request.DecidedByUserId = null;
        request.DecidedAt = DateTimeOffset.UtcNow;
        request.Version++;
    }

    // ------------------------------------------------------------- yardımcılar

    private int RequireUser() =>
        user.IsAuthenticated && user.UserId is int id && id > 0
            ? id
            : throw new AppException("not_authenticated", "Oturum açmanız gerekiyor.", 401);

    private async Task<(PrerequisiteEvaluation, CourseCapacityInfo)> LoadCourseAsync(int userId, int courseId, CancellationToken ct)
    {
        var course = courseId > 0 ? await courses.FindAsync(courseId, ct) : null;
        if (course is null || !course.Visible)
            throw AppException.NotFound("Ders bulunamadı.");
        var evaluation = await prerequisites.EvaluateAsync(userId, courseId, ct);
        var snapshot = await capacity.GetAsync(courseId, ct);
        if (snapshot is null || evaluation.Status == PrerequisiteEvaluationStatus.CourseNotFound)
            throw AppException.NotFound("Ders bulunamadı.");
        return (evaluation, snapshot);
    }

    private Task<Domain.Courses.CourseEnrolment?> FindEnrolmentAsync(int courseId, int userId, CancellationToken ct) =>
        crs.Enrolments.AsNoTracking().SingleOrDefaultAsync(e => e.CourseId == courseId && e.UserId == userId, ct);

    private Task<EnrolmentRequest?> FindPendingAsync(int courseId, int userId, CancellationToken ct) =>
        adv.EnrolmentRequests.SingleOrDefaultAsync(
            r => r.CourseId == courseId && r.StudentUserId == userId && r.Status == EnrolmentRequestStatus.Pending, ct);

    private async Task<bool> RequiresApprovalAsync(int courseId, CancellationToken ct) =>
        await adv.CourseCapacities.AsNoTracking().Where(c => c.CourseId == courseId)
            .Select(c => c.RequiresAdvisorApproval).SingleOrDefaultAsync(ct);

    private async Task<IReadOnlyList<string>> NamesAsync(IEnumerable<PrerequisiteRuleInfo> rules, CancellationToken ct)
    {
        var names = new List<string>();
        foreach (var rule in rules)
            names.Add((await courses.FindAsync(rule.RequiredCourseId, ct))?.FullName ?? $"ders {rule.RequiredCourseId}");
        return names;
    }

    /// <summary>Talep sahibi, öğrencinin etkin danışmanı (ADV ataması, K4) veya site yöneticisi.</summary>
    private async Task<bool> CanSeeAsync(int userId, int studentUserId, CancellationToken ct) =>
        userId == studentUserId
        || await advisors.FindActiveAdvisorIdAsync(studentUserId, ct) == userId
        // adv.request.decide site bağlamında yalnızca site yöneticisine açıktır (CapabilityRules: danışmanlık ders rolü değil).
        || await policy.HasCapabilityAsync(userId, CapabilityRules.AdvRequestDecide, ContextRef.Site, ct);

    private static EnrolmentRequestResult Result(EnrolmentRequest request, PrerequisiteEvaluation evaluation) =>
        new(ToInfo(request), evaluation.UnmetSoft);

    private static EnrolmentRequestInfo ToInfo(EnrolmentRequest r) => new(
        r.Id, r.CourseId, r.StudentUserId, r.Status, r.RequiresAdvisorApproval,
        r.DecidedByUserId, r.DecidedAt, r.Reason, r.CreatedAt, r.Version);
}
