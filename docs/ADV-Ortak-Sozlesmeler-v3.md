# ADV ortak sözleşmeleri: paylaşım sürümü (v3, main `623ede2` ile karşılaştırıldı)

**Durum:** K1–K7 ekipçe karara bağlandı (§8). İskelet (§3) bu kararlarla uyumlu: beş varlık, sözleşme türleri, beş arayüz, yalnızca geliştirme/test sahteleri, `AdvDbContext` ve `InitialAdv` migration'ı. Gerçek servisler, API ve sayfalar sonraki aşamadadır; K1 kilit protokolü (§6) onlar için bağlayıcıdır.
**Dayanak:** WBS-1 §4.3, WBS-2 §3.3, WBS-4–7 iş bölümü ve "Ekipçe alınan kararlar" tablosu.

## 1. Kesinleşmiş ekip kararları (iş bölümü belgesi)

| Konu | Karar | Bu metinde |
|---|---|---|
| ADV ortak arayüzleri | `IPrerequisiteQuery` (PLAN da kullanır), `ICapacityQuery`, `IEnrolmentRequestService`, `IAdvisorDecisionService`, `ICourseEnrolmentCommand`. İmzaları Sinem kodlamadan önce paylaşır. | §5 |
| Kontenjan | ADV'de ders başına ayrı tablo. Sayım: kontenjandan sayılan Student kayıtları; askıdaki ve süresi dolmuş kayıtlar hariç, ileri tarihli kayıtlar dahil (K2, 06.12.2026 güncellemesi; ADV-BUG-04 düzelir). Bekleyen talepler sayılmaz. Onayda kontenjan kilit altında yeniden kontrol edilir; doluysa `409`. Kilit yöntemi K1 ile ders başına ADV danışma kilidi oldu (§6). | §4 `CourseCapacity`, §5.2, §6 |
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
| ADV yeteneklerinin `CapabilityRules`'a eklenmesi | İrem (K4; main'e birleşti) |

**Fatma Zehra için gerekenler:** `IAdvisorDecisionService` (§5.6), `AdvisingContracts.cs` içindeki `EnrolmentRequestInfo`, `AdvisorDecision`, `AdvisorDecisionRequest`, `AdvErrorCodes` (§5.4), `EnrolmentRequest`, `AdvisorAssignment`, `CourseCapacity` varlıkları (§4), çağıracağı `ICourseEnrolmentCommand` ve sonuç türleri (§5.3), onay ve kontenjan protokolü (§6), `FakeCourseEnrolmentCommand`, `IPrerequisiteQuery.EvaluateAsync` (K7), `AdvDbContext` ve `AdvCourseCapacityLock` (K1).

**İrem için gerekenler:** `IPrerequisiteQuery` (tekli ve toplu), `PrerequisiteRuleInfo`, `PrerequisiteEvaluation`, `CompletedCourseInfo` (§5.1); `ICapacityQuery` (tekli ve toplu), `CourseCapacityInfo` (§5.2); `PrerequisiteKind` (§4); `FakePrerequisiteQuery`, `FakeCapacityQuery`. ADV-FR-07 sözleşmelere alan eklemez; toplu overload'lar yeterlidir. Geçişli ön şart zincirini PLAN kendisi kurar.

## 3. İskelet PR'ının kapsamı

1. `src/Moodle.Domain/Advising/`: enum'lar ve 5 entity (§4).
2. `src/Moodle.Application/Abstractions/`: `IPrerequisiteQuery`, `ICapacityQuery`, `ICourseEnrolmentCommand`.
3. `src/Moodle.Application/Advising/`: `IEnrolmentRequestService`, `IAdvisorDecisionService`, `AdvisingContracts.cs`.
4. `src/Moodle.Infrastructure/Fakes/`: `FakePrerequisiteQuery`, `FakeCapacityQuery`, `FakeCourseEnrolmentCommand`, `FakeEnrolmentRequestService`, `FakeAdvisorDecisionService`. Bellekte çalışır. Yalnızca `useDevelopmentFakes` açıkken çözülür; bu bayrak yalnızca Development/Testing ortamında `Development:UseFakeIdentity=true` ile açılır. Kapalıyken ADV arayüzleri açık `InvalidOperationException` verir, sessizce sahteye düşmez.
5. Sahteler için birim testleri; mevcut `ArchitectureTests` geçmeli.
6. `src/Moodle.Infrastructure/Advising/`: `AdvDbContext`, `InitialAdv` migration'ı (K6), `AdvCourseCapacityLock` (K1). `Database:Initialize` açıkken başlangıçta uygulanır.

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

/// <summary>Ders başına ADV ayarı: kontenjan (ADV-FR-06, BR-03) ve danışman onayı (K5). PK CourseId.
/// Satır yoksa ders sınırsızdır ve danışman onayı istemez. MaxActiveStudents null = sınırsız, değer verilmişse ≥ 1 (CHECK).
/// Eşzamanlılık bu satırla değil, ders başına ADV danışma kilidiyle sağlanır (K1, §6).</summary>
public sealed class CourseCapacity
{
    public int CourseId { get; set; }
    public int? MaxActiveStudents { get; set; }
    public bool RequiresAdvisorApproval { get; set; }   // K5: ders bazlı, varsayılan false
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

**Veritabanı (`InitialAdv`):** tablolar `adv_prerequisite_rules`, `adv_course_capacities`, `adv_completed_courses`, `adv_enrolment_requests`, `adv_advisor_assignments`. Enum'lar sayısal saklanır ve CHECK ile sınırlanır. Kısıtlar: yukarıdaki benzersiz ve kısmi benzersiz indeksler, ön şartta kendine başvuru yasağı, kontenjan ≥ 1, ret gerekçesi zorunlu. Kararla ilgili CHECK'ler: `DecidedAt` yalnızca Pending'de boştur; `DecidedByUserId` yalnızca Approved/Rejected'da doludur; danışman kendine atanamaz. `Version` sütunları eşzamanlılık belirtecidir. Yabancı anahtar yoktur.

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
/// <param name="ActiveStudents">Kontenjandan sayılan kayıtlar (K2): rol Student, askıda değil, süresi dolmamış; ileri tarihli
/// kayıtlar dahil. Bekleyen talepler sayılmaz. Alan adı sözleşme uyumu için korunur.</param>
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
/// <param name="MaxActiveStudents">Çağıran bu değeri ADV kontenjan kilidini aldığı ADV transaction'ında okumuş
/// olmalı ve kilidi komut dönene kadar tutmalıdır (§6). null = sınırsız.</param>
/// <param name="AllowOverCapacity">K3: yetkili manuel kayıt kontenjanı aşabilir; aşım loglanır. Kilit protokolü aynıdır.</param>
public sealed record StudentEnrolmentCommand(
    int CourseId, int StudentUserId, int EnrolledByUserId, int? MaxActiveStudents, bool AllowOverCapacity = false);

public enum StudentEnrolmentOutcome
{
    Enrolled = 1,             // yeni Student kaydı yazıldı
    AlreadyActiveStudent = 2, // etkin Student kaydı zaten var; onay sayılır
    ConflictingEnrolment = 3, // askıda, süresi geçmiş, henüz başlamamış ya da başka rolde kayıt var; onay SAYILMAZ, hiçbir şey değiştirilmez
    CapacityReached = 4,      // kilit altındaki sayımda kontenjan dolu (AllowOverCapacity = false iken)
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
/// Tek CRS transaction'ı içinde mevcut CRS ders kilidi (crs_courses satırı FOR UPDATE) alınır, sonra sırasıyla
/// (1) mevcut kayıt, (2) kontenjan (K2: rol Student, askıda değil, süresi dolmamış; ileri tarihli dahil) kontrol edilir, (3) kayıt eklenir; EnrolledBy ve
/// EnrolledAt yazılır. Komut ADV kontenjan kilidini ALMAZ ve ADV'yi çağırmaz (K1, §6).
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
    public const string PrerequisiteNoLongerMet = "adv_prerequisite_no_longer_met"; // 409 (K7), talep Pending kalır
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
    /// Danışman onayı (ders bazlı, varsayılan false; K5) gerekiyorsa sonuç Pending olur. Gerekmiyorsa Pending satırı
    /// commit edilir; ardından yeni bir ADV transaction'ında ADV kontenjan kilidi alınır, sınır kilit altında okunur ve
    /// komut çağrılır (K1, §6): Enrolled veya AlreadyActiveStudent → AutoApproved; CapacityReached veya
    /// ConflictingEnrolment → satır silinir ve 409 döner.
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
    /// Approve (§6): ADV kontenjan kilidi alınır; zorunlu ön şart yeniden değerlendirilir (K7), sağlanmıyorsa
    /// 409 adv_prerequisite_no_longer_met. Sınır kilit altında okunup komuta verilir: Enrolled veya AlreadyActiveStudent
    /// → Approved; CapacityReached → 409 adv_course_full; ConflictingEnrolment → 409 adv_enrolment_conflict.
    /// 409 durumlarında talep Pending kalır.
    /// </summary>
    Task<EnrolmentRequestInfo> DecideAsync(int requestId, AdvisorDecisionRequest decision, CancellationToken ct = default);
}
```

## 6. Kontenjan kilit protokolü (K1, kesin)

**Kilit:** ders başına ADV kontenjan kilidi `pg_advisory_xact_lock(0x41445643 'ADVC', courseId)`. Yalnızca `AdvCourseCapacityLock.AcquireAsync` ile, `AdvDbContext`'in açık transaction'ında alınır. Transaction bitince kendiliğinden bırakılır. Kontenjan satırının var olmasını gerektirmez; satır yoksa ders sınırsızdır.

**Tek sahip kuralı:** bu anahtarı yalnızca ADV bağlantısı ister. CRS, `ICourseEnrolmentCommand` dahil, bu anahtarı asla istemez. CRS kendi bağlantısında yalnızca mevcut ders kilidini (`crs_courses … FOR UPDATE`) alır.

**Gerekçe:** ADV ve CRS ayrı `DbContext`/bağlantı/transaction kullanır. Aynı istek ADV bağlantısında tuttuğu bir kilidi (danışma kilidi ya da `crs_courses` satırı) CRS bağlantısında yeniden isterse, ikinci bağlantı ilkini bekler. İlki de uygulama kodunda ikincinin dönmesini bekler. PostgreSQL bu bekleyişi göremez, deadlock tespit edilmez ve istek askıda kalır (Zehra'nın uyarısı). İki ayrı kaynak ve sabit sıra bu durumu dışlar:
- ADV danışma kilidi sınırı dondurur. Kontenjan değiştirme de aynı kilidi alır; bu yüzden komuta verilen sınır, komut dönene kadar bayatlamaz.
- CRS ders kilidi sayımı dondurur. Sayım ve ekleme aynı CRS transaction'ında yapılır; kilidi almayan elle kayıt yolları da bu kilitle sıralanır, böylece sayım her zaman doğrudur.
- Danışma kilidi, eski K-1 önerisindeki `FOR UPDATE` satır kilidinin "satır yoksa kilit yok" açığını taşımaz; satırı önceden oluşturmak gerekmez.
- Kilitler aynı veritabanında olmalıdır: `ADV_CONNECTION_STRING` ile `CRS_CONNECTION_STRING` aynı veritabanını göstermelidir (varsayılan `ConnectionStrings__Default`).

**Kilit sırası (bütün yollar):** talep satırı (`FOR UPDATE`, ADV) → ADV kontenjan kilidi (ADV) → CRS ders kilidi (CRS, komutun içinde). CRS kilit tutarken ADV'yi çağırmaz ve ADV kilidi istemez (`course.deleted` uzantıları commit sonrası işçiyle iletilir).

| Yol | ADV transaction'ında | Ardından |
|---|---|---|
| Danışman onayı (ADV 2) | talep `FOR UPDATE` → yetki/sürüm/durum → ADV kilidi → K7 ön şart yeniden değerlendirme → sınır okunur | komut (`AllowOverCapacity = false`); talep güncellenir, commit (`CancellationToken.None`) |
| Otomatik onay (ADV 1) | (1. tx) Pending satırı commit edilir; (2. tx) ADV kilidi → sınır okunur | komut; talep AutoApproved ya da satır silinir, commit |
| Yetkili manuel Student kaydı (K3) | ADV kilidi → sınır okunur | komut (`AllowOverCapacity = true`); aşım komutta uyarı olarak loglanır |
| Kontenjan / onay ayarı değiştirme | ADV kilidi → `CourseCapacity` güncellenir | commit |

**Kısmi başarısızlık:** CRS commit edilir ama ADV edilemezse talep `Pending` kalır. Sonraki onay `AlreadyActiveStudent` alır ve talebi `Approved` yapar; ret `409` alır. Tutarsız durum yalnızca onaya dönüşebilir.

**Uygulama (CRS tarafı, `sinem/adv-crs-enrolment`):** `CrsCourseEnrolmentCommand` gerçek komuttur; yalnızca CRS ders kilidini alır. ADV ayağı `IStudentCapacityGate` / `AdvStudentCapacityGate` ile sağlanır: ADV kilidi alınır, sınır okunur, CRS yazımı kilit tutulurken çalışır. `CrsService.EnrolAsync` (elle Student kaydı) bu kapıdan geçer. `UpdateEnrolmentAsync` sonucu kontenjandan sayılan (ileri tarihli dahil) her gerçek yazımda kapıdan geçer; önceki durum kilit altında yeniden okunur. Böylece eşzamanlı askıya alınmış bir kaydın kilitsiz yoldan yeniden sayılır hâle gelmesi engellenir. Değişiklik yapmayan güncelleme (CRS-NFR-05) ve sonucu sayılmayan güncelleme sayımı artıramaz; bunlar kilitsiz kalır. Bu yollar yetkili kayıttır: kontenjanı aşabilir, aşım yalnızca tamsayı alanlarla loglanır (K3).

**Aynı veritabanı:** `AdvDbContext`, K6 güvenlik düzeltmesindeki `AdvDatabaseConfiguration` ile yapılandırılır (kodda kimlik bilgisi yok; eksikse hata bağlantı açılışında). Kapı her çağrıda, hiçbir yazımdan önce ADV ve CRS bağlantı dizelerinin aynı sunucu, port ve veritabanını gösterdiğini doğrular. Göstermiyorsa değer içermeyen bir hatayla durur.

**`StartsAt` (kapandı, K2 güncellemesi 06.12.2026):** Ekip, ileri tarihli Student kayıtlarının da kontenjandan sayılmasına karar verdi. Bu kayıtlar oluşturulurken ya da güncellemeyle sayılır hâle gelirken kilide katılır ve o anda sayılır. Tarihi geldiğinde yazım olmadan etkinleşmeleri sayımı değiştirmez, bu yüzden loglanmayan aşım oluşmaz. Kontenjan sayımı (`CrsCourseEnrolmentCommand.CountsTowardCapacity`) "etkin öğrenci" tanımından (`IsActiveStudent`) ayrıdır. "Zaten kayıtlı" ve yarım kalan onay kararları `IsActiveStudent` ile verilmeye devam eder; ileri tarihli kayıt bu kararlarda çakışan kayıttır (`ConflictingEnrolment`). Kayıt komutu (ADV yolu) ileri tarihli kayıt oluşturmaz.

**Testler:** `CrsCourseEnrolmentCommandPostgresTests` ve `AdvPostgresTests`. Kilit açık transaction ister; aynı ders commit edilene kadar sıralanır, başka ders bağımsızdır; aynı bağlantıda yeniden alınabilir.

## 7. Aktarım eşlemesi (WBS-4)

| Moodle | Yeni sistem | Sorumlu | Dayanak |
|---|---|---|---|
| `user_enrolments.modifierid` / `timecreated` | `CourseEnrolment.EnrolledBy` / `EnrolledAt`; eski kayıtlarda boş olabilir; `modifierid = 0` → `null` | Seray (Veri aktarımı 1) | Ekip kararı (ADV-BR-01); `0 → null` Sinem'in önerisi |
| `course_completions` (`timecompleted` dolu) | `CompletedCourse`, `Source = MoodleImport` | Sinem (Seray'ın aktarım iskeletini bekler) | Ekip kararı |
| `enrol.customint3` (self) | `CourseCapacity.MaxActiveStudents`; `0` → `null` | Sinem | Ekip kararı değil, Sinem'in önerisi (§9 U-9) |

**Not (sabit Moodle revizyonundan doğrulandı):** Moodle `user_enrolments.modifierid` alanını kayıt oluşturulurken yazar (`enrollib.php:2145-2147`). `update_user_enrol()` her güncellemede bu alanın üzerine yazar (`enrollib.php:2261-2262`). Bu nedenle sonradan güncellenmiş Moodle kayıtlarında aktarılan `EnrolledBy` ilk kaydı yapanı değil, son değiştireni gösterir. Eşleme ekip kararıdır ve değiştirilmedi. Fark aktarım raporunda belirtilmeli (Seray'ın kapsamı).

## 8. Ekip kararları (K1–K7)

| # | Konu | Karar | Uygulandığı yer |
|---|---|---|---|
| K1 | Kontenjan yarışı | Zehra `pg_advisory_xact_lock` önerdi, yöntem seçimini bize bıraktı. Ders başına ADV danışma kilidi, tek sahip ADV bağlantısı; CRS kendi ders kilidini alır, ADV kilidini asla almaz | §6, `AdvCourseCapacityLock` |
| K2 | Sayılan kayıtlar | Rol Student, askıda değil, süresi dolmamış kayıtlar sayılır; ileri tarihli kayıtlar dahildir (06.12.2026 güncellemesi; önceki karar ileri tarihlileri saymıyordu). Diğer roller sayılmaz | §5.2, §5.3, §6, `CrsCourseEnrolmentCommand.CountsTowardCapacity`, sahte komut |
| K3 | Yetkili manuel kayıt | Kontenjanı aşabilir, aynı kilit protokolüne katılır, aşım loglanır | `StudentEnrolmentCommand.AllowOverCapacity`, §6 |
| K4 | Yetenekler | `adv.request.create` öğrenci, `adv.request.decide` atanmış danışman, `adv.prerequisite.manage` ve `adv.capacity.manage` öğretmen/yönetici. Danışmanlık ders rolü değildir; ADV atama verisiyle ayrıca doğrulanır | `CapabilityRules` (İrem, main'de) |
| K5 | `RequiresAdvisorApproval` | Ders bazlı, varsayılan false | `CourseCapacity.RequiresAdvisorApproval` (DB varsayılanı false) |
| K6 | Kalıcılık | `AdvDbContext` ve `InitialAdv` iskelet PR'ına dahil | `src/Moodle.Infrastructure/Advising/` |
| K7 | Onayda yeniden kontrol | Zorunlu ön şart ve kontenjan yeniden kontrol edilir; başarısızlıkta 409, talep Pending kalır | §5.6, `adv_prerequisite_no_longer_met` |

## 9. Güncel main ile uyumsuzluklar ve ek açık noktalar

Main ile uyumlu bulunanlar: Application → Domain bağımlılığı `ArchitectureTests`'e uygun; `course.role.assign` yeteneği mevcut; "etkin öğrenci" tanımı `CrsService.ListRequiredLearnerIdsAsync` ile aynı (Role = Student, askıda değil, tarih aralığında); modül başına ayrı DbContext deseni; `long Version` ASG ile aynı; `Infrastructure/Fakes/` klasörü mevcut.

| # | Konu | Main'deki durum | Etkisi | Durum |
|---|---|---|---|---|
| U-1 | `EnrolledBy`/`EnrolledAt` | `sinem/crs-enrolment-audit` dalında eklendi: nullable, varsayılansız sütunlar ve `20261205134752_CrsEnrolmentAudit` migration'ı | Ekip kararının (ADV-BR-01) CRS tarafı. Bu sütunları `ICourseEnrolmentCommand` gerçeklemesi ayrıca yazacak; o gerçekleme bu dala dahil değil | Bu dalda yapıldı |
| U-2 | CRS ders kilidi | `CrsService.EnrolAsync` kilit almıyor. Kilit `CrsCourseOperationRegistry.WithCourseLockAsync` içinde (`crs_courses … FOR UPDATE`, internal), ders silme de aynı kilidi kullanıyor | Komut gerçeklemesi bu kilidi almalı. Elle kayıt ucu (`EnrolAsync`) ve Student'ı etkinleştiren güncellemeler de aynı kilidi almalı (§6) | K1/K3 ile karara bağlandı; CRS gerçeklemesi sonraki aşamada |
| U-3 | CRS hata türleri | `CrsService` `ArgumentException` / `KeyNotFoundException` / `CrsConflictException` fırlatıyor; `AppException`'a çeviri yalnız HTTP `CrsEndpointFilter`'da | Komut HTTP dışında çağrıldığı için `AppException`'ı kendisi fırlatmalı (§5.3 sözleşmesi) | Gerçeklemede dikkat |
| U-4 | `AppException` fabrikaları | Yalnız `NotFound`, `Validation(code, message)`, `Conflict`; 401/403 fabrikası yok | v3'teki tek argümanlı `Validation("invalid_user")` iki argümana düzeltildi (§5.1) | Düzeltildi |
| U-5 | Etkin öğrenci sayımı | Sayım metodu yok. `IEnrolmentQuery.ListEnrolledUserIdsAsync` tüm rolleri döndürür, kullanılmamalı. Doğru tanım ASG sözleşmesi `IAssignmentLearnerQuery`'de | `ICapacityQuery` gerçeklemesinin kaynağı belirsiz | Kapandı: kontenjan sayımı `CrsCourseEnrolmentCommand.CountsTowardCapacity` / `CountCapacityStudentsAsync`; ileri tarihli kayıtlar sayıldığı için ASG'nin "etkin öğrenci" tanımından ayrıdır |
| U-6 | ADV yetkisi | `CapabilityRules`'ta danışman rolü ve ADV yeteneği yok. v3 bunu İrem'e veriyor; iş bölümü "danışman rolü"nü Fatma Zehra'nın ADV 2 işine yazıyor, `CapabilityRules` AUTH kodu | Kimin ekleyeceği ve rol modeli belirsiz | K4 ile kapandı (İrem, main'de) |
| U-7 | Varsayılan DI kaydı | `useDevelopmentFakes` yalnız `Development:UseFakeIdentity` açıkken true. v3 ADV sahtelerini yalnız bu bayrakla kaydediyor | Gerçek servisler gelene kadar varsayılan yapılandırmada ADV/PLAN servisleri açık hata verir; sessizce sahteye düşmez | Kapandı (bilinçli; main'de PLAN için de aynı desen) |
| U-8 | Ders silme | ADV tabloları `CourseId`'ye FK'siz bağlı (ayrı DbContext). Main `course.deleted`'ı `ICrsEventExtension` ile iletiyor; v3'te ADV uzantısı yok | Silinen dersin talep, kontenjan, ön şart ve tamamlama satırları kalır | Açık |
| U-9 | Aktarım sahipliği ve kontenjan eşlemesi | v3 §6 aktarımı WBS-7/Sinem altında gösteriyordu; iş bölümünde aktarım WBS-4, `EnrolledBy/EnrolledAt` Seray'da. `customint3` Moodle'da self-enrol örneği başınadır (ADV-BUG-04); bir derste birden çok örnek olabilir | Sahiplik §7'de düzeltildi; `customint3` eşlemesi ekip kararı değil | Sahiplik düzeltildi, eşleme açık |
| U-10 | `EnrolledBy/EnrolledAt`'in kapsamı | Ekip kararı CRS kayıt tablosunun genelinden söz ediyor; v3 yalnız komutun yazdığını söylüyor | **Önerilen çözüm (Sinem'in alanı, `sinem/crs-enrolment-audit`):** mevcut elle kayıt ucu `POST /courses/{id}/enrolments` da iki alanı doldurur. `EnrolledBy` oturumdaki kullanıcı, `EnrolledAt` sunucu zamanıdır. İstemci bu alanları gönderemez (`400`). Güncellemeler bu alanları değiştirmez. Eski kayıtlar ve örnek veri `null` kalır | Öneri uygulandı; ekip cevabı bekleniyor |
