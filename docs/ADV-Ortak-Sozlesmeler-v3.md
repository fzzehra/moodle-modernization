# ADV ortak sözleşmeleri: paylaşım sürümü (v3, main `623ede2` ile karşılaştırıldı)

**Durum:** K1–K7 ekipçe karara bağlandı (§8). İskelet (§3) bu kararlarla uyumlu: beş varlık, sözleşme türleri, altı ortak arayüz (altıncısı `IAdvisorAssignmentQuery`, §5.7), yalnızca geliştirme/test sahteleri, `AdvDbContext` ve `InitialAdv` migration'ı. Gerçek servisler, API ve sayfalar sonraki aşamadadır; K1 kilit protokolü (§6) onlar için bağlayıcıdır.
**Dayanak:** WBS-1 §4.3, WBS-2 §3.3, WBS-4–7 iş bölümü ve "Ekipçe alınan kararlar" tablosu.

## 1. Kesinleşmiş ekip kararları (iş bölümü belgesi)

| Konu | Karar | Bu metinde |
|---|---|---|
| ADV ortak arayüzleri | Altı arayüz: `IPrerequisiteQuery` (PLAN da kullanır), `ICapacityQuery`, `IEnrolmentRequestService`, `IAdvisorDecisionService`, `ICourseEnrolmentCommand` ve `IAdvisorAssignmentQuery` (danışman ataması; PLAN ve ADV 2 kullanır, altıncı sözleşme `sinem/adv-advisor-query` dalında). İmzaları Sinem kodlamadan önce paylaşır. | §5 |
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

**Fatma Zehra için gerekenler:** `IAdvisorDecisionService` (§5.6), `AdvisingContracts.cs` içindeki `EnrolmentRequestInfo`, `AdvisorDecision`, `AdvisorDecisionRequest`, `AdvErrorCodes` (§5.4), `EnrolmentRequest`, `AdvisorAssignment`, `CourseCapacity` varlıkları (§4), çağıracağı `ICourseEnrolmentCommand` ve sonuç türleri (§5.3), onay ve kontenjan protokolü (§6), `FakeCourseEnrolmentCommand`, `IPrerequisiteQuery.EvaluateAsync` (K7), `AdvDbContext` ve `AdvCourseCapacityLock` (K1). Bekleyen talep listesi için `IAdvisorAssignmentQuery.GetAdviseeIdsAsync` (§5.7): danışmanın etkin öğrencileri tek sorguda gelir, öğrenci başına `FindActiveAdvisorIdAsync` çağrısı (N+1) gerekmez.

**İrem için gerekenler:** `IPrerequisiteQuery` (tekli ve toplu), `PrerequisiteRuleInfo`, `PrerequisiteEvaluation`, `CompletedCourseInfo` (§5.1); `ICapacityQuery` (tekli ve toplu), `CourseCapacityInfo` (§5.2); `PrerequisiteKind` (§4); `FakePrerequisiteQuery`, `FakeCapacityQuery`. ADV-FR-07 sözleşmelere alan eklemez; toplu overload'lar yeterlidir. Geçişli ön şart zincirini PLAN kendisi kurar.

## 3. İskelet PR'ının kapsamı

1. `src/Moodle.Domain/Advising/`: enum'lar ve 5 entity (§4).
2. `src/Moodle.Application/Abstractions/`: `IPrerequisiteQuery`, `ICapacityQuery`, `ICourseEnrolmentCommand`. Altıncı ortak arayüz `IAdvisorAssignmentQuery` (§5.7) de bu klasördedir; `GetAdviseeIdsAsync` metodu iskelet sonrasında ayrı `sinem/adv-advisor-query` dalında eklendi. Ortak arayüz sayısı böylece altıdır.
3. `src/Moodle.Application/Advising/`: `IEnrolmentRequestService`, `IAdvisorDecisionService`, `AdvisingContracts.cs`.
4. `src/Moodle.Infrastructure/Fakes/`: `FakePrerequisiteQuery`, `FakeCapacityQuery`, `FakeCourseEnrolmentCommand`, `FakeEnrolmentRequestService`, `FakeAdvisorDecisionService`. Bellekte çalışır. Yalnızca `useDevelopmentFakes` açıkken çözülür; bu bayrak yalnızca Development/Testing ortamında `Development:UseFakeIdentity=true` ile açılır. Kapalıyken ADV arayüzleri açık `InvalidOperationException` verir, sessizce sahteye düşmez.
5. Sahteler için birim testleri; mevcut `ArchitectureTests` geçmeli.
6. `src/Moodle.Infrastructure/Advising/`: `AdvDbContext`, `InitialAdv` migration'ı (K6), `AdvCourseCapacityLock` (K1). `Database:Initialize` açıkken başlangıçta uygulanır.

PR'a dahil değil: gerçek servisler, API, sayfalar; CRS `CourseEnrolment.EnrolledBy/EnrolledAt`. Bu iki alan, migration'larıyla birlikte ayrı `sinem/crs-enrolment-audit` dalında eklendi (§9 U-1, U-10). `ICourseEnrolmentCommand` gerçeklemesi ileride bu alanları kullanacak.

## 4. Veri modeli: `src/Moodle.Domain/Advising/`

```csharp
namespace Moodle.Domain.Advising;

public enum PrerequisiteKind { Hard = 1, Soft = 2 }
public enum EnrolmentRequestStatus { Pending = 1, Approved = 2, Rejected = 3, AutoApproved = 4, CourseDeleted = 5 }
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
    public DateTimeOffset? CourseDeletedAt { get; set; }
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

**Veritabanı (`InitialAdv`):** tablolar `adv_prerequisite_rules`, `adv_course_capacities`, `adv_completed_courses`, `adv_enrolment_requests`, `adv_advisor_assignments`. Enum'lar sayısal saklanır ve CHECK ile sınırlanır. Kısıtlar: yukarıdaki benzersiz ve kısmi benzersiz indeksler, ön şartta kendine başvuru yasağı, kontenjan ≥ 1, ret gerekçesi zorunlu. Kararla ilgili CHECK'ler: `DecidedAt` Pending ve CourseDeleted durumlarında boştur; `DecidedByUserId` yalnızca Approved/Rejected'da doludur; danışman kendine atanamaz. `Version` sütunları eşzamanlılık belirtecidir. Yabancı anahtar yoktur.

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

// Created: bu çağrı yeni talep satırı oluşturduysa true (HTTP 201 + Location); var olan kendi talebi tamamlanıp
// döndürüldüyse false (HTTP 200). Varsayılan true olduğu için mevcut çağıranlar değişmez (ADV 1 öğrenci API'si, 07.12.2026).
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
    public const string PrerequisiteNotMet = "adv_prerequisite_not_met"; // 422, mesaj sağlanmayan dersleri adıyla sayar
    public const string CourseFull = "adv_course_full";                  // 409
    public const string AlreadyEnrolled = "adv_already_enrolled";        // 409
    public const string EnrolmentConflict = "adv_enrolment_conflict";    // 409
    public const string RequestPending = "adv_request_pending";          // 409
    public const string RequestNotPending = "adv_request_not_pending";   // 409
    public const string ReasonRequired = "adv_reason_required";          // 422
    public const string PrerequisiteNoLongerMet = "adv_prerequisite_no_longer_met"; // 409 (K7), talep Pending kalır
    public const string CourseDeleted = "adv_course_deleted";          // 409 (U-8): var olan talebin dersi silinmiş/silinmekte, talep değişmez; ADV 2 kararı ve ADV 1 yarım kalan onay/kurtarma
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
    /// olarak tamamlanıp döner (Created = false; kurtarmayla aynı kilitli yol, ders siliniyorsa 409 adv_course_deleted).
    /// </summary>
    Task<EnrolmentRequestResult> SubmitAsync(int courseId, CancellationToken ct = default);

    /// <summary>
    /// Yalnızca yarım kalmış otomatik onayı kurtarır; yeni talep oluşturmaz, CRS'ye yazmaz. HTTP katmanı bunu
    /// adv.request.create (K4) reddedildiğinde çağırır. Tamamlanan kayıt oturum sahibinin bu dersteki, danışman onayı
    /// gerektirmeyen Pending talebidir; etkin Student kaydı kilit altında yeniden doğrulanır (§6). Kurtarma yeni bir
    /// kayıt/onay kararı değildir: kontenjan ve zorunlu ön koşul kilit altında yeniden değerlendirilir, ihlal tamamlamayı
    /// engellemez ve talebin Reason alanına yazılır. Dönüş: tamamlanan (ya da eşzamanlı çağrının tamamladığı) talep,
    /// Created = false. Kurtarılacak talep yoksa, çağıran site yöneticisiyse ya da kayıt artık etkin Student değilse null
    /// (hiçbir şey yazılmaz). Oturum yoksa 401; ders kilit altında silinmiş ya da siliniyorsa 409 adv_course_deleted ve
    /// talep değişmez.
    /// </summary>
    Task<EnrolmentRequestResult?> CompleteOwnHalfFinishedAsync(int courseId, CancellationToken ct = default);

    Task<IReadOnlyList<EnrolmentRequestInfo>> ListMineAsync(CancellationToken ct = default);

    /// <summary>Talep sahibi, talebin danışmanı veya yönetici okuyabilir; diğerleri için 404.</summary>
    Task<EnrolmentRequestInfo> GetAsync(int requestId, CancellationToken ct = default);
}
```

**403 ile 409 farkı (servis ve HTTP katmanı).** Servisin kontrol sırasında 403 yoktur: oturumu olan herkes kendi adına talep verebilir, iş kuralı ihlalleri `409`/`422` döner. 403, HTTP katmanındaki K4 denetimidir (`adv.request.create`, ders bağlamı): derste **etkin** rolü olan ya da site yöneticisi olan kullanıcı servise ulaşmadan `403 forbidden` alır. Bu yüzden etkin Student `403` görür (servis `409 adv_already_enrolled` verirdi). İstisna eşzamanlı gönderimdir: K4 öğrencinin etkin rolü yokken geçer ve servis okumasından önce aynı öğrencinin başka bir gönderimi otomatik onayla commit edilirse servis öğrenciyi etkin Student, bekleyen talebi yok bulur ve `409 adv_already_enrolled` döner; yazım yapılmaz. Bu sonuç doğrudur; öğrenci gerçekten kayıtlıdır. Askıda, süresi dolmuş ya da ileri tarihli kaydı olan kullanıcının etkin rolü yoktur, K4'ten geçer ve servis `409 adv_enrolment_conflict` döner. İki katman aynı durumu farklı kodla bildirebilir; istemci önce 403'ü (yetki), sonra servis kodlarını yorumlar.

**K4 ile yarım kalan otomatik onay.** Yarım kalan onayda CRS kaydı yapılmış olduğu için öğrenci etkin Student'tır ve K4 `SubmitAsync`'e izin vermez. K4 kuralı değiştirilmez. HTTP katmanı K4 reddettiğinde `CompleteOwnHalfFinishedAsync`'i çağırır: sonuç varsa `200` ve tamamlanan talep, `null` ise `403 forbidden` korunur. Yönetici, başka kullanıcı, danışman onayı gerektiren ya da etkin olmayan kayıtla bu yol kapalıdır.

| Durum | HTTP |
| --- | --- |
| Yeni talep oluşturuldu (`Created = true`) | `201` + `Location: /api/v1/enrollment-requests/{id}` |
| Var olan kendi talebi tamamlanıp döndü (`Created = false`; K4 izinli `SubmitAsync` ya da K4 sonrası kurtarma) | `200`, `Location` yok |
| K4 reddetti, kurtarma koşulu yok | `403 forbidden` |
| Yarım kalan onay ya da kurtarmada ders silinmiş/silinmekte (kilit altında) | `409 adv_course_deleted`, talep değişmez |
| Kurtarmada kontenjan/ön koşul ihlali (etkin Student doğrulandı) | `200`; ihlal talebin `reason` alanında (§6) |

**ADV 1 ön koşul görünürlüğü (K9b).** `EvaluateAsync` tam kural kümelerini ve `HardSatisfied` sonucunu üretir. API, çağıranın görebildiği gerekli derslerin kurallarını `unmetHard`, `unmetSoft` ve `softWarnings` dizilerine alır. Gizli ders yetkisi gerekli dersin kendi bağlamında `course.viewhidden` ile denetlenir. Eligibility içindeki `prerequisites` nesnesi `hasHiddenHardPrerequisite`, `hasHiddenSoftPrerequisite` ve `hiddenPrerequisiteMessage` alanlarını taşır. Talep ve kurtarma yanıtında `hasHiddenSoftPrerequisite` ve `hiddenPrerequisiteMessage` üst düzeydedir. Dizi uzunlukları görünür kayıt sayısıdır. Toplam karşılanmamış kural sayıları API'de ayrı alan olarak verilmez. `hardSatisfied` ve `canSubmit` tam değerlendirmeye dayanır. Gizli zorunlu ön koşul engellemeyi sürdürür (`422 adv_prerequisite_not_met`), gizli önerilen ön koşul uyarı üretir.

### 5.6 `src/Moodle.Application/Advising/IAdvisorDecisionService.cs`

```csharp
namespace Moodle.Application.Advising;

/// <summary>ADV 2 (Fatma Zehra): danışman kararı (ADV-FR-04, 05, ADV-NFR-01). Karar veren kimliği ICurrentUser'dan okunur.
/// Onaylanan taleplerde yetki kontrolünü bu servis yapar; ICourseEnrolmentCommand yetkiyi tekrar kontrol etmez.</summary>
public interface IAdvisorDecisionService
{
    /// <param name="advisorUserId">null ise oturumdaki danışman; oturumdaki kullanıcı site yöneticisiyse (adv.request.decide, site
    /// bağlamı) parametresiz istek bütün bekleyen danışman onayı taleplerini döndürür. Başka bir danışman kimliğini yalnızca
    /// yönetici verebilir, aksi halde 403; yönetici kendi kimliğini verirse yalnızca kendi öğrencilerinin talepleri döner.
    /// Yalnızca Pending ve danışman onayı gerektiren talepler listelenir.</param>
    Task<IReadOnlyList<EnrolmentRequestInfo>> ListPendingAsync(int? advisorUserId = null, CancellationToken ct = default);

    /// <summary>
    /// Talep satırı FOR UPDATE ile kilitlenir → 401 → 404 → 403 (ADV-NFR-01) → 409 version_conflict
    /// → 409 adv_request_not_pending → 422 adv_reason_required (yalnızca Reject).
    /// Danışman onayı gerektirmeyen (RequiresAdvisorApproval = false) Pending talep yarım kalmış otomatik onaydır; gerçek
    /// servis (AdvAdvisorDecisionService) onay ve rette 409 adv_request_not_pending verir, talebi ADV 1'in talep akışı tamamlar.
    /// Reject: öğrenci derste zaten etkin Student olarak kayıtlıysa 409 adv_already_enrolled.
    /// Approve (§6): ADV kontenjan kilidi alınır; zorunlu ön şart yeniden değerlendirilir (K7), sağlanmıyorsa
    /// 409 adv_prerequisite_no_longer_met. Sınır kilit altında okunup komuta verilir: Enrolled veya AlreadyActiveStudent
    /// → Approved; CapacityReached → 409 adv_course_full; ConflictingEnrolment → 409 adv_enrolment_conflict.
    /// 409 durumlarında talep Pending kalır.
    /// </summary>
    Task<EnrolmentRequestInfo> DecideAsync(int requestId, AdvisorDecisionRequest decision, CancellationToken ct = default);
}
```

### 5.7 `src/Moodle.Application/Abstractions/IAdvisorAssignmentQuery.cs`

Altıncı ortak sözleşme (`sinem/adv-advisor-query`). Danışman atamasını diğer modüllere sunar: PLAN (PLAN-FR-05) ve ADV 2 (bekleyen talep görünürlüğü, karar yetkisi). Gerçekleme ADV atama verisinden okur (`AdvAdvisorAssignmentQuery`); geliştirme sahtesi `FakeAdvisorAssignmentQuery`'dir.

```csharp
namespace Moodle.Application.Abstractions;

public interface IAdvisorAssignmentQuery
{
    /// <returns>Aktif danışmanın kullanıcı kimliği; atanmamışsa veya kimlik geçersizse (≤ 0) null.</returns>
    Task<int?> FindActiveAdvisorIdAsync(int studentId, CancellationToken ct = default);

    /// <returns>Danışmanın etkin atamalarındaki öğrenci kimlikleri, artan sırada ve tekrarsız;
    /// etkin ataması yoksa veya kimlik geçersizse (≤ 0) boş liste.</returns>
    Task<IReadOnlyList<int>> GetAdviseeIdsAsync(int advisorId, CancellationToken ct = default);
}
```

**Kurallar:**
- Yalnızca etkin (`Active = true`) atamalar dikkate alınır. Geçmiş atamalar iki metotta da sonuç üretmez.
- `FindActiveAdvisorIdAsync`: öğrencinin etkin danışmanı; yoksa ya da `studentId ≤ 0` ise `null`; geçersiz kimlik için exception fırlatılmaz.
- `GetAdviseeIdsAsync`: öğrenci kimlikleri benzersiz ve artan sıralıdır; yoksa ya da `advisorId ≤ 0` ise boş liste; geçersiz kimlik için exception fırlatılmaz.
- Exception fırlatmama garantisi yalnızca geçersiz kimlik (≤ 0) durumu içindir; genel bir garanti değildir. Geçerli kimlikle yapılan çağrıda veritabanı erişim hataları ve iptal (`OperationCanceledException`) çağırana yayılır (§5.0: sağlayıcı hataları yayılır).
- Sayfalama yoktur: danışman başına öğrenci sayısı küçük kabul edilir.
- Yetki kontrolü yoktur: sorgu yalnızca atama verisini döndürür. Kimin hangi danışmanın verisini görebileceğine çağıran karar verir (ör. ADV 2 karar servisi, PLAN yetki kuralları).

## 6. Kontenjan kilit protokolü (K1, kesin)

**Kilit:** ders başına ADV kontenjan kilidi `pg_advisory_xact_lock(0x41445643 'ADVC', courseId)`. Yalnızca `AdvCourseCapacityLock.AcquireAsync` ile, `AdvDbContext`'in açık transaction'ında alınır. Transaction bitince kendiliğinden bırakılır. Kontenjan satırının var olmasını gerektirmez; satır yoksa ders sınırsızdır.

**Tek sahip kuralı:** bu anahtarı yalnızca ADV bağlantısı ister. CRS, `ICourseEnrolmentCommand` dahil, bu anahtarı asla istemez. CRS kendi bağlantısında yalnızca mevcut ders kilidini (`crs_courses … FOR UPDATE`) alır.

**Gerekçe:** ADV ve CRS ayrı `DbContext`/bağlantı/transaction kullanır. Aynı istek ADV bağlantısında tuttuğu bir kilidi (danışma kilidi ya da `crs_courses` satırı) CRS bağlantısında yeniden isterse, ikinci bağlantı ilkini bekler. İlki de uygulama kodunda ikincinin dönmesini bekler. PostgreSQL bu bekleyişi göremez, deadlock tespit edilmez ve istek askıda kalır (Zehra'nın uyarısı). İki ayrı kaynak ve sabit sıra bu durumu dışlar:
- ADV danışma kilidi sınırı dondurur. Kontenjan değiştirme de aynı kilidi alır; bu yüzden komuta verilen sınır, komut dönene kadar bayatlamaz.
- CRS ders kilidi sayımı dondurur. Sayım ve ekleme aynı CRS transaction'ında yapılır; kilidi almayan elle kayıt yolları da bu kilitle sıralanır, böylece sayım her zaman doğrudur.
- Danışma kilidi, eski K-1 önerisindeki `FOR UPDATE` satır kilidinin "satır yoksa kilit yok" açığını taşımaz; satırı önceden oluşturmak gerekmez.
- Kilitler aynı veritabanında olmalıdır: `ADV_CONNECTION_STRING` ile `CRS_CONNECTION_STRING` aynı veritabanını göstermelidir (varsayılan `ConnectionStrings__Default`).

**Kilit sırası (bütün yollar):** talep satırı (`FOR UPDATE`, ADV) → ADV kontenjan kilidi (ADV) → U-8 ders yaşam döngüsü kilidi (ADV, aşağıda) → CRS ders kilidi (CRS, komutun içinde). Gerekmeyen katman atlanır, ama hiçbir yol sonraki bir katmanı tutarken talep satırı beklemez. Talebe dokunan her yol (danışman kararı ve otomatik onay dahil) satırı K1'den önce kilitler. `IStudentCapacityGate` K1 ile yaşam döngüsü kilidini birlikte alır ve açık ADV transaction'ına katılır. CRS kilit tutarken ADV'yi çağırmaz ve ADV kilidi istemez (`course.deleted` uzantıları commit sonrası işçiyle iletilir).

| Yol | ADV transaction'ında | Ardından |
|---|---|---|
| Danışman onayı (ADV 2) | talep `FOR UPDATE` → yetki/sürüm/durum → kapı (ADV kilidi → yaşam döngüsü) → K7 ön şart yeniden değerlendirme → sınır okunur | komut (`AllowOverCapacity = false`); talep güncellenir, commit (`CancellationToken.None`) |
| Otomatik onay (ADV 1) | (1. tx) ADV kilidi → yaşam döngüsü → ders ve bekleyen talep yeniden okunur → Pending satırı commit edilir; (2. tx) talep `FOR UPDATE` → kapı (ADV kilidi → yaşam döngüsü) → talep yeniden okunur → sınır okunur | komut; talep AutoApproved ya da satır silinir, commit (`CancellationToken.None`) |
| Yarım kalan otomatik onay ve K4 kurtarması (ADV 1) | talep `FOR UPDATE` → kapı (ADV kilidi → yaşam döngüsü) → ders ve talep yeniden okunur → CRS kayıt satırı `FOR SHARE` → etkin Student doğrulanır → kontenjan ve zorunlu ön koşul yeniden değerlendirilir (engellemez) | komut yok; talep AutoApproved (ihlal varsa `Reason`'a yazılır), commit; CRS satır kilidi ADV commit'inden sonra bırakılır |
| Yetkili manuel Student kaydı (K3) | kapı (ADV kilidi → yaşam döngüsü) → sınır okunur | komut (`AllowOverCapacity = true`); aşım komutta uyarı olarak loglanır |
| Kontenjan / onay ayarı değiştirme | ADV kilidi → yaşam döngüsü → ders yeniden okunur → `CourseCapacity` güncellenir | commit |

Danışman kararı ile otomatik onay aynı talep satırında sıralanır; danışman kararı onay gerektirmeyen talebi K1'e girmeden `409` ile bırakır. Başarısız otomatik onayın temizliği ve yeniden deneme kilit tutmadan yalnız kendi `Pending` satırını siler; yeni gönderim yukarıdaki sırayla yeniden başlar.

**Kısmi başarısızlık:** CRS commit edilir ama ADV edilemezse talep `Pending` kalır. Sonraki onay `AlreadyActiveStudent` alır ve talebi `Approved` yapar; ret `409` alır. Tutarsız durum yalnızca onaya dönüşebilir.

**Uygulama (CRS tarafı, `sinem/adv-crs-enrolment`):** `CrsCourseEnrolmentCommand` gerçek komuttur; yalnızca CRS ders kilidini alır. ADV ayağı `IStudentCapacityGate` / `AdvStudentCapacityGate` ile sağlanır: ADV kilidi alınır, sınır okunur, CRS yazımı kilit tutulurken çalışır. `CrsService.EnrolAsync` (elle Student kaydı) bu kapıdan geçer. `UpdateEnrolmentAsync` sonucu kontenjandan sayılan (ileri tarihli dahil) her gerçek yazımda kapıdan geçer; önceki durum kilit altında yeniden okunur. Böylece eşzamanlı askıya alınmış bir kaydın kilitsiz yoldan yeniden sayılır hâle gelmesi engellenir. Değişiklik yapmayan güncelleme (CRS-NFR-05) ve sonucu sayılmayan güncelleme sayımı artıramaz; bunlar kilitsiz kalır. Bu yollar yetkili kayıttır: kontenjanı aşabilir, aşım yalnızca tamsayı alanlarla loglanır (K3).

**Aynı veritabanı:** `AdvDbContext`, K6 güvenlik düzeltmesindeki `AdvDatabaseConfiguration` ile yapılandırılır (kodda kimlik bilgisi yok; eksikse hata bağlantı açılışında). Kapı her çağrıda, hiçbir yazımdan önce ADV ve CRS bağlantı dizelerinin aynı sunucu, port ve veritabanını gösterdiğini doğrular. Göstermiyorsa değer içermeyen bir hatayla durur.

**`StartsAt` (kapandı, K2 güncellemesi 06.12.2026):** Ekip, ileri tarihli Student kayıtlarının da kontenjandan sayılmasına karar verdi. Bu kayıtlar oluşturulurken ya da güncellemeyle sayılır hâle gelirken kilide katılır ve o anda sayılır. Tarihi geldiğinde yazım olmadan etkinleşmeleri sayımı değiştirmez, bu yüzden loglanmayan aşım oluşmaz. Kontenjan sayımı (`CrsCourseEnrolmentCommand.CountsTowardCapacity`) "etkin öğrenci" tanımından (`IsActiveStudent`) ayrıdır. "Zaten kayıtlı" ve yarım kalan onay kararları `IsActiveStudent` ile verilmeye devam eder; ileri tarihli kayıt bu kararlarda çakışan kayıttır (`ConflictingEnrolment`). Kayıt komutu (ADV yolu) ileri tarihli kayıt oluşturmaz.

**Testler:** `CrsCourseEnrolmentCommandPostgresTests`, `AdvPostgresTests` ve sıra/deadlock için `AdvAutoApprovalLockOrderTests`, `AdvDecisionPostgresTests`. Kilit açık transaction ister; aynı ders commit edilene kadar sıralanır, başka ders bağımsızdır; aynı bağlantıda yeniden alınabilir.

### U-8 ders yaşam döngüsü kilidi

CRS senkron silme, kuyruğa alma ve işçi üzerinden silme yolları `ICourseDeletionGuard` ile bu protokole bağlanır. Başka bir dersin ön koşulu olan ders senkron silmede ve kuyruğa almada `409 course_required_as_prerequisite` verir. İşçi kontrolü tekrarlar ve aynı engeli kalıcı iş hatası olarak kaydeder. ADV'nin olay temizliği aşağıdaki kurallarla çalışır. Mevcut ADV yazım yolları da protokole katılır (aşağıda "ADV yazım yolları").

| Sıra | Kilit | Sahibi ve kapsamı |
| --- | --- | --- |
| 1 | Ön koşul grafiği | Yalnız ön koşul yönetim servisinin grafik yazımları. ADV transaction'ında tek, derslerden bağımsız danışma kilidi (`pg_advisory_xact_lock(0x41445647, 0)`, ADVG). |
| 2 | Mevcut talep satırları | ADV transaction'ında `FOR UPDATE`, birden fazlaysa artan talep kimliği. Sonraki katmanlardan biri alınmışsa talep satırı beklenmez. Yeni talep yazımı, kilit altında mevcut Pending satırını yeniden kontrol eder. |
| 3 | ADV K1 | Yalnız ADV bağlantısında `AdvCourseCapacityLock`, birden fazla ders varsa artan ders kimliği. **Bütün** K1 kilitleri alındıktan sonra sonraki katmana geçilir. |
| 4 | Ders yaşam döngüsü | `AdvCourseLifecycleLock`, `pg_advisory_xact_lock(0x55384C43, courseId)` (U8LC). Silmede CRS transaction'ı, ADV yazımında ADV transaction'ı alır. Birden fazla ders artan kimlik sırasıyla tek çağrıda kilitlenir. |
| 5 | CRS satırları | Gerekiyorsa CRS işleminde mevcut iş satırı → ders satırı sırası. İlk iş sahiplenme işlemi kendi transaction'ını bitirir ve sonra bu protokole girer. |

Gerekmeyen katmanlar atlanabilir. Hiçbir işlem elindeki kilitle daha erken bir katmana dönüp beklemez. Örneğin temizlik talep satırlarını K1'den önce alır. Silme kontrolü ADV tablosunu kilitlemeden okur ve talep satırı istemez. Aynı yaşam döngüsü anahtarı tek akış içinde iki bağlantıdan birden istenmez. Bu kurallar, kapsanan yolların kilit bağımlılıklarında döngüyü önler. Protokole katılan çağıranlar sıralamayı korumakla yükümlüdür.

Silme ayrı ADV ve CRS `READ COMMITTED` transaction'ları açar. Yazımlar da `READ COMMITTED` kullanır, böylece kilit bekleyişinden sonraki sorgular önceki işlemin commit'ini görür. Silme K1'i ADV'de ve yaşam döngüsü kilidini CRS'de alır, ardından ADV ön koşul kontrolünü çalıştırır. Kontrol bitmeden ADV bağlantısı kaybolursa silme geri alınır. Kontrol bittikten sonra ADV bağlantısı kopsa bile CRS transaction'ı yaşam döngüsü kilidini commit veya rollback'e kadar tutar. Eşzamanlı bir ADV yazımı K1'i alabilse bile yaşam döngüsü kilidinde bekler ve aldıktan sonra CRS üzerinden dersin varlığını ve silme durumunu yeniden okur. Bağlantılar birbirinin tablolarını okumaz. K1/K6 kapsamındaki aynı PostgreSQL veritabanı koşulu ve ayrı veritabanı kullanıcıları desteklenir.

Ön koşul yönetimi (`AdvPrerequisiteManagementService`, K9, 08.12.2026) ekleme, güncelleme ve silme için önce **grafik kilidini** alır. Kural değiştirilirken eski ve yeni uçların tamamı kapsanır: güncellemede kuralın eski gerekli dersi grafik kilidi altında okunur ve kilit kümesine katılır. Sonra ilgili derslerin K1 ve yaşam döngüsü kilitleri, artan kimlik sırasıyla ve tek çağrıda (`AdvCourseLifecycleLock.AcquireForWriteAsync`) alınır. Derslerin durumu ve güncel grafik kilit altında yeniden okunur. Eklenecek `ders → ön koşul` kenarı için ön koşuldan derse erişim varsa (`WITH RECURSIVE`, güncellenen kuralın eski kenarı hariç) işlem `409 adv_prerequisite_cycle` ile reddedilir. Birbirinden farklı uçlara yazan iki işlem böylece aynı anda döngü oluşturamaz. Ders silme temizliği yalnızca kenar kaldırır ve döngü oluşturamaz, bu yüzden grafik kilidine ihtiyaç duymaz; silme kontrolü de grafik kilidini beklemez.

Ders silmesiyle yarışın iki sonucu vardır. Silme önce commit edilirse kilitte bekleyen yazım dersi kilit altında yeniden okur: kendi dersi silinmişse `404`, gerekli ders silinmişse `404 course_not_found` alır ve kural yazılmaz. Yazım önce commit edilirse silme kuralı görür ve `409 course_required_as_prerequisite` verir.

**Gerekli ders görünürlüğü (K9).** Gerekli dersin varlığı ve görünürlüğü yaşam döngüsü kilidinden sonra birlikte denetlenir. Ders satırı yoksa, bekleyen/süren silme işi varsa ya da ders gizli olup çağıranın o dersin bağlamında `course.viewhidden` yetkisi yoksa aynı `404 course_not_found` yanıtı (aynı ileti) döner. Bu kontrol tekrar ve döngü kontrollerinden önce yapılır; böylece görünmeyen bir derse ait mevcut kural (`409 adv_prerequisite_duplicate`) ya da grafik bilgisi (`409 adv_prerequisite_cycle`) de sızmaz. Görünür gerekli ders için ek yetki sorulmaz. Güncellemede gerekli ders değişmiyorsa yeniden denetlenmez (K9b). Listelemede çağıranın göremediği gerekli derse ait kural yanıttan tamamen çıkarılır (K9b); süzme kuralı silmez. Geliştirme sahtesi (`FakePrerequisiteManagementService`) aynı kuralı ve kontrol sırasını uygular.

**Commit sonrası temizlik.** `AdvCourseDeletedExtension`, karar geçmişini değiştirmeden taleplere olayın UTC zamanını `CourseDeletedAt` olarak yazar. `Pending` durumundaki talepler `CourseDeleted = 5` olur ve karar alanları boş kalır. Dersin kendi ön koşulları, kontenjanı ve her iki kaynaktan gelen tamamlama kayıtları temizlenir. Danışman atamaları korunur. Beklenmeyen ters ön koşul ilişkisi temizliği durdurur.

ADV işleme kaydı (`adv_course_deletion_receipts`) ve temizlik tek ADV transaction'ında commit edilir. CRS teslim alındısı daha sonra yazılır. Aynı olay yeniden teslim edilirse ADV işleme kaydı ikinci güncellemeyi önler. Temizlik talep satırlarını kilitledikten sonra K1'i beklemeden dener. K1 doluysa transaction geri alınır ve olay sonraki turda denenir. Bütün talep yolları satırı K1'den önce kilitlediği için bu deneme kilit döngüsü için gerekli değildir; temizliğin K1 bekleyişini kısa tutan bir savunma olarak kalır. Ters ön koşul çakışması çözülene kadar olay alındısı yazılmaz.

**ADV yazım yolları.** Her yol K1'den sonra yaşam döngüsü kilidini ADV transaction'ında alır (`AdvCourseLifecycleLock.AcquireForWriteAsync`) ve dersi kilit altında yeniden okur: ders satırı var ve bekleyen/süren silme işi yok (`IsCourseAvailableAsync`, CRS komutuyla aynı ölçüt). K1 tablosundaki sıralar ve hata öncelikleri değişmez.

| Yol | Kilitler | Kilit altında doğrulama |
| --- | --- | --- |
| Kontenjan / onay ayarı | K1 → yaşam döngüsü | ders yoksa ya da silme işi varsa `404`, sonra sürüm |
| Yeni talep (1. tx) | K1 → yaşam döngüsü | ders `404`; mevcut Pending `409 request_pending`; sonra Pending eklenir ve commit edilir |
| Otomatik onay (2. tx), CRS elle Student kaydı/güncellemesi | otomatik onayda talep `FOR UPDATE`, ardından `IStudentCapacityGate`: K1 → yaşam döngüsü → CRS ders satırı | Kapı doğrulama yapmaz; CRS komutu ders satırı ve silme işini (`404`), CRS elle kayıt kendi kurallarını kilit altında uygular |
| Yarım kalan otomatik onay (`SubmitAsync` ve K4 sonrası `CompleteOwnHalfFinishedAsync`) | talep `FOR UPDATE` → kapı (K1 → yaşam döngüsü) → CRS kayıt satırı `FOR SHARE` (CRS transaction'ı, ADV commit'inden sonra bırakılır) | CRS komutu çağrılmadığı için ders kapı içinde yeniden okunur (`409 adv_course_deleted`, talep değişmez); talep yeniden okunur (eşzamanlı çağrı tamamladıysa o döner); öğrencinin etkin Student kaydı satır kilidi altında doğrulanır, değilse talep tamamlanmaz |
| Başarısız otomatik onay temizliği | kilit yok, yalnız kendi `Pending` satırı | `CourseDeleted` olmuş satır silinmez |
| Ön koşul ekleme / güncelleme / silme (K9) | grafik (ADVG) → K1 → yaşam döngüsü; ders kümesi: ders, gerekli ders ve güncellemede eski gerekli ders, artan kimlik | kendi ders `404`; kural `404`; sürüm `409 version_conflict`; gerekli ders (eklemede ve gerekli ders değişen güncellemede) `404 course_not_found` (yok, siliniyor ya da görünmüyor); sonra tekrar `409`, döngü `409` |

Ön koşul yönetimi, kenar yazımlarında grafik → K1 → yaşam döngüsü sırasını izler. Ders tamamlama yazımı kenar değiştirmez; K1 → yaşam döngüsü kilidinden sonra dersin varlığını ve bekleyen/süren silme işini yeniden denetler. Ders kullanılamıyorsa `404 not_found`.

**Etkin Student doğrulaması ve eşzamanlı CRS yazımları.** Kontenjandan sayılan CRS Student yazımları ve ders silme önce K1'i alır; bunlar kurtarma K1'i tutarken bekler. Sonucu sayılmayan CRS güncellemeleri (askıya alma, rol değişikliği, geçmiş bitiş tarihi) ve kayıt silme K1 almaz. Yalnız K1 altında yapılan bir okuma bu yazımlara karşı korumasızdır: doğrulamadan hemen sonra commit edilen bir askıya alma, askıdaki öğrencinin talebini `AutoApproved` yapabilirdi. Bu yüzden kurtarma, yaşam döngüsü kilidinden sonra CRS kayıt satırını `FOR SHARE` ile kilitler ve satırı kilit altında okur. Kilitsiz yazım satırı ADV commit'ine kadar bekler; kilitten önce commit edilmiş yazım okumada görünür. Bu yazımlar kilit tutmadan satırı güncellediği, sayılan yazımlar ve silme satıra K1'den sonra ulaştığı için kilitlenme döngüsü oluşmaz.

#### Ders tamamlama yönetimi (ADV 1)

| Uç | İstek | Başarılı yanıt |
| --- | --- | --- |
| `GET /api/v1/courses/{courseId}/completions` | — | `200`, öğrenci kimliğine göre sıralı `CompletedCourseInfo[]` |
| `PUT /api/v1/courses/{courseId}/completions/{studentUserId}` | `{ "completedAt": "<ISO 8601 zaman damgası>" }` | `200`, oluşturulan veya güncellenen `CompletedCourseInfo` |
| `DELETE /api/v1/courses/{courseId}/completions/{studentUserId}` | — | `204`, geçerli kullanıcı ve ders için kayıt yoksa da aynı yanıt |

Üç uç ders bağlamında `adv.completion.manage` ister (site yöneticisi veya o dersin öğretmeni). Hedef, AUTH'ta var olan ve silinmemiş kullanıcıdır. Hedefin derste etkin Student kaydı aranmaz. Olmayan veya silinmiş hedef yazımlarda `404 not_found` alır. PUT kaynak kabul etmez ve yeni satır daima `Manual` olur. `MoodleImport` satırı GET ile görülebilir; PUT ve DELETE `409 adv_completion_imported` verir. U-8 olay temizliği iki kaynağı da temizlemeye devam eder.

**Bilinçli sınırlılık:** Tamamlama kaydında `Version` yoktur. Aynı dersin geçerli yazımları K1 → yaşam döngüsü kilidiyle sıralanır ve son yazım geçerli olur; eski istemci yazımı için sürüm çakışması dönmez.

Başarılı Manual ekleme, güncelleme ve silme, commit sonrasında mevcut yapılandırılmış uygulama günlüğüne işlem türü, yapan kullanıcı, UTC işlem zamanı, ders ve öğrenci kimlikleriyle kaydedilir. `CompletedAt` tamamlanma anıdır. Günlük, işlemle atomik ve kalıcı bir denetim tablosu değildir; saklama kullanılan günlük sağlayıcısına bağlıdır.

**Tamamlama aktarımı riski ve onaylanan işletim prosedürü.** Çevrimdışı tamamlama yazarı WBS-4 aktarım adımıdır (`adv.completed_courses`, `CourseCompletionsStep`). Adım tabloyu `SHARE ROW EXCLUSIVE` kipinde kilitler, ama yaşam döngüsü protokolüne katılmaz ve dersin yeni sistemde hâlâ var olduğunu kilit altında doğrulamaz. Bu yüzden:
- Canlı bir ders silmesiyle eşzamanlı çalışırsa ya da silinmiş bir derse ait eşlemeyi (`crs.courses`) kullanırsa, silinen derse tamamlama kaydı bırakabilir. Ders silme temizliği o olay için işleme kaydını yazdığından bu kaydı sonradan silmez; kayıt yetim kalır (yabancı anahtar yoktur).
- Adımı protokole katmak tablo kilidini ders başına K1 ve yaşam döngüsü kilitlerinden sonraya taşımayı gerektirir. Çok derste bu, işlem başına kilit tablosunu (`max_locks_per_transaction`) aşabilir.
- **Operasyonel prosedür (İrem, Zehra ve Seray onayladı).** Tamamlama aktarımı üretime geçişten önce, ders silme işlemleri kapalıyken yapılır. Senkron silme, silme kuyruğuna alma ve arka plan silme çalışamaz durumda tutulur. Önceden başlamış silmelerin ve ilgili olay temizliğinin tamamlandığı doğrulanır. Aktarım bitince silme yeniden açılmadan önce [salt okunur hedef kontrolü](WBS-4-yeni-islevler-aktarim.md#u-8-aktarım-sonrası-doğrulama) çalıştırılır. Beklenen sonuç sıfır sorunlu tamamlama kaydıdır.
- Bu önlem işletimin uyguladığı bir prosedürdür. `CourseCompletionsStep` ve uygulama prosedürü kodla zorlamaz ve bu prosedür bir yaşam döngüsü kilidi sağlamaz.

**Normal onay ile kurtarma arasındaki ayrım (ekip kararı, 08.12.2026; Fatma Zehra onayladı).**

| | Normal onay (yeni kayıt) | Kurtarma (yarım kalan otomatik onay, K4 sonrası) |
| --- | --- | --- |
| Ne yapar | Kayıt kararı verir; CRS komutu yeni Student kaydı yazar | Yeni karar değildir; ADV talebini CRS'de zaten var olan etkin Student kaydıyla uyumlu hale getirir. CRS'ye yazmaz |
| Yollar | ADV 1 yeni talep ve otomatik onay, ADV 2 danışman onayı | `SubmitAsync`'in yarım kalan dalı ve `CompleteOwnHalfFinishedAsync` |
| Kontenjan | Kilit altında; doluysa `409 adv_course_full`, kayıt yazılmaz | Kilit altında yeniden değerlendirilir. Etkin Student zaten sayıldığı için öğrenci bir kez sayılır (aşım: öğrenci dahil sayılan > sınır). Aşım tamamlamayı engellemez |
| Zorunlu ön koşul | ADV 1: talep öncesi `422 adv_prerequisite_not_met`; ADV 2: K7 kilit altında, `409 adv_prerequisite_no_longer_met` | Kilit altında yeniden değerlendirilir; sağlanmaması tamamlamayı engellemez |
| İhlal kaydı | İhlal işlemi durdurur | Talebin `Reason` alanına yazılır (`AdvRecoveryReason`). Otomatik not yalnız genel zorunlu ön koşul ihlalini ve varsa kontenjan sayılarını içerir. Ön koşulun kimliği, adı, notu ve görünürlüğü kaydedilmez. Eski otomatik notlar okunurken genelleştirilir. Manuel karar gerekçeleri ve mevcut veritabanı kayıtları korunur. Talep detayında (`GET /enrollment-requests/{id}`) site yöneticisi, öğrencinin danışmanı ve talep sahibi görür |
| Ön şart | Yetki ve iş kuralları | CRS'de etkin Student kaydı satır kilidi altında doğrulanmalı; doğrulanamazsa talep AutoApproved yapılmaz (normal akış ve K4 geçerli) |
| Durum | ADV 1 `AutoApproved`, ADV 2 `Approved` (karar veren dolu) | `AutoApproved`, karar veren boş (mevcut anlam korunur) |
| Silinmiş/silinmekte ders | ADV 2 `409 adv_course_deleted`; ADV 1 yeni talep ve otomatik onay `404` | `409 adv_course_deleted`, talep değişmez |

Normal akıştaki kontenjan ve ön koşul kuralları gevşetilmedi.

**ADV 2 silinmiş ders kontrolü (Fatma Zehra; main'de, #146).** `AdvAdvisorDecisionService` talep `FOR UPDATE` → kapı sırasıyla yaşam döngüsü kilidini kendiliğinden alır; süren bir silmeyi bekler. `CourseDeleted` olmuş talepler `Pending` olmadığından `409 adv_request_not_pending` alır.
- Kapı geri çağrısının başında, onay ve ret dallanmasından önce ders `AdvCourseLifecycleLock.IsCourseAvailableAsync` ile kilit altında yeniden okunur. Ders yoksa ya da bekleyen/süren silme işi varsa `409 adv_course_deleted` döner ve talep `Pending` kalır; ADV temizliği onu sonra `CourseDeleted` yapar. Kontrol iki dalı birden kapsar.
- Onay dalındaki K7 ön şart değerlendirmesi `CourseNotFound` verirse de `409 adv_course_deleted` döner (talep yalnız var olan derse açılır; ders sonradan silinmiştir).
- Ortak kod `AdvErrorCodes.CourseDeleted`'tır (§5.4). ADV 2'deki `AdvAdvisorDecisionService.CourseDeleted` sabiti aynı değeri taşır; eşitliği birim testiyle denetlenir.

**ADV 1 yazım yollarında silinmiş ders (ekip kararı, 08.12.2026).**

| Yol | Durum | Yanıt |
| --- | --- | --- |
| `SubmitAsync` başı (`ICourseDirectory`, görünürlük, kontenjan anlık görüntüsü) | Ders başlangıçta yok ya da gizli | `404`: talep ilişkisi yok; gizli dersin varlığı açılmaz |
| Yeni talep (1. tx) kilit altında | Ders ilk okumadan sonra silindi ya da silme işi var | `404`, satır eklenmez |
| Otomatik onay (2. tx), CRS komutu | Pending commit edildikten sonra ders silindi ya da siliniyor | Komut `404`; temizlik kendi `Pending` satırını siler |
| Yarım kalan otomatik onay ve K4 kurtarması kilit altında | Var olan `Pending` talebin dersi siliniyor ya da silindi | `409 adv_course_deleted`, talep `Pending` kalır (ADV 2 ile aynı) |

Silme commit edildikten sonra öğrencinin CRS kaydı da silindiği için K4 izin verir ve istek `SubmitAsync`'in başında `404` alır; `409` silme sürerken (iş durumu 1/2) ya da kilit beklenirken commit edilen silmede görülür.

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
| K8 | Tamamlama yönetimi uçları (08.12.2026, Sinem/Fatma Zehra/İrem) | `GET`/`PUT`/`DELETE /courses/{id}/completions...`, yetki `adv.completion.manage`. `Source=MoodleImport` kaydı değiştirilemez/silinemez (`409 adv_completion_imported`). `CompletedCourse`'a `Version` eklenmez; K1 ailesinden bir lifecycle kilidiyle yazımlar sıralanır, eşzamanlı iki yazımda **son yazım kalır** (bilinçli sınır, final raporda belirtilecek). Hedef öğrencinin derste etkin Student kaydı şart değildir; hedef kullanıcı var olmalı, öğretmen/yönetici yetki sınırı korunur | [WBS-2 §3.3.2](WBS-2-tasarim.md#332-rest-api) ([uygulanan uçlar](#ders-tamamlama-yönetimi-adv-1)) |
| K9 | Ön şart yönetimi uçları (08.12.2026, Sinem/İrem) | `PUT /courses/{courseId}/prerequisites/{ruleId}` (`requiredCourseId, kind, note, version`), `DELETE .../{ruleId}?version=N`, yetki `adv.prerequisite.manage`. `422 adv_prerequisite_self` ve `409 adv_prerequisite_duplicate`, mevcut `CK_adv_prerequisite_rules_not_self` ve benzersiz `(CourseId, RequiredCourseId)` indeksinin API katmanında önden doğrulanmış biçimidir. `409 adv_prerequisite_cycle`: DB'de zorlanmıyor, yeni bir uygulama-içi doğrulama; kategori hiyerarşisindeki döngü reddi (`CrsService.cs`) ve migration bağımlılık döngüsü reddiyle (`MigrationRunner.cs`) aynı ilkeyi izler. `Kind` sayısal kalır (`PrerequisiteKind` zaten `Hard=1, Soft=2`, değişmiyor). Listeleme yetkisi `course.view`/`course.viewhidden` ile aynıdır (dersi görebilen herkes; gizli ders yönetici/öğretmen). Gerekli dersin (`requiredCourseId`) görünürlüğü de ayrıca denetlenir: çağıran göremediği bir dersi var mı yok mu öğrenemesin diye, bulunamayan ve görünmeyen gerekli ders aynı `course_not_found` yanıtını döner (FILE/GRD'deki "varlık sızdırılmaz" ilkesiyle aynı) | [WBS-2 §3.3.2](WBS-2-tasarim.md#332-rest-api) (167/167 birim, 16/16 PostgreSQL testi geçti; servis/fake/API tamamlandı, PR bekliyor) |
| K9b | Ön şart görünürlük netleştirmesi (08.12.2026, Sinem/İrem) | `adv.prerequisite.manage`, `ContextRef.ForCourse(courseId)` ile **X** (içeren ders) bağlamında değerlendirilir, **Y** (`requiredCourseId`) bağlamında değil (`AdvEndpoints.cs`, `AdvCapacityManage` ile aynı desen) — yani X'in öğretmeni olmak Y'yi görebileceği anlamına gelmez; görünürlük kontrolü bu yüzden gerçek bir korumadır, baştan beri zaten kapsanan bir durum değildir. **(1) Listeleme:** `GET /courses/{courseId}/prerequisites` yetkisi yalnızca X'in görünürlüğünü denetler; her kuraldaki `requiredCourseId` ayrıca süzülür — çağıran Y'yi göremiyorsa o kural **GRD'nin §3.5.1'deki "politika kalemi gizliyorsa satır da yanıttan çıkarılır" ilkesiyle birebir aynı şekilde**, kısmi maskeleme değil tam satır atılarak listeden çıkarılır. **(2) PUT yeniden doğrulama:** yalnızca istekteki `requiredCourseId` depodaki değerden **farklıysa** self/duplicate/cycle/existence/visibility yeniden çalışır; değişmiyorsa atlanır — gerekçe: (a) sızıntı açısından yeni bir sorgu yoktur, çağıran Y'yi zaten biliyordu; (b) varlık zaten garanti: X silinirse kural da silinir (`AdvCourseDeletedExtension`), Y ise başka bir dersin ön şartıyken silinemez (`409 course_required_as_prerequisite`, donusum/ADV.md §8) — o yüzden kural yaşadığı sürece hem X hem Y hâlâ var demektir. | `AdvEndpoints.cs` (`ContextRef.ForCourse`), `donusum/ADV.md` §8 ("Ön şart olan ders silinemez"), [WBS-2 §3.3.2](WBS-2-tasarim.md#332-rest-api) |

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
| U-8 | Ders silme | CRS ön kontrolü ve commit sonrası ADV temizliği §6'da tanımlanır. Karar geçmişi `CourseDeletedAt` ile korunur. | Mevcut ADV yazım yolları yaşam döngüsü kilidine katıldı (§6 "ADV yazım yolları"). Tamamlama yönetimi K1 ve yaşam döngüsü kilidine katılır; aktarım adımı protokol dışında. | Kısmi: ADV 2 ret dalında silinmiş ders kontrolü (Fatma Zehra) ve tamamlama aktarımı kararı (ekip) bekliyor (§6 U-8). |
| U-9 | Aktarım sahipliği ve kontenjan eşlemesi | v3 §6 aktarımı WBS-7/Sinem altında gösteriyordu; iş bölümünde aktarım WBS-4, `EnrolledBy/EnrolledAt` Seray'da. `customint3` Moodle'da self-enrol örneği başınadır (ADV-BUG-04); bir derste birden çok örnek olabilir | Sahiplik §7'de düzeltildi; `customint3` eşlemesi ekip kararı değil | Sahiplik düzeltildi, eşleme açık |
| U-10 | `EnrolledBy/EnrolledAt`'in kapsamı | Ekip kararı CRS kayıt tablosunun genelinden söz ediyor; v3 yalnız komutun yazdığını söylüyor | **Önerilen çözüm (Sinem'in alanı, `sinem/crs-enrolment-audit`):** mevcut elle kayıt ucu `POST /courses/{id}/enrolments` da iki alanı doldurur. `EnrolledBy` oturumdaki kullanıcı, `EnrolledAt` sunucu zamanıdır. İstemci bu alanları gönderemez (`400`). Güncellemeler bu alanları değiştirmez. Eski kayıtlar ve örnek veri `null` kalır | **Ekip kararı (10.12.2026):** `EnrolledBy` elle kayıtta oturumdaki kullanıcı, danışman onayında kararı veren danışman, otomatik onayda öğrencinin kendisi; `EnrolledAt` sunucu saati (`TimeProvider`); aktarımda `modifierid` 0 → `null` ve son düzenleyen olabilir kararları korunur. Karar elle kayıt, danışman onayı ve otomatik onayda uygulandı; `EnrolledAt` #196 ile `TimeProvider`'dan okunur. Aktarım eşlemeleri değişmedi ([ADV.md §4](donusum/ADV.md#4-kaydı-yapan-ve-kayıt-zamanı-adv-br-01-adv-1-tarafı)) |
