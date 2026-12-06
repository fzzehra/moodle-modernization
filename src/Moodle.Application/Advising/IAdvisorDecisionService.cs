namespace Moodle.Application.Advising;

/// <summary>ADV 2 (Fatma Zehra): danışman kararı (ADV-FR-04, 05, ADV-NFR-01). Karar veren kimliği ICurrentUser'dan okunur.
/// Onaylanan taleplerde yetki kontrolünü bu servis yapar; ICourseEnrolmentCommand yetkiyi tekrar kontrol etmez.
/// Sözleşme: docs/ADV-Ortak-Sozlesmeler-v3.md §5.6. Gerçek gerçekleme Fatma Zehra'ya aittir; geliştirmede
/// Moodle.Infrastructure.Fakes.FakeAdvisorDecisionService kullanılır.</summary>
public interface IAdvisorDecisionService
{
    /// <param name="advisorUserId">null ise oturumdaki danışman. Başka bir danışman kimliğini yalnızca yönetici verebilir, aksi halde 403.</param>
    Task<IReadOnlyList<EnrolmentRequestInfo>> ListPendingAsync(int? advisorUserId = null, CancellationToken ct = default);

    /// <summary>
    /// Talep satırı FOR UPDATE ile kilitlenir → 401 → 404 → 403 (ADV-NFR-01) → 409 version_conflict
    /// → 409 adv_request_not_pending → 422 adv_reason_required (yalnızca Reject).
    /// Reject: öğrenci derste zaten etkin Student olarak kayıtlıysa 409 adv_already_enrolled.
    /// Approve (sözleşme §6): ADV kontenjan kilidi alınır; zorunlu ön şart yeniden değerlendirilir (K7), sağlanmıyorsa
    /// 409 adv_prerequisite_no_longer_met. Bağlayıcı sınır kilit altında okunup komuta verilir: Enrolled veya
    /// AlreadyActiveStudent → Approved; CapacityReached → 409 adv_course_full; ConflictingEnrolment →
    /// 409 adv_enrolment_conflict. 409 durumlarında talep Pending kalır.
    /// </summary>
    Task<EnrolmentRequestInfo> DecideAsync(int requestId, AdvisorDecisionRequest decision, CancellationToken ct = default);
}
