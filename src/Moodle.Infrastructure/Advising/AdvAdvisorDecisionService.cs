using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Application.Events;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code): gerçek <see cref="IAdvisorDecisionService"/> (ADV 2; ADV-FR-04, 05, ADV-NFR-01; sözleşme §5.6, §6).
/// Kimlik <see cref="ICurrentUser"/>'dan okunur. Karar yetkisi: öğrencinin etkin danışmanı (ADV atama verisi, K4) ya da
/// site bağlamında <c>adv.request.decide</c> (yalnız site yöneticisi). CRS <c>course.role.assign</c>'ı tekrar kontrol etmez.
/// Kilit sırası (bütün kararlar): talep satırı FOR UPDATE → ADV kontenjan kilidi (K1, <see cref="IStudentCapacityGate"/>) →
/// U-8 ders yaşam döngüsü kilidi (kapının içinde) → CRS ders kilidi (komutun içinde). Bütün iş tek ADV transaction'ındadır;
/// 404/409/422'de geri alınır ve talep Pending kalır.
/// Silinmiş ders (U-8): yaşam döngüsü kilidi alındıktan sonra, onay ve ret dallanmasından önce ders CRS'den yeniden okunur
/// (<see cref="AdvCourseLifecycleLock.IsCourseAvailableAsync"/>: ders satırı var, bekleyen/süren silme işi yok). Süren bir
/// silme kilitte beklenir; silme commit edildiyse <c>409 adv_course_deleted</c> döner ve talep değişmez (ADV temizliği onu
/// sonra <c>CourseDeleted</c> yapar). Ekip kararı 409'dur; öteki ADV yazım yolları bu durumda 404 verir.
/// </summary>
public sealed class AdvAdvisorDecisionService(
    ICurrentUser user,
    IAccessPolicy policy,
    AdvDbContext adv,
    CrsDbContext crs,
    IAdvisorAssignmentQuery advisors,
    IPrerequisiteQuery prerequisites,
    IStudentCapacityGate gate,
    ICourseEnrolmentCommand command,
    TimeProvider clock,
    IDomainEventPublisher events) : IAdvisorDecisionService
{
    /// <summary>Gerekçe <see cref="AdvDbContext.ReasonMaxLength"/> karakteri aşıyor (422). Sözleşme dışı ek kod; AdvErrorCodes değişmedi.</summary>
    public const string ReasonTooLong = "adv_reason_too_long";

    /// <summary>Ders silinmiş ya da silinmekte (409); talep değişmez. Sözleşme dışı ek kod; AdvErrorCodes değişmedi.</summary>
    public const string CourseDeleted = "adv_course_deleted";

    public async Task<IReadOnlyList<EnrolmentRequestInfo>> ListPendingAsync(int? advisorUserId = null, CancellationToken ct = default)
    {
        var userId = RequireUser();
        if (advisorUserId is <= 0)
            throw AppException.Validation("invalid_user", "Invalid user.");
        var isSite = advisorUserId != userId && await IsSiteDeciderAsync(userId, ct);
        if (advisorUserId is { } other && other != userId && !isSite)
            throw new AppException("forbidden", "You do not have permission to view another advisor's requests.", 403);

        var pending = adv.EnrolmentRequests.AsNoTracking()
            .Where(r => r.Status == EnrolmentRequestStatus.Pending && r.RequiresAdvisorApproval);
        // Site yöneticisi parametresiz istekte bütün bekleyen talepleri görür (tek sorgu).
        if (advisorUserId is null && isSite)
            return await Project(pending).ToListAsync(ct);

        // ADV-NFR-01: görünürlük karar ucundakiyle aynı sözleşmeden (IAdvisorAssignmentQuery) gelir. Danışmanın etkin
        // öğrencileri bir kez okunur (altıncı ortak sözleşme), bekleyen talepler tek sorguyla süzülür: öğrenci sayısından
        // bağımsız iki gidiş-dönüş.
        var advisees = await advisors.GetAdviseeIdsAsync(advisorUserId ?? userId, ct);
        if (advisees.Count == 0)
            return [];
        var ids = advisees.ToArray();
        return await Project(pending.Where(r => ids.Contains(r.StudentUserId))).ToListAsync(ct);
    }

    private static IQueryable<EnrolmentRequestInfo> Project(IQueryable<EnrolmentRequest> requests) =>
        requests.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id)
            .Select(r => new EnrolmentRequestInfo(r.Id, r.CourseId, r.StudentUserId, r.Status, r.RequiresAdvisorApproval,
                r.DecidedByUserId, r.DecidedAt, r.Reason, r.CreatedAt, r.Version));

    public async Task<EnrolmentRequestInfo> DecideAsync(int requestId, AdvisorDecisionRequest decision, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(decision);
        var userId = RequireUser();
        if (decision.Decision is not (AdvisorDecision.Approve or AdvisorDecision.Reject))
            throw AppException.Validation("invalid_decision", "Decision must be 'approve' or 'reject'.");
        try
        {
            return await DecideLockedAsync(requestId, decision, userId, ct);
        }
        catch
        {
            // Geri alınan ya da kullanılmayan varlık izlenmeye devam etmesin; aynı kapsamdaki sonraki FOR UPDATE okuması
            // önbellekteki eski örneği değil güncel satırı görsün.
            adv.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<EnrolmentRequestInfo> DecideLockedAsync(int requestId, AdvisorDecisionRequest decision, int userId,
        CancellationToken ct)
    {
        await using var tx = await adv.Database.BeginTransactionAsync(ct);
        var request = requestId > 0
            ? await adv.EnrolmentRequests
                .FromSql($"""SELECT * FROM adv_enrolment_requests WHERE "Id" = {requestId} FOR UPDATE""")
                .SingleOrDefaultAsync(ct)
            : null;
        if (request is null)
            throw AppException.NotFound("Enrolment request not found.");

        // ADV-NFR-01: yalnızca öğrencinin etkin danışmanı veya site yöneticisi karar verir.
        if (await advisors.FindActiveAdvisorIdAsync(request.StudentUserId, ct) != userId && !await IsSiteDeciderAsync(userId, ct))
            throw new AppException("forbidden", "You do not have permission to decide on this request.", 403);
        if (decision.Version != request.Version)
            throw AppException.Conflict("version_conflict", "The request was changed by another request; refresh the page and try again.");
        // Danışman onayı istemeyen Pending talep yarım kalmış otomatik onaydır; onu ADV 1'in talep akışı tamamlar.
        if (request.Status != EnrolmentRequestStatus.Pending || !request.RequiresAdvisorApproval)
            throw AppException.Conflict(AdvErrorCodes.RequestNotPending, "The request is no longer pending.");

        var reason = string.IsNullOrWhiteSpace(decision.Reason) ? null : decision.Reason.Trim();
        if (decision.Decision == AdvisorDecision.Reject && reason is null)
            throw AppException.Validation(AdvErrorCodes.ReasonRequired, "A reason is required to reject.");
        if (reason is { Length: > AdvDbContext.ReasonMaxLength })
            throw AppException.Validation(ReasonTooLong, $"The reason can be at most {AdvDbContext.ReasonMaxLength} characters.");

        // Gate mevcut ADV transaction'ına katılır: K1 kilidi talep kilidinden sonra alınır, sınır kilit altında okunur.
        await gate.RunAsync(request.CourseId, async max =>
        {
            // U-8: kapı K1 ve yaşam döngüsü kilidini aldı; süren silme bitti. Ders kilit altında yeniden okunur (iki dal).
            if (!await AdvCourseLifecycleLock.IsCourseAvailableAsync(crs, request.CourseId, ct))
                throw CourseDeletedConflict();
            if (decision.Decision == AdvisorDecision.Reject)
                await RejectAsync(request, userId, reason!, ct);
            else
                await ApproveAsync(request, userId, reason, max, ct);
            return true;
        }, ct);

        // CRS kaydı commit edildiyse iptal ADV'yi yarıda bırakmasın; başarısızlıkta talep Pending kalır (§6).
        await events.PublishAsync(new EnrolmentRequestDecided(request.CourseId, request.Id, request.StudentUserId,
            request.Status == EnrolmentRequestStatus.Approved, userId), tx.GetDbTransaction(), CancellationToken.None);
        await tx.CommitAsync(CancellationToken.None);
        return ToInfo(request);
    }

    private async Task RejectAsync(EnrolmentRequest request, int userId, string reason, CancellationToken ct)
    {
        var enrolment = await crs.Enrolments.AsNoTracking()
            .SingleOrDefaultAsync(e => e.CourseId == request.CourseId && e.UserId == request.StudentUserId, ct);
        if (enrolment is not null && CrsCourseEnrolmentCommand.IsActiveStudent(enrolment, clock.GetUtcNow()))
            throw AppException.Conflict(AdvErrorCodes.AlreadyEnrolled, "The student is already enrolled in this course; the request cannot be rejected.");
        await DecideAsync(request, EnrolmentRequestStatus.Rejected, userId, reason, ct);
    }

    private async Task ApproveAsync(EnrolmentRequest request, int userId, string? reason, int? max, CancellationToken ct)
    {
        // K7: zorunlu ön şart kilit altında yeniden değerlendirilir.
        var evaluation = await prerequisites.EvaluateAsync(request.StudentUserId, request.CourseId, ct);
        if (evaluation.Status == PrerequisiteEvaluationStatus.CourseNotFound)
            throw CourseDeletedConflict(); // talep yalnız var olan derse açılır: ders sonradan silinmiştir
        if (!evaluation.HardSatisfied)
            throw AppException.Conflict(AdvErrorCodes.PrerequisiteNoLongerMet,
                "A required prerequisite is no longer met; the request remains pending.");

        var result = await command.EnrolStudentAsync(
            new StudentEnrolmentCommand(request.CourseId, request.StudentUserId, EnrolledByUserId: userId, max), ct);
        switch (result.Outcome)
        {
            case StudentEnrolmentOutcome.Enrolled or StudentEnrolmentOutcome.AlreadyActiveStudent:
                await DecideAsync(request, EnrolmentRequestStatus.Approved, userId, reason, CancellationToken.None);
                break;
            case StudentEnrolmentOutcome.CapacityReached:
                throw AppException.Conflict(AdvErrorCodes.CourseFull, "The course is full; the request remains pending.");
            default:
                throw AppException.Conflict(AdvErrorCodes.EnrolmentConflict,
                    "The student has a suspended, expired, not yet started or different-role enrolment in this course; the request remains pending.");
        }
    }

    private async Task DecideAsync(EnrolmentRequest request, EnrolmentRequestStatus status, int userId, string? reason,
        CancellationToken ct)
    {
        request.Status = status;
        request.DecidedByUserId = userId;
        request.DecidedAt = AtDatabasePrecision(clock.GetUtcNow());
        request.Reason = reason;
        request.Version++;
        await adv.SaveChangesAsync(ct);
    }

    private static AppException CourseDeletedConflict() =>
        AppException.Conflict(CourseDeleted, "The course has been or is being deleted; the request remains pending.");

    /// <summary>PostgreSQL timestamptz mikrosaniye saklar; yanıt ile sonradan okunan değer aynı olsun.</summary>
    internal static DateTimeOffset AtDatabasePrecision(DateTimeOffset value) =>
        new(value.UtcTicks - value.UtcTicks % 10, TimeSpan.Zero);

    private int RequireUser() =>
        user.IsAuthenticated && user.UserId is int id && id > 0
            ? id
            : throw new AppException("not_authenticated", "You need to log in.", 401);

    /// <summary>adv.request.decide site bağlamında yalnızca site yöneticisine açıktır (CapabilityRules, İrem #123).</summary>
    private Task<bool> IsSiteDeciderAsync(int userId, CancellationToken ct) =>
        policy.HasCapabilityAsync(userId, CapabilityRules.AdvRequestDecide, ContextRef.Site, ct);

    private static EnrolmentRequestInfo ToInfo(EnrolmentRequest r) => new(
        r.Id, r.CourseId, r.StudentUserId, r.Status, r.RequiresAdvisorApproval,
        r.DecidedByUserId, r.DecidedAt, r.Reason, r.CreatedAt, r.Version);
}
