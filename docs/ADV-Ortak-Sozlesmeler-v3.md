# ADV ortak sözleşmeleri: paylaşım sürümü (v3, main `3da13b1` ile karşılaştırıldı)

**Durum:** Beş ortak arayüzün imzaları iş bölümü gereği kodlamadan önce paylaşılıyor. Repoda henüz ADV kodu yok (`Advising/` klasörleri boş). §8'deki K-1…K-7 teknik önerilerine ekipten cevap bekleniyor; onaylanmış sayılmaz. §9'daki main uyumsuzlukları da karara bağlanmadı.
**Dayanak:** WBS-1 §4.3, WBS-2 §3.3, WBS-4–7 iş bölümü ve "Ekipçe alınan kararlar" tablosu.

## 1. Kesinleşmiş ekip kararları (iş bölümü belgesi)

| Konu | Karar | Bu metinde |
|---|---|---|
| ADV ortak arayüzleri | `IPrerequisiteQuery` (PLAN da kullanır), `ICapacityQuery`, `IEnrolmentRequestService`, `IAdvisorDecisionService`, `ICourseEnrolmentCommand`. İmzaları Sinem kodlamadan önce paylaşır. | §5 |
| Kontenjan | ADV'de ders başına ayrı tablo. Sayım: dersin etkin öğrenci kayıtlarının tamamı (ADV-BUG-04 düzelir). Bekleyen talepler sayılmaz. Danışman onayında kontenjan satırı `FOR UPDATE` ile kilitlenip yeniden kontrol edilir; doluysa `409`. | §4 `CourseCapacity`, §5.2, §6 |
| Ön şart tamamlama | ADV'de "tamamlanan dersler" tablosu (öğrenci, ders, tarih, kaynak). Öğretmen veya yönetici işaretler. Moodle `course_completions` aktarımla taşınır. | §4 `CompletedCourse`, §7 |
| ADV-BR-01 | Karar bilgisi (karar veren, zaman, gerekçe) ADV kayıt talebinde. Kaydı kimin/ne zaman yaptığı CRS kayıt tablosuna `EnrolledBy`/`EnrolledAt` olarak eklenir; aktarımda `user_enrolments.modifierid`/`timecreated`'dan dolar, eski kayıtlarda boş kalabilir. | §4, §5.3, §7 |
| Onayda yetki | Onaylanmış talepte yetkiyi ADV kontrol eder; `ICourseEnrolmentCommand` ile yapılan kayıtta CRS `course.role.assign` yetkisini tekrar kontrol etmez. | §5.3, §5.6 |
| Roller ve kayıt yöntemleri | Self ve manuel kayıt tek yönteme düşer; aynı derste birden çok rolde en yetkili rol seçilir. | §5.3 (tek örtük manuel yöntem) |
| Kimlikler | Aktarım boş veritabanına, Moodle id'leri korunarak yapılır. | §7 |

## 2. Sorumluluk ve başlamak için gerekenler

| Konu | Sorumlu (iş bölümüne göre) |
|---|---|
| İskelet PR; ADV-FR-01, 02, 03, 06; ADV-BR-01–04; `IPrerequisiteQuery`, `ICapacityQuery`, `IEnrolmentRequestService`; CRS `ICourseEnrolmentCommand` + `EnrolledBy/EnrolledAt` migration'ı; `course_completions` aktarım adımı | Sinem |
| ADV-FR-04, 05, ADV-NFR-01; danışman rolü; `IAdvisorDecisionService` gerçeklemesi; onay sayfası | Fatma Zehra (Sinem'in iskelet PR'ını bekler) |
| ADV-FR-07 (alternatif öneri); PLAN-FR-01–05, PLAN-NFR-01; plan sayfaları | İrem (sahte gerçeklemeyle başlar, kimseyi beklemez) |
| ADV yeteneklerinin `CapabilityRules`'a eklenmesi | **Açık** (§9 U-6, K-4) |

**Fatma Zehra için gerekenler:** `IAdvisorDecisionService` (§5.6), `AdvisingContracts.cs` içindeki `EnrolmentRequestInfo`, `AdvisorDecision`, `AdvisorDecisionRequest`, `AdvErrorCodes` (§5.4), `EnrolmentRequest`, `AdvisorAssignment`, `CourseCapacity` varlıkları (§4), çağıracağı `ICourseEnrolmentCommand` ve sonuç türleri (§5.3), onay ve kontenjan protokolü (§6), `FakeCourseEnrolmentCommand`. K-7 onaylanırsa `IPrerequisiteQuery.EvaluateAsync` de gerekir.

**İrem için gerekenler:** `IPrerequisiteQuery` (tekli ve toplu), `PrerequisiteRuleInfo`, `PrerequisiteEvaluation`, `CompletedCourseInfo` (§5.1); `ICapacityQuery` (tekli ve toplu), `CourseCapacityInfo` (§5.2); `PrerequisiteKind` (§4); `FakePrerequisiteQuery`, `FakeCapacityQuery`. ADV-FR-07 sözleşmelere alan eklemez; toplu overload'lar yeterlidir. Geçişli ön şart zincirini PLAN kendisi kurar.

## 3. İskelet PR'ının kapsamı

1. `src/Moodle.Domain/Advising/`: enum'lar ve 5 entity (§4).
2. `src/Moodle.Application/Abstractions/`: `IPrerequisiteQuery`, `ICapacityQuery`, `ICourseEnrolmentCommand`.
3. `src/Moodle.Application/Advising/`: `IEnrolmentRequestService`, `IAdvisorDecisionService`, `AdvisingContracts.cs`.
4. `src/Moodle.Infrastructure/Fakes/`: `FakePrerequisiteQuery`, `FakeCapacityQuery`, `FakeCourseEnrolmentCommand`, `FakeEnrolmentRequestService`, `FakeAdvisorDecisionService`. Bellekte çalışır; `useDevelopmentFakes` ile DI'ye kaydedilir (varsayılan yapılandırma için §9 U-7).
5. Sahteler için birim testleri; mevcut `ArchitectureTests` geçmeli.
6. (K-6 onaylanırsa) `AdvDbContext` ve `InitialAdv` migration'ı.

PR'a dahil değil: gerçek servisler, API, sayfalar; CRS `CourseEnrolment.EnrolledBy/EnrolledAt`. Bu iki alan, migration'larıyla birlikte ayrı `sinem/crs-enrolment-audit` dalında eklendi (§9 U-1, U-10). `ICourseEnrolmentCommand` gerçeklemesi ileride bu alanları kullanacak.

## 4. Veri modeli: `src/Moodle.Domain/Advising/`

```csharp
namespace Moodle.Domain.Advising;

public enum PrerequisiteKind { Hard = 1, Soft = 2 }
public enum EnrolmentRequestStatus { Pending = 1, Approved = 2, Rejected = 3, AutoApproved = 4 }
public enum CompletionSource { Manual = 1, MoodleImport = 2 }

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

/// <summary>Ders başına kontenjan (ADV-FR-06, BR-03). PK CourseId. MaxActiveStudents null = sınırsız, değer verilmişse ≥ 1 (CHECK).
/// Danışman onayında bu satır FOR UPDATE ile kilitlenir (ekip kararı; ayrıntı §6).</summary>
public sealed class CourseCapacity
{
    public int CourseId { get; set; }
    public int? MaxActiveStudents { get; set; }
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

/// <summary>Kayıt talebi; karar veren, zaman ve gerekçe burada tutulur (ADV-FR-05).
/// Kısmi benzersiz indeks: (CourseId, StudentUserId) WHERE Status = Pending.</summary>
public sealed class EnrolmentRequest
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int StudentUserId { get; set; }
    public EnrolmentRequestStatus Status { get; set; }
    public bool RequiresAdvisorApproval { get; set; }
    public int? DecidedByUserId { get; set; }      // AutoApproved durumunda null
    public DateTimeOffset? DecidedAt { get; set; }
    public string? Reason { get; set; }            // Rejected için zorunlu
    public DateTimeOffset CreatedAt { get; set; }
    public long Version { get; set; }
}

/// <summary>Danışman ataması (WBS-2 §3.3.1). Davranışı Fatma Zehra'ya aittir.
/// Kısmi benzersiz indeks: (StudentUserId) WHERE Active. Geçmiş atamalar silinmez.</summary>
public sealed class AdvisorAssignment
{
    public int Id { get; set; }
    public int AdvisorUserId { get; set; }
    public int StudentUserId { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public bool Active { get; set; }
}
```

## 5. Ortak arayüzler ve DTO'lar

### 5.0 Ortak kurallar

- Tüm metotlar `Task<T>` döner; son parametre `CancellationToken ct = default`.
- Hatalar `AppException` ile fırlatılır. Main'deki fabrikalar: `NotFound(message)` 404, `Validation(code, message)` 422, `Conflict(code, message)` 409. 401/403 için `new AppException("not_authenticated", mesaj, 401)` / `new AppException("forbidden", mesaj, 403)`. Sürüm çakışması kodu `version_conflict` (ASG ve GRD ile aynı).
- Kimlik `ICurrentUser`'dan okunur. Sorgu arayüzleri yetki kontrolü yapmaz.
- Sağlayıcı hataları yayılır; hiçbir çağıran bunları erişimi genişletecek şekilde yorumlamaz.

### 5.1 `src/Moodle.Application/Abstractions/IPrerequisiteQuery.cs`

```csharp
using Moodle.Domain.Advising;

namespace Moodle.Application.Abstractions;

public sealed record PrerequisiteRuleInfo(
    int Id, int CourseId, int RequiredCourseId, PrerequisiteKind Kind, string? Note, long Version);

public sealed record CompletedCourseInfo(
    int StudentUserId, int CourseId, DateTimeOffset CompletedAt, CompletionSource Source);

public enum PrerequisiteEvaluationStatus { Evaluated = 1, CourseNotFound = 2 }

/// <summary>Yalnızca doğrudan kurallar değerlendirilir; geçişli zinciri PLAN kendisi kurar.</summary>
public sealed record PrerequisiteEvaluation(
    int StudentUserId,
    int CourseId,
    PrerequisiteEvaluationStatus Status,
    IReadOnlyList<PrerequisiteRuleInfo> UnmetHard,
    IReadOnlyList<PrerequisiteRuleInfo> UnmetSoft)
{
    /// <summary>CourseNotFound durumunda her zaman false. Soft kısıtlar bunu etkilemez.</summary>
    public bool HardSatisfied => Status == PrerequisiteEvaluationStatus.Evaluated && UnmetHard.Count == 0;
}

/// <summary>
/// ADV (Sinem): ön şartlar ve tamamlanan dersler. Kullananlar: ADV servisleri ve PLAN (İrem).
/// Salt okunurdur, yetki kontrolü yapmaz; öğrenci kimliğini çağıran doğrulamış olmalıdır.
/// Bir ön şart, (öğrenci, gerekli ders) için CompletedCourse kaydı varsa sağlanmış sayılır. GRD'ye bağımlılık yoktur.
/// Uygunluk kararı yalnızca EvaluateAsync ile verilir; ListRulesAsync'in boş dönmesi uygunluk anlamına gelmez.
/// studentUserId ≤ 0 ise AppException.Validation("invalid_user", "Geçersiz kullanıcı.").
/// </summary>
public interface IPrerequisiteQuery
{
    Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(int courseId, CancellationToken ct = default);
    Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default);
    Task<IReadOnlyList<CompletedCourseInfo>> ListCompletedCoursesAsync(int studentUserId, CancellationToken ct = default);
    Task<PrerequisiteEvaluation> EvaluateAsync(int studentUserId, int courseId, CancellationToken ct = default);

    /// <summary>Her benzersiz ders için, bilinmeyenler dahil (CourseNotFound), bir sonuç döner.</summary>
    Task<IReadOnlyList<PrerequisiteEvaluation>> EvaluateAsync(
        int studentUserId, IReadOnlyCollection<int> courseIds, CancellationToken ct = default);
}
```

### 5.2 `src/Moodle.Application/Abstractions/ICapacityQuery.cs`

```csharp
namespace Moodle.Application.Abstractions;

/// <param name="MaxActiveStudents">null = sınırsız.</param>
/// <param name="ActiveStudents">Rol Student, askıda değil, tarih aralığında olan tüm kayıtlar. Bekleyen talepler sayılmaz.</param>
public sealed record CourseCapacityInfo(int CourseId, int? MaxActiveStudents, int ActiveStudents)
{
    public bool IsFull => MaxActiveStudents is { } max && ActiveStudents >= max;
    public int? Remaining => MaxActiveStudents is { } max ? Math.Max(0, max - ActiveStudents) : null;
}

/// <summary>
/// ADV (Sinem): kilit almadan okunan anlık kontenjan görüntüsü; gösterim, erken red ve PLAN için kullanılır.
/// Bağlayıcı değildir: bağlayıcı değer ADV servislerince kilit altında okunur (§6) ve bağlayıcı kontrolü
/// ICourseEnrolmentCommand yapar.
/// </summary>
public interface ICapacityQuery
{
    /// <returns>Ders yoksa null.</returns>
    Task<CourseCapacityInfo?> GetAsync(int courseId, CancellationToken ct = default);

    /// <summary>Bilinmeyen dersler sonuçta yer almaz.</summary>
    Task<IReadOnlyList<CourseCapacityInfo>> GetAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default);
}
```

### 5.3 `src/Moodle.Application/Abstractions/ICourseEnrolmentCommand.cs`

```csharp
namespace Moodle.Application.Abstractions;

/// <param name="EnrolledByUserId">Otomatik onayda öğrencinin kendisi, danışman onayında kararı veren kişi.
/// CRS bu kişinin yetkisini kontrol etmez.</param>
/// <param name="MaxActiveStudents">Çağıran bu değeri kontenjan satırını FOR UPDATE ile kilitlemiş bir
/// transaction'da okumuş olmalı ve kilidi komut dönene kadar tutmalıdır (§6). null = sınırsız.</param>
public sealed record StudentEnrolmentCommand(int CourseId, int StudentUserId, int EnrolledByUserId, int? MaxActiveStudents);

public enum StudentEnrolmentOutcome
{
    Enrolled = 1,             // yeni Student kaydı yazıldı
    AlreadyActiveStudent = 2, // etkin Student kaydı zaten var; onay sayılır
    ConflictingEnrolment = 3, // askıda, süresi geçmiş, henüz başlamamış ya da başka rolde kayıt var; onay SAYILMAZ, hiçbir şey değiştirilmez
    CapacityReached = 4,      // kilit altındaki sayımda kontenjan dolu
}

public sealed record ExistingEnrolmentInfo(
    int EnrolmentId, string Role, bool Suspended, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt);

/// <param name="EnrolledAt">Enrolled durumunda dolu. AlreadyActiveStudent durumunda, eski veya aktarılmış
/// kayıtlarda null olabilir.</param>
public sealed record StudentEnrolmentResult(
    StudentEnrolmentOutcome Outcome, int? EnrolmentId, DateTimeOffset? EnrolledAt,
    int ActiveStudents, ExistingEnrolmentInfo? Existing);

/// <summary>
/// CRS (Sinem): öğrenciyi tek örtük manuel yöntemle Student rolüyle kaydeden iç komut.
/// HTTP'ye açılmaz. Yetki kontrolünü ADV yapar; bu komut IAccessPolicy'yi çağırmaz ve
/// course.role.assign yetkisini tekrar kontrol etmez.
/// Tek CRS transaction'ı içinde ders başına kilit alınır, sonra sırasıyla
/// (1) mevcut kayıt, (2) kontenjan kontrol edilir, (3) kayıt eklenir; EnrolledBy ve EnrolledAt yazılır.
/// Mevcut kayıt kontrolü kontenjan kontrolünden önce geldiği için tekrar denemeler idempotenttir.
/// Beklenen iş sonuçları exception değil, sonuç olarak döner. Ders yoksa veya silinmekteyse
/// AppException.NotFound; geçersiz girdi AppException.Validation.
/// </summary>
public interface ICourseEnrolmentCommand
{
    Task<StudentEnrolmentResult> EnrolStudentAsync(StudentEnrolmentCommand command, CancellationToken ct = default);
}
```

### 5.4 `src/Moodle.Application/Advising/AdvisingContracts.cs`

```csharp
using Moodle.Application.Abstractions;
using Moodle.Domain.Advising;

namespace Moodle.Application.Advising;

public sealed record EnrolmentRequestInfo(
    int Id, int CourseId, int StudentUserId, EnrolmentRequestStatus Status, bool RequiresAdvisorApproval,
    int? DecidedByUserId, DateTimeOffset? DecidedAt, string? Reason, DateTimeOffset CreatedAt, long Version);

public sealed record EnrolmentRequestResult(EnrolmentRequestInfo Request, IReadOnlyList<PrerequisiteRuleInfo> SoftWarnings);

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
    public const string PrerequisiteNotMet = "adv_prerequisite_not_met"; // 422, mesaj sağlanmayan dersleri adıyla sayar
    public const string CourseFull = "adv_course_full";                  // 409
    public const string AlreadyEnrolled = "adv_already_enrolled";        // 409
    public const string EnrolmentConflict = "adv_enrolment_conflict";    // 409
    public const string RequestPending = "adv_request_pending";          // 409
    public const string RequestNotPending = "adv_request_not_pending";   // 409
    public const string ReasonRequired = "adv_reason_required";          // 422
}
```

### 5.5 `src/Moodle.Application/Advising/IEnrolmentRequestService.cs`

```csharp
namespace Moodle.Application.Advising;

/// <summary>ADV 1 (Sinem): öğrencinin kayıt talebi (ADV-FR-02, 03, 06). Kimlik ICurrentUser'dan okunur;
/// görünmeyen veya bilinmeyen ders için 404.</summary>
public interface IEnrolmentRequestService
{
    Task<EnrolmentEligibility> GetEligibilityAsync(int courseId, CancellationToken ct = default);

    /// <summary>
    /// Kontrol sırası: 401 → 404 → 409 adv_already_enrolled / adv_enrolment_conflict → 409 adv_request_pending
    /// → 422 adv_prerequisite_not_met (talep oluşturulmaz) → 409 adv_course_full.
    /// Danışman onayı gerekiyorsa sonuç Pending olur. Gerekmiyorsa Pending satırı commit edilir, ardından komut
    /// çağrılır (kontenjan kilidinin otomatik onayda da alınması K-1'e bağlıdır): Enrolled veya
    /// AlreadyActiveStudent → AutoApproved; CapacityReached veya ConflictingEnrolment → satır silinir ve 409 döner.
    /// Yarım kalmış kendi Pending talebi varsa ve öğrenci etkin Student olarak kayıtlıysa, talep AutoApproved
    /// olarak tamamlanıp döner.
    /// </summary>
    Task<EnrolmentRequestResult> SubmitAsync(int courseId, CancellationToken ct = default);

    Task<IReadOnlyList<EnrolmentRequestInfo>> ListMineAsync(CancellationToken ct = default);

    /// <summary>Talep sahibi, talebin danışmanı veya yönetici okuyabilir; diğerleri için 404.</summary>
    Task<EnrolmentRequestInfo> GetAsync(int requestId, CancellationToken ct = default);
}
```

### 5.6 `src/Moodle.Application/Advising/IAdvisorDecisionService.cs`

```csharp
namespace Moodle.Application.Advising;

/// <summary>ADV 2 (Fatma Zehra): danışman kararı (ADV-FR-04, 05, ADV-NFR-01). Karar veren kimliği ICurrentUser'dan okunur.
/// Onaylanan taleplerde yetki kontrolünü bu servis yapar; ICourseEnrolmentCommand yetkiyi tekrar kontrol etmez.</summary>
public interface IAdvisorDecisionService
{
    /// <param name="advisorUserId">null ise oturumdaki danışman. Başka bir danışman kimliğini yalnızca yönetici verebilir, aksi halde 403.</param>
    Task<IReadOnlyList<EnrolmentRequestInfo>> ListPendingAsync(int? advisorUserId = null, CancellationToken ct = default);

    /// <summary>
    /// Talep satırı FOR UPDATE ile kilitlenir → 401 → 404 → 403 (ADV-NFR-01) → 409 version_conflict
    /// → 409 adv_request_not_pending → 422 adv_reason_required (yalnızca Reject).
    /// Reject: öğrenci derste zaten etkin Student olarak kayıtlıysa 409 adv_already_enrolled.
    /// Approve (§6): Enrolled veya AlreadyActiveStudent → Approved; CapacityReached → 409 adv_course_full;
    /// ConflictingEnrolment → 409 adv_enrolment_conflict. 409 durumlarında talep Pending kalır.
    /// </summary>
    Task<EnrolmentRequestInfo> DecideAsync(int requestId, AdvisorDecisionRequest decision, CancellationToken ct = default);
}
```

## 6. Onay ve kontenjan protokolü (danışman onayı)

Tek bir ADV transaction'ında:
1. Talep satırı `FOR UPDATE` ile kilitlenir; yetki, sürüm ve durum kontrolleri yapılır.
2. Kontenjan satırı `SELECT … FOR UPDATE` ile kilitlenir (**ekip kararı**). Kilitten önce satırın `INSERT … MaxActiveStudents = NULL ON CONFLICT DO NOTHING` ile oluşturulması **K-1'e bağlıdır, onaylanmadı**.
3. `ICourseEnrolmentCommand` çağrılır; CRS'de ayrı bir transaction'da, ders kilidi altında çalışır.
4. Talep güncellenir ve commit edilir (`CancellationToken.None`).

Kilit sırası: talep satırı → kontenjan satırı → CRS ders kilidi. CRS kilidi tutarken ADV'yi çağırmaz (main'de `course.deleted` uzantıları commit sonrası işçiyle iletiliyor, bu kurala uyuyor).

Kısmi başarısızlıkta (CRS commit edildi, ADV edilemedi) talep `Pending` kalır. Sonraki onay `AlreadyActiveStudent` alır ve talebi `Approved` yapar; ret 409 alır. Tutarsız durum yalnızca onaya dönüşebilir.

## 7. Aktarım eşlemesi (WBS-4)

| Moodle | Yeni sistem | Sorumlu | Dayanak |
|---|---|---|---|
| `user_enrolments.modifierid` / `timecreated` | `CourseEnrolment.EnrolledBy` / `EnrolledAt`; eski kayıtlarda boş olabilir; `modifierid = 0` → `null` | Seray (Veri aktarımı 1) | Ekip kararı (ADV-BR-01); `0 → null` Sinem'in önerisi |
| `course_completions` (`timecompleted` dolu) | `CompletedCourse`, `Source = MoodleImport` | Sinem (Seray'ın aktarım iskeletini bekler) | Ekip kararı |
| `enrol.customint3` (self) | `CourseCapacity.MaxActiveStudents`; `0` → `null` | Sinem | Ekip kararı değil, Sinem'in önerisi (§9 U-9) |

**Not (sabit Moodle revizyonundan doğrulandı):** Moodle `user_enrolments.modifierid` alanını kayıt oluşturulurken yazar (`enrollib.php:2145-2147`). `update_user_enrol()` her güncellemede bu alanın üzerine yazar (`enrollib.php:2261-2262`). Bu nedenle sonradan güncellenmiş Moodle kayıtlarında aktarılan `EnrolledBy` ilk kaydı yapanı değil, son değiştireni gösterir. Eşleme ekip kararıdır ve değiştirilmedi. Fark aktarım raporunda belirtilmeli (Seray'ın kapsamı).

## 8. Cevap bekleyen teknik öneriler (onaylanmadı)

| # | Konu | Öneri | Karar veren | Durum |
|---|---|---|---|---|
| K-1 | Kontenjan satırında FOR UPDATE: satır yoksa kilit oluşmaz; otomatik onay da aynı riski taşır | Kilitten önce satır `MaxActiveStudents = NULL` ile oluşturulsun; aynı protokol otomatik onayda da uygulansın | Ekip | Cevap bekliyor |
| K-2 | Etkin öğrenci sayısının kaynağı | `IEnrolmentQuery`'ye `CountActiveStudentsAsync` ve toplu sürümü eklensin (yeni arayüz değil) | Ekip / Sinem | Cevap bekliyor |
| K-3 | CRS elle kayıt ucu ve kontenjan | Aynı ders kilidini alsın ama kontenjanı uygulamasın; öğretmen ve yönetici kontenjanı aşabilsin | Ekip | Cevap bekliyor |
| K-4 | ADV yetenek adları ve rol eşlemesi | Yönetim yetenekleri `course.update` ile aynı rollere; karar yeteneği danışman ve yönetici rollerine | İrem (bkz. U-6) | Cevap bekliyor |
| K-5 | `RequiresAdvisorApproval` nerede tutulacak? | Ders başına ADV ayarı; tablo yeri ADV 2 ile birlikte belirlensin | Fatma Zehra / Sinem | Cevap bekliyor |
| K-6 | İskelet PR `AdvDbContext` + `InitialAdv` migration'ını içersin mi? | Evet; ADV 1 ve ADV 2 çakışan migration üretmesin | Ekip | Cevap bekliyor |
| K-7 | Onay anında zorunlu ön şart yeniden kontrol edilsin mi? | Evet; sağlanmıyorsa 422 | Fatma Zehra | Cevap bekliyor |

## 9. Güncel main ile uyumsuzluklar ve ek açık noktalar

Main ile uyumlu bulunanlar: Application → Domain bağımlılığı `ArchitectureTests`'e uygun; `course.role.assign` yeteneği mevcut; "etkin öğrenci" tanımı `CrsService.ListRequiredLearnerIdsAsync` ile aynı (Role = Student, askıda değil, tarih aralığında); modül başına ayrı DbContext deseni; `long Version` ASG ile aynı; `Infrastructure/Fakes/` klasörü mevcut.

| # | Konu | Main'deki durum | Etkisi | Durum |
|---|---|---|---|---|
| U-1 | `EnrolledBy`/`EnrolledAt` | `sinem/crs-enrolment-audit` dalında eklendi: nullable, varsayılansız sütunlar ve `20261205134752_CrsEnrolmentAudit` migration'ı | Ekip kararının (ADV-BR-01) CRS tarafı. Bu sütunları `ICourseEnrolmentCommand` gerçeklemesi ayrıca yazacak; o gerçekleme bu dala dahil değil | Bu dalda yapıldı |
| U-2 | CRS ders kilidi | `CrsService.EnrolAsync` kilit almıyor. Kilit `CrsCourseOperationRegistry.WithCourseLockAsync` içinde (`crs_courses … FOR UPDATE`, internal), ders silme de aynı kilidi kullanıyor | Komut gerçeklemesi bu kilidi almalı; elle kayıt ucu için K-3 | Açık (K-3) |
| U-3 | CRS hata türleri | `CrsService` `ArgumentException` / `KeyNotFoundException` / `CrsConflictException` fırlatıyor; `AppException`'a çeviri yalnız HTTP `CrsEndpointFilter`'da | Komut HTTP dışında çağrıldığı için `AppException`'ı kendisi fırlatmalı (§5.3 sözleşmesi) | Gerçeklemede dikkat |
| U-4 | `AppException` fabrikaları | Yalnız `NotFound`, `Validation(code, message)`, `Conflict`; 401/403 fabrikası yok | v3'teki tek argümanlı `Validation("invalid_user")` iki argümana düzeltildi (§5.1) | Düzeltildi |
| U-5 | Etkin öğrenci sayımı | Sayım metodu yok. `IEnrolmentQuery.ListEnrolledUserIdsAsync` tüm rolleri döndürür, kullanılmamalı. Doğru tanım ASG sözleşmesi `IAssignmentLearnerQuery`'de | `ICapacityQuery` gerçeklemesinin kaynağı belirsiz | Açık (K-2) |
| U-6 | ADV yetkisi | `CapabilityRules`'ta danışman rolü ve ADV yeteneği yok. v3 bunu İrem'e veriyor; iş bölümü "danışman rolü"nü Fatma Zehra'nın ADV 2 işine yazıyor, `CapabilityRules` AUTH kodu | Kimin ekleyeceği ve rol modeli belirsiz | Açık (K-4 ile birlikte ekip cevabı) |
| U-7 | Varsayılan DI kaydı | `useDevelopmentFakes` yalnız `Development:UseFakeIdentity` açıkken true. v3 ADV sahtelerini yalnız bu bayrakla kaydediyor | Gerçek servisler gelene kadar varsayılan yapılandırmada ADV/PLAN servisleri çözümlenemez (ASG'de `Unavailable*` fallback örneği var) | Açık |
| U-8 | Ders silme | ADV tabloları `CourseId`'ye FK'siz bağlı (ayrı DbContext). Main `course.deleted`'ı `ICrsEventExtension` ile iletiyor; v3'te ADV uzantısı yok | Silinen dersin talep, kontenjan, ön şart ve tamamlama satırları kalır | Açık |
| U-9 | Aktarım sahipliği ve kontenjan eşlemesi | v3 §6 aktarımı WBS-7/Sinem altında gösteriyordu; iş bölümünde aktarım WBS-4, `EnrolledBy/EnrolledAt` Seray'da. `customint3` Moodle'da self-enrol örneği başınadır (ADV-BUG-04); bir derste birden çok örnek olabilir | Sahiplik §7'de düzeltildi; `customint3` eşlemesi ekip kararı değil | Sahiplik düzeltildi, eşleme açık |
| U-10 | `EnrolledBy/EnrolledAt`'in kapsamı | Ekip kararı CRS kayıt tablosunun genelinden söz ediyor; v3 yalnız komutun yazdığını söylüyor | **Önerilen çözüm (Sinem'in alanı, `sinem/crs-enrolment-audit`):** mevcut elle kayıt ucu `POST /courses/{id}/enrolments` da iki alanı doldurur. `EnrolledBy` oturumdaki kullanıcı, `EnrolledAt` sunucu zamanıdır. İstemci bu alanları gönderemez (`400`). Güncellemeler bu alanları değiştirmez. Eski kayıtlar ve örnek veri `null` kalır | Öneri uygulandı; ekip cevabı bekleniyor |
