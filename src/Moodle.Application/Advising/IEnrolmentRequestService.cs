namespace Moodle.Application.Advising;

/// <summary>ADV 1 (Sinem): öğrencinin kayıt talebi (ADV-FR-02, 03, 06). Kimlik ICurrentUser'dan okunur;
/// görünmeyen veya bilinmeyen ders için 404. Sözleşme: docs/ADV-Ortak-Sozlesmeler-v3.md §5.5.
/// Gerçek servis bu aşamada yoktur; geliştirmede Moodle.Infrastructure.Fakes.FakeEnrolmentRequestService kullanılır.</summary>
public interface IEnrolmentRequestService
{
    Task<EnrolmentEligibility> GetEligibilityAsync(int courseId, CancellationToken ct = default);

    /// <summary>
    /// Kontrol sırası: 401 → 404 → 409 adv_already_enrolled / adv_enrolment_conflict → 409 adv_request_pending
    /// → 422 adv_prerequisite_not_met (talep oluşturulmaz) → 409 adv_course_full.
    /// Danışman onayı (ders bazlı CourseCapacity.RequiresAdvisorApproval, varsayılan false; K5) gerekiyorsa sonuç
    /// Pending olur. Gerekmiyorsa Pending satırı commit edilir; ardından yeni bir ADV transaction'ında ADV kontenjan
    /// kilidi alınır, sınır kilit altında okunur ve komut çağrılır (K1, sözleşme §6): Enrolled veya
    /// AlreadyActiveStudent → AutoApproved; CapacityReached veya ConflictingEnrolment → satır silinir ve 409 döner.
    /// Yarım kalmış kendi Pending talebi varsa ve öğrenci etkin Student olarak kayıtlıysa, talep AutoApproved
    /// olarak tamamlanıp döner (<see cref="EnrolmentRequestResult.Created"/> = false); ders kilit altında silinmiş ya da
    /// siliniyorsa 409 <see cref="AdvErrorCodes.CourseDeleted"/>.
    /// </summary>
    Task<EnrolmentRequestResult> SubmitAsync(int courseId, CancellationToken ct = default);

    /// <summary>
    /// Yalnızca yarım kalmış otomatik onayı kurtarır; yeni talep oluşturmaz ve CRS'ye yazmaz. HTTP katmanı bunu
    /// <c>adv.request.create</c> (K4) reddedildiğinde çağırır: yarım kalan onayda öğrenci zaten etkin Student olduğu için
    /// K4 <see cref="SubmitAsync"/>'e izin vermez. Tamamlanan kayıt oturum sahibinin bu dersteki, danışman onayı
    /// gerektirmeyen Pending talebidir; öğrencinin etkin Student kaydı kilit altında yeniden doğrulanır (§6 sırası:
    /// talep satırı → K1 → U-8 yaşam döngüsü → CRS kayıt satırı).
    /// Dönüş: tamamlanan talep (<see cref="EnrolmentRequestResult.Created"/> = false). Kilit beklenirken eşzamanlı bir
    /// çağrı aynı talebi tamamladıysa yine o talep döner. Kurtarılacak talep yoksa, çağıran site yöneticisiyse ya da
    /// kayıt artık etkin Student değilse <c>null</c> döner ve hiçbir şey yazılmaz. Oturum yoksa 401; ders kilit altında
    /// silinmiş ya da siliniyorsa (U-8) 409 <see cref="AdvErrorCodes.CourseDeleted"/> ve talep değişmez.
    /// </summary>
    Task<EnrolmentRequestResult?> CompleteOwnHalfFinishedAsync(int courseId, CancellationToken ct = default);

    Task<IReadOnlyList<EnrolmentRequestInfo>> ListMineAsync(CancellationToken ct = default);

    /// <summary>Talep sahibi, talebin danışmanı veya yönetici okuyabilir; diğerleri için 404.</summary>
    Task<EnrolmentRequestInfo> GetAsync(int requestId, CancellationToken ct = default);
}
