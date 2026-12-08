using Moodle.Application.Abstractions;
using Moodle.Domain.Advising;

namespace Moodle.Application.Advising;

// YZ destekli (Claude Code): docs/ADV-Ortak-Sozlesmeler-v3.md §5.4 ile birebir.

public sealed record EnrolmentRequestInfo(
    int Id, int CourseId, int StudentUserId, EnrolmentRequestStatus Status, bool RequiresAdvisorApproval,
    int? DecidedByUserId, DateTimeOffset? DecidedAt, string? Reason, DateTimeOffset CreatedAt, long Version);

/// <param name="Created">Bu çağrı yeni bir talep satırı oluşturduysa true (HTTP 201); var olan kendi talebi tamamlanıp
/// döndürüldüyse false (HTTP 200).</param>
public sealed record EnrolmentRequestResult(
    EnrolmentRequestInfo Request, IReadOnlyList<PrerequisiteRuleInfo> SoftWarnings, bool Created = true);

public sealed record EnrolmentEligibility(
    int CourseId,
    PrerequisiteEvaluation Prerequisites,
    CourseCapacityInfo Capacity,
    bool RequiresAdvisorApproval,
    bool AlreadyActiveStudent,
    bool HasConflictingEnrolment,
    EnrolmentRequestInfo? PendingRequest)
{
    public bool CanSubmit => Prerequisites.HardSatisfied && !Capacity.IsFull
        && !AlreadyActiveStudent && !HasConflictingEnrolment && PendingRequest is null;
}

public enum AdvisorDecision { Approve = 1, Reject = 2 }

public sealed record AdvisorDecisionRequest(AdvisorDecision Decision, string? Reason, long Version);

public static class AdvErrorCodes
{
    /// <summary>422; mesaj sağlanmayan dersleri adıyla sayar.</summary>
    public const string PrerequisiteNotMet = "adv_prerequisite_not_met";
    /// <summary>409.</summary>
    public const string CourseFull = "adv_course_full";
    /// <summary>409.</summary>
    public const string AlreadyEnrolled = "adv_already_enrolled";
    /// <summary>409.</summary>
    public const string EnrolmentConflict = "adv_enrolment_conflict";
    /// <summary>409.</summary>
    public const string RequestPending = "adv_request_pending";
    /// <summary>409.</summary>
    public const string RequestNotPending = "adv_request_not_pending";
    /// <summary>422.</summary>
    public const string ReasonRequired = "adv_reason_required";
    /// <summary>409 (K7): danışman onayı anında zorunlu ön şart artık sağlanmıyor; talep Pending kalır.</summary>
    public const string PrerequisiteNoLongerMet = "adv_prerequisite_no_longer_met";
    /// <summary>409: var olan talebin dersi silinmiş ya da silinmekte (U-8, kilit altında okunur); talep değişmez, ADV temizliği
    /// onu CourseDeleted yapar. ADV 2 kararı ve ADV 1 yarım kalan onay/K4 kurtarması aynı kodu verir.</summary>
    public const string CourseDeleted = "adv_course_deleted";

    // Ön koşul yönetimi (ADV 1, Sinem). K9 ile onaylandı (08.12.2026).
    /// <summary>422: ders kendisine ön koşul olarak eklenemez.</summary>
    public const string PrerequisiteSelf = "adv_prerequisite_self";
    /// <summary>409: aynı (ders, gerekli ders) kuralı zaten var.</summary>
    public const string PrerequisiteDuplicate = "adv_prerequisite_duplicate";
    /// <summary>409: kural doğrudan ya da dolaylı bir döngü oluşturur.</summary>
    public const string PrerequisiteCycle = "adv_prerequisite_cycle";
    /// <summary>404 (K9): gerekli ders bulunamadı ya da çağıran onu göremiyor; iki durum ayırt edilmez.</summary>
    public const string CourseNotFound = "course_not_found";
}
