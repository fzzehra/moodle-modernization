using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code): gerçek <see cref="IAdvisorDecisionService"/> (ADV 2; ADV-FR-04, 05, ADV-NFR-01; sözleşme §5.6, §6).
/// Kimlik <see cref="ICurrentUser"/>'dan okunur. Karar yetkisi: öğrencinin etkin danışmanı (ADV atama verisi, K4) ya da
/// site bağlamında <c>adv.request.decide</c> (yalnız site yöneticisi). CRS <c>course.role.assign</c>'ı tekrar kontrol etmez.
/// Kilit sırası (bütün kararlar): talep satırı FOR UPDATE → ADV kontenjan kilidi (K1, <see cref="IStudentCapacityGate"/>) →
/// CRS ders kilidi (komutun içinde). Bütün iş tek ADV transaction'ındadır; 404/409/422'de geri alınır ve talep Pending kalır.
/// Silinmiş ders kontrolü (<c>CourseDeletedAt</c>) Sinem'in U-8 PR'ı ile eklenecek; bugün silinmekte olan derste komut 404 verir.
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
    TimeProvider clock) : IAdvisorDecisionService
{
    /// <summary>Gerekçe <see cref="AdvDbContext.ReasonMaxLength"/> karakteri aşıyor (422). Sözleşme dışı ek kod; AdvErrorCodes değişmedi.</summary>
    public const string ReasonTooLong = "adv_reason_too_long";

    public async Task<IReadOnlyList<EnrolmentRequestInfo>> ListPendingAsync(int? advisorUserId = null, CancellationToken ct = default)
    {
        var userId = RequireUser();
        if (advisorUserId is <= 0)
            throw AppException.Validation("invalid_user", "Geçersiz kullanıcı.");
        var isSite = advisorUserId != userId && await IsSiteDeciderAsync(userId, ct);
        if (advisorUserId is { } other && other != userId && !isSite)
            throw new AppException("forbidden", "Başka bir danışmanın taleplerini görme yetkiniz yok.", 403);

        var pending = adv.EnrolmentRequests.AsNoTracking()
            .Where(r => r.Status == EnrolmentRequestStatus.Pending && r.RequiresAdvisorApproval);
        // Site yöneticisi parametresiz istekte bütün bekleyen talepleri görür (tek sorgu).
        if (advisorUserId is null && isSite)
            return await Project(pending).ToListAsync(ct);

        var advisor = advisorUserId ?? userId;
        // ADV-NFR-01: aday küme atama tablosuyla daraltılır (maliyet danışmanın kendi öğrencileriyle sınırlı); görünürlük
        // kararı karar ucundakiyle aynı kontrolden, IAdvisorAssignmentQuery'den geçer. Öğrenci başına bir sorgu (N+1)
        // bilinçli: Sinem'in altıncı ortak sözleşmesi (danışmanın öğrencileri) gelince tek sorguya çevrilecek.
        var candidates = await Project(
                from r in pending
                join a in adv.AdvisorAssignments.AsNoTracking() on r.StudentUserId equals a.StudentUserId
                where a.Active && a.AdvisorUserId == advisor
                select r)
            .ToListAsync(ct);
        var visible = new Dictionary<int, bool>();
        var result = new List<EnrolmentRequestInfo>(candidates.Count);
        foreach (var request in candidates)
        {
            if (!visible.TryGetValue(request.StudentUserId, out var ok))
                visible[request.StudentUserId] = ok =
                    await advisors.FindActiveAdvisorIdAsync(request.StudentUserId, ct) == advisor;
            if (ok)
                result.Add(request);
        }
        return result;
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
            throw AppException.Validation("invalid_decision", "Karar 'approve' ya da 'reject' olmalıdır.");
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
            throw AppException.NotFound("Kayıt talebi bulunamadı.");

        // ADV-NFR-01: yalnızca öğrencinin etkin danışmanı veya site yöneticisi karar verir.
        if (await advisors.FindActiveAdvisorIdAsync(request.StudentUserId, ct) != userId && !await IsSiteDeciderAsync(userId, ct))
            throw new AppException("forbidden", "Bu talep için karar yetkiniz yok.", 403);
        if (decision.Version != request.Version)
            throw AppException.Conflict("version_conflict", "Talep başka bir istekle değişti; sayfayı yenileyip yeniden deneyin.");
        // Danışman onayı istemeyen Pending talep yarım kalmış otomatik onaydır; onu ADV 1'in talep akışı tamamlar.
        if (request.Status != EnrolmentRequestStatus.Pending || !request.RequiresAdvisorApproval)
            throw AppException.Conflict(AdvErrorCodes.RequestNotPending, "Talep artık beklemede değil.");

        var reason = string.IsNullOrWhiteSpace(decision.Reason) ? null : decision.Reason.Trim();
        if (decision.Decision == AdvisorDecision.Reject && reason is null)
            throw AppException.Validation(AdvErrorCodes.ReasonRequired, "Ret için gerekçe zorunludur.");
        if (reason is { Length: > AdvDbContext.ReasonMaxLength })
            throw AppException.Validation(ReasonTooLong, $"Gerekçe en fazla {AdvDbContext.ReasonMaxLength} karakter olabilir.");

        // Gate mevcut ADV transaction'ına katılır: K1 kilidi talep kilidinden sonra alınır, sınır kilit altında okunur.
        await gate.RunAsync(request.CourseId, async max =>
        {
            if (decision.Decision == AdvisorDecision.Reject)
                await RejectAsync(request, userId, reason!, ct);
            else
                await ApproveAsync(request, userId, reason, max, ct);
            return true;
        }, ct);

        // CRS kaydı commit edildiyse iptal ADV'yi yarıda bırakmasın; başarısızlıkta talep Pending kalır (§6).
        await tx.CommitAsync(CancellationToken.None);
        return ToInfo(request);
    }

    private async Task RejectAsync(EnrolmentRequest request, int userId, string reason, CancellationToken ct)
    {
        var enrolment = await crs.Enrolments.AsNoTracking()
            .SingleOrDefaultAsync(e => e.CourseId == request.CourseId && e.UserId == request.StudentUserId, ct);
        if (enrolment is not null && CrsCourseEnrolmentCommand.IsActiveStudent(enrolment, clock.GetUtcNow()))
            throw AppException.Conflict(AdvErrorCodes.AlreadyEnrolled, "Öğrenci bu derse zaten kayıtlı; talep reddedilemez.");
        await DecideAsync(request, EnrolmentRequestStatus.Rejected, userId, reason, ct);
    }

    private async Task ApproveAsync(EnrolmentRequest request, int userId, string? reason, int? max, CancellationToken ct)
    {
        // K7: zorunlu ön şart kilit altında yeniden değerlendirilir.
        var evaluation = await prerequisites.EvaluateAsync(request.StudentUserId, request.CourseId, ct);
        if (evaluation.Status == PrerequisiteEvaluationStatus.CourseNotFound)
            throw AppException.NotFound("Ders bulunamadı.");
        if (!evaluation.HardSatisfied)
            throw AppException.Conflict(AdvErrorCodes.PrerequisiteNoLongerMet,
                "Zorunlu ön şart artık sağlanmıyor; talep beklemede kaldı.");

        var result = await command.EnrolStudentAsync(
            new StudentEnrolmentCommand(request.CourseId, request.StudentUserId, EnrolledByUserId: userId, max), ct);
        switch (result.Outcome)
        {
            case StudentEnrolmentOutcome.Enrolled or StudentEnrolmentOutcome.AlreadyActiveStudent:
                await DecideAsync(request, EnrolmentRequestStatus.Approved, userId, reason, CancellationToken.None);
                break;
            case StudentEnrolmentOutcome.CapacityReached:
                throw AppException.Conflict(AdvErrorCodes.CourseFull, "Dersin kontenjanı dolu; talep beklemede kaldı.");
            default:
                throw AppException.Conflict(AdvErrorCodes.EnrolmentConflict,
                    "Öğrencinin bu derste askıda, süresi dolmuş, henüz başlamamış ya da başka rolde bir kaydı var; talep beklemede kaldı.");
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

    /// <summary>PostgreSQL timestamptz mikrosaniye saklar; yanıt ile sonradan okunan değer aynı olsun.</summary>
    internal static DateTimeOffset AtDatabasePrecision(DateTimeOffset value) =>
        new(value.UtcTicks - value.UtcTicks % 10, TimeSpan.Zero);

    private int RequireUser() =>
        user.IsAuthenticated && user.UserId is int id && id > 0
            ? id
            : throw new AppException("not_authenticated", "Oturum açmanız gerekiyor.", 401);

    /// <summary>adv.request.decide site bağlamında yalnızca site yöneticisine açıktır (CapabilityRules, İrem #123).</summary>
    private Task<bool> IsSiteDeciderAsync(int userId, CancellationToken ct) =>
        policy.HasCapabilityAsync(userId, CapabilityRules.AdvRequestDecide, ContextRef.Site, ct);

    private static EnrolmentRequestInfo ToInfo(EnrolmentRequest r) => new(
        r.Id, r.CourseId, r.StudentUserId, r.Status, r.RequiresAdvisorApproval,
        r.DecidedByUserId, r.DecidedAt, r.Reason, r.CreatedAt, r.Version);
}
