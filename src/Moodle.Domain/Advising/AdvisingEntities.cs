namespace Moodle.Domain.Advising;

// YZ destekli (Claude Code): ADV veri modeli, docs/ADV-Ortak-Sozlesmeler-v3.md §4 ile birebir.
// Ders ve kullanıcı kimlikleri başka modüllere (CRS, AUTH) aittir; bu varlıklar yabancı anahtar kurmaz.
// Kalıcılık: Moodle.Infrastructure.Advising.AdvDbContext ve InitialAdv migration'ı (K6). Aşağıda anılan
// indeks ve CHECK kısıtları orada uygulanır.

/// <summary>Ders-arası ön şart (ADV-FR-01, 03). Benzersiz (CourseId, RequiredCourseId); CHECK CourseId ≠ RequiredCourseId.</summary>
public sealed class PrerequisiteRule
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int RequiredCourseId { get; set; }
    public PrerequisiteKind Kind { get; set; }
    public string? Note { get; set; }
    public long Version { get; set; }
}

/// <summary>Ders başına ADV ayarı: kontenjan (ADV-FR-06, BR-03) ve danışman onayı (K5). PK CourseId.
/// Satır yoksa ders sınırsızdır ve danışman onayı istemez. MaxActiveStudents null = sınırsız, değer verilmişse ≥ 1 (CHECK).
/// Eşzamanlılık bu satırla değil, ders başına ADV danışma kilidiyle sağlanır (K1; sözleşme §6), satırın var olması gerekmez.</summary>
public sealed class CourseCapacity
{
    public int CourseId { get; set; }
    public int? MaxActiveStudents { get; set; }

    /// <summary>K5: ders bazlı, varsayılan false.</summary>
    public bool RequiresAdvisorApproval { get; set; }

    public long Version { get; set; }
}

/// <summary>Tamamlanan ders. Öğretmen veya yönetici işaretler, ya da Moodle course_completions'tan aktarılır.
/// Benzersiz (StudentUserId, CourseId).</summary>
public sealed class CompletedCourse
{
    public int Id { get; set; }
    public int StudentUserId { get; set; }
    public int CourseId { get; set; }
    public DateTimeOffset CompletedAt { get; set; }
    public CompletionSource Source { get; set; }
}

/// <summary>Kayıt talebi; karar veren, zaman ve gerekçe burada tutulur (ADV-FR-05, ADV-BR-01).
/// Kısmi benzersiz indeks: (CourseId, StudentUserId) WHERE Status = Pending.</summary>
public sealed class EnrolmentRequest
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int StudentUserId { get; set; }
    public EnrolmentRequestStatus Status { get; set; }
    public bool RequiresAdvisorApproval { get; set; }

    /// <summary>AutoApproved durumunda null.</summary>
    public int? DecidedByUserId { get; set; }

    public DateTimeOffset? DecidedAt { get; set; }

    /// <summary>Time of the CRS course deletion event, independent of the decision history.</summary>
    public DateTimeOffset? CourseDeletedAt { get; set; }

    /// <summary>Rejected için zorunlu.</summary>
    public string? Reason { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public long Version { get; set; }
}

/// <summary>Danışman ataması (WBS-2 §3.3.1). Davranışı Fatma Zehra'ya (ADV 2) aittir.
/// Kısmi benzersiz indeks: (StudentUserId) WHERE Active. Geçmiş atamalar silinmez.</summary>
public sealed class AdvisorAssignment
{
    public int Id { get; set; }
    public int AdvisorUserId { get; set; }
    public int StudentUserId { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public bool Active { get; set; }
}
