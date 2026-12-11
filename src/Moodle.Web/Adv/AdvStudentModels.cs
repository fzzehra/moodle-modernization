namespace Moodle.Web.Adv;

// YZ destekli (Claude Code). ADV 1 (Sinem) öğrenci uçlarının yanıtları; docs/ADV-Ortak-Sozlesmeler-v3.md §5.4 ve
// Moodle.Api.Advising.AdvEligibilityView ile aynı alanlar. Enum alanları API'de sayı olarak döner.

/// <summary>Sözleşmedeki EnrolmentRequestInfo. <c>Status</c>: 1 Pending, 2 Approved, 3 Rejected, 4 AutoApproved, 5 CourseDeleted.</summary>
public sealed record AdvStudentRequest(
    int Id, int CourseId, int StudentUserId, int Status, bool RequiresAdvisorApproval,
    int? DecidedByUserId, DateTimeOffset? DecidedAt, string? Reason, DateTimeOffset CreatedAt, long Version);

// Kural kaydı (PrerequisiteRuleInfo; Kind: 1 Hard, 2 Soft) ön şart yönetimi arayüzüyle ortaktır:
// AdvPrerequisiteRule, AdvApiClient.Prerequisites.cs (#175). Aynı sunucu şekli olduğu için ayrı kopya tutulmaz.

/// <summary>
/// Uygunluk yanıtındaki ön şart görünümü. <c>Status</c>: 1 Evaluated, 2 CourseNotFound. <c>UnmetHard</c>/<c>UnmetSoft</c>
/// yalnızca oturum sahibinin görebildiği derslere ait kuralları içerir; görüntülenemeyen dersler kimlik, ad ya da notla
/// değil yalnız <c>HasHidden*</c> göstergeleri ve sunucunun genel mesajıyla bildirilir (toplam sayı yoktur). Bu yüzden
/// boş <c>UnmetHard</c> ön şartın sağlandığı anlamına gelmez: karar <c>HardSatisfied</c> ve <c>CanSubmit</c>'tedir.
/// </summary>
public sealed record AdvPrerequisiteEvaluation(
    int StudentUserId, int CourseId, int Status,
    IReadOnlyList<AdvPrerequisiteRule> UnmetHard, IReadOnlyList<AdvPrerequisiteRule> UnmetSoft, bool HardSatisfied,
    bool HasHiddenHardPrerequisite = false, bool HasHiddenSoftPrerequisite = false, string? HiddenPrerequisiteMessage = null)
{
    public bool HasHiddenPrerequisite => HasHiddenHardPrerequisite || HasHiddenSoftPrerequisite;
}

/// <summary>CourseCapacityInfo. <c>MaxActiveStudents</c> null ise kontenjan sınırsızdır.</summary>
public sealed record AdvCapacity(int CourseId, int? MaxActiveStudents, int ActiveStudents, bool IsFull, int? Remaining);

/// <summary>GET courses/{id}/enrollment-eligibility yanıtı. Gönderme düğmesi yalnızca <c>CanSubmit</c> ile açılır.</summary>
public sealed record AdvEligibility(
    int CourseId,
    AdvPrerequisiteEvaluation Prerequisites,
    AdvCapacity Capacity,
    bool RequiresAdvisorApproval,
    bool AlreadyActiveStudent,
    bool HasConflictingEnrolment,
    AdvStudentRequest? PendingRequest,
    bool RequestCreateAllowed,
    bool CanSubmit)
{
    /// <summary>
    /// Yarım kalan otomatik onay: CRS kaydı yapılmış (etkin Student), danışman onayı gerektirmeyen kendi talebi Pending kalmış.
    /// Sunucu yalnız bu durumda aynı POST ile talebi tamamlar (200); askıdaki/çakışan kayıtta ya da kayıt yokken tamamlamaz
    /// (409), bu yüzden düğme o durumlarda gösterilmez. Kararı yine sunucu verir (kilit altında yeniden doğrular).
    /// </summary>
    public bool HasHalfFinishedRequest =>
        AlreadyActiveStudent && PendingRequest is { Status: AdvRequestStatus.Pending, RequiresAdvisorApproval: false };
}

/// <summary>
/// POST courses/{id}/enrollment-requests yanıtı (yeni talep ve kurtarma). <c>Created</c>: 201 ise true, 200 (var olan talep
/// tamamlandı) ise false. <c>SoftWarnings</c> yalnız görünür kuralları içerir; görüntülenemeyen önerilen ders
/// <c>HasHiddenSoftPrerequisite</c> ve <c>HiddenPrerequisiteMessage</c> ile bildirilir.
/// </summary>
public sealed record AdvSubmitResult(
    AdvStudentRequest Request, IReadOnlyList<AdvPrerequisiteRule> SoftWarnings, bool Created,
    bool HasHiddenSoftPrerequisite = false, string? HiddenPrerequisiteMessage = null);

/// <summary>Gizli ön şart için gösterilen genel uyarı. Metin sunucudan gelir; gösterge var ama metin yoksa yedek metin kullanılır.</summary>
public static class AdvHiddenPrerequisite
{
    public const string FallbackMessage = "This course has a prerequisite you do not have permission to view; contact your advisor.";

    public static string Message(string? serverMessage) =>
        string.IsNullOrWhiteSpace(serverMessage) ? FallbackMessage : serverMessage;
}

/// <summary>Talep durumları ve öğrenciye gösterilen Türkçe adları.</summary>
public static class AdvRequestStatus
{
    public const int Pending = 1;
    public const int Approved = 2;
    public const int Rejected = 3;
    public const int AutoApproved = 4;
    public const int CourseDeleted = 5;

    public static string Label(AdvStudentRequest request) => request.Status switch
    {
        Pending when request.RequiresAdvisorApproval => "Waiting for advisor approval",
        Pending => "Waiting for enrolment to complete",
        Approved => "Approved",
        Rejected => "Rejected",
        AutoApproved => "Approved automatically",
        CourseDeleted => "Course deleted",
        _ => "Unknown status"
    };
}
