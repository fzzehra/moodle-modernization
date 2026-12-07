using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;

namespace Moodle.Infrastructure.Fakes;

/// <summary>
/// YZ destekli (Claude Code): <see cref="IAdvisorDecisionService"/> sahte gerçeklemesi (sözleşme §5.6), bellek içi.
/// Fatma Zehra'nın ADV 2 geliştirmesi başlayabilsin diye vardır; gerçek gerçekleme onundur.
/// Kontrol sırası sözleşmedeki gibidir; talep kilidi yerine <see cref="FakeAdvisingState.RequestGate"/> kullanılır.
/// K7: onayda zorunlu ön şart ve kontenjan yeniden kontrol edilir; başarısızlıkta 409, talep Pending kalır.
/// ADV kontenjan danışma kilidi (K1) yerine talep kapısı ve komutun kapısı kullanılır; sınır <see cref="ICapacityQuery"/>'den
/// okunur. Yönetici <see cref="FakeAdvisingState.ManagerUserIds"/> ile belirlenir; gerçek servis bunu AUTH sistem
/// rolünden, danışmanlığı ADV atama verisinden alır (K4).
/// </summary>
public sealed class FakeAdvisorDecisionService(
    ICurrentUser currentUser,
    IAdvisorAssignmentQuery advisors,
    IPrerequisiteQuery prerequisites,
    ICapacityQuery capacity,
    ICourseEnrolmentCommand enrolments,
    FakeAdvisingState state) : IAdvisorDecisionService
{
    public async Task<IReadOnlyList<EnrolmentRequestInfo>> ListPendingAsync(int? advisorUserId = null, CancellationToken ct = default)
    {
        var userId = FakeAdvisingAccess.RequireUser(currentUser);
        var isManager = advisorUserId != userId && state.ManagerUserIds.Contains(userId);
        if (advisorUserId is { } other && other != userId && !isManager)
            throw new AppException("forbidden", "Başka bir danışmanın taleplerini görme yetkiniz yok.", 403);
        var advisor = advisorUserId ?? userId;
        // Gerçek ADV 2 servisiyle aynı: yönetici parametresiz istekte bütün bekleyen talepleri görür.
        var all = advisorUserId is null && isManager;

        List<EnrolmentRequest> pending;
        await state.RequestGate.WaitAsync(ct);
        try
        {
            pending = state.Requests.Where(r => r.Status == EnrolmentRequestStatus.Pending && r.RequiresAdvisorApproval)
                .OrderBy(r => r.Id).ToList();
        }
        finally
        {
            state.RequestGate.Release();
        }

        var result = new List<EnrolmentRequestInfo>();
        foreach (var request in pending)
            if (all || await advisors.FindActiveAdvisorIdAsync(request.StudentUserId, ct) == advisor)
                result.Add(FakeAdvisingState.ToInfo(request));
        return result;
    }

    public async Task<EnrolmentRequestInfo> DecideAsync(int requestId, AdvisorDecisionRequest decision, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(decision);
        await state.RequestGate.WaitAsync(ct);
        try
        {
            var userId = FakeAdvisingAccess.RequireUser(currentUser);
            var request = state.Requests.FirstOrDefault(r => r.Id == requestId)
                ?? throw AppException.NotFound("Kayıt talebi bulunamadı.");
            // ADV-NFR-01: yalnızca öğrencinin etkin danışmanı veya yönetici karar verebilir.
            if (!state.ManagerUserIds.Contains(userId)
                && await advisors.FindActiveAdvisorIdAsync(request.StudentUserId, ct) != userId)
                throw new AppException("forbidden", "Bu talep için karar yetkiniz yok.", 403);
            if (decision.Version != request.Version)
                throw AppException.Conflict("version_conflict", "Talep başka bir istekle değişti; sayfayı yenileyip yeniden deneyin.");
            // Gerçek ADV 2 servisiyle aynı: onay istemeyen Pending talep yarım kalmış otomatik onaydır; onu ADV 1 tamamlar.
            if (request.Status != EnrolmentRequestStatus.Pending || !request.RequiresAdvisorApproval)
                throw AppException.Conflict(AdvErrorCodes.RequestNotPending, "Talep artık beklemede değil.");

            var now = state.Time.GetUtcNow();
            if (decision.Decision == AdvisorDecision.Reject)
            {
                if (string.IsNullOrWhiteSpace(decision.Reason))
                    throw AppException.Validation(AdvErrorCodes.ReasonRequired, "Ret için gerekçe zorunludur.");
                if (state.FindEnrolment(request.CourseId, request.StudentUserId)?.IsActiveStudent(now) == true)
                    throw AppException.Conflict(AdvErrorCodes.AlreadyEnrolled, "Öğrenci bu derse zaten kayıtlı.");
                return Decide(request, EnrolmentRequestStatus.Rejected, userId, decision.Reason.Trim(), now);
            }

            // K7: onay anında zorunlu ön şart yeniden değerlendirilir.
            var evaluation = await prerequisites.EvaluateAsync(request.StudentUserId, request.CourseId, ct);
            if (!evaluation.HardSatisfied)
                throw AppException.Conflict(AdvErrorCodes.PrerequisiteNoLongerMet,
                    "Zorunlu ön şart artık sağlanmıyor; talep beklemede kaldı.");

            var limit = (await capacity.GetAsync(request.CourseId, ct))?.MaxActiveStudents;
            var outcome = await enrolments.EnrolStudentAsync(
                new StudentEnrolmentCommand(request.CourseId, request.StudentUserId, EnrolledByUserId: userId, limit), ct);
            return outcome.Outcome switch
            {
                StudentEnrolmentOutcome.Enrolled or StudentEnrolmentOutcome.AlreadyActiveStudent =>
                    Decide(request, EnrolmentRequestStatus.Approved, userId, string.IsNullOrWhiteSpace(decision.Reason) ? null : decision.Reason.Trim(), state.Time.GetUtcNow()),
                StudentEnrolmentOutcome.CapacityReached =>
                    throw AppException.Conflict(AdvErrorCodes.CourseFull, "Dersin kontenjanı dolu; talep beklemede kaldı."),
                _ => throw AppException.Conflict(AdvErrorCodes.EnrolmentConflict,
                    "Öğrencinin bu derste çakışan bir kaydı var; talep beklemede kaldı."),
            };
        }
        finally
        {
            state.RequestGate.Release();
        }
    }

    private static EnrolmentRequestInfo Decide(EnrolmentRequest request, EnrolmentRequestStatus status, int deciderId,
        string? reason, DateTimeOffset now)
    {
        request.Status = status;
        request.DecidedByUserId = deciderId;
        request.DecidedAt = now;
        request.Reason = reason;
        request.Version++;
        return FakeAdvisingState.ToInfo(request);
    }
}
