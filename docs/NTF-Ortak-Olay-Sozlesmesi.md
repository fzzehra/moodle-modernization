# NTF ortak olay sözleşmesi (v1, 24.12.2026)

**Durum:** Tasarımı Zehra 23.12.2026'da onayladı. Sözleşmeyi Fatma Zehra Anbar ve Sinem Sarıçiçek 24.12.2026'da, Aslı Ceren Can ve İrem Nur Yavuz 27.12.2026'da onayladı (son iki onay: ekip sohbeti, Seray aktardı). Olay altyapısı (PR #226), ADV olayları (PR #228), GRD olayı (PR #234), NTF modülü ve zil (PR #235) ve ASG olayları (PR #238) main'de.
**Dayanak:** main `fb4260a`, Moodle 5.3.1 `cfe123f2` (kaynak okundu, bildirimler çalıştırılarak denenmedi).
**Hazırlayan:** Seray, YZ destekli (Claude Code).
**(öneri)** yazan maddeler ekipte konuşulmadı; itiraz yoksa geçerli sayılır.

## 1. Kim ne yapar

| Kişi | İş |
|---|---|
| Seray | Ortak olay altyapısı (§3), NTF modülü (tablo, API, SignalR), zil, mevcut arayüzle alıcı bulma |
| Zehra | GRD: `AssignmentGraded` olayını yayınlar |
| Aslı | ASG: `AssignmentCreated` ve `AssignmentSubmitted` olaylarını yayınlar; ödev formuna "Öğrencilere bildir" kutusu |
| Sinem | ADV: `EnrolmentRequestCreated` ve `EnrolmentRequestDecided` olaylarını yayınlar; CRS'de `ICourseTeacherQuery` (§5) |
| İrem | Mimari kural testi (§8) ve white paper paragrafı |

**Sıra:** (1) bu sözleşme, (2) olay altyapısı PR'ı, (3) NTF ve zil PR'ı, (4) herkes kendi olayını bağlar. 2. adım birleşince olay bağlama işleri başlayabilir; zili beklemek gerekmez.

## 2. Temel kurallar

1. Modül yalnız olay yayınlar. Alıcıyı, metni ve bağlantıyı NTF belirler. Modüller NTF türlerini kullanmaz.
2. Olay, iş verisiyle **aynı transaction'da** yazılır. İşlem geri alınırsa olay da yok olur.
3. Olayda yalnız kimlikler ve gerekli bayraklar bulunur. Puan, geri bildirim, ret gerekçesi, ad, e-posta ve teslim metni yazılmaz.
4. Olay en az bir kez teslim edilir. Aynı bildirimin iki kez oluşmasını NTF'deki benzersiz indeks önler.
5. Bildirim gönderilememesi iş işlemini bozmaz. Olay satırının yazılamaması ise işlemi geri alır.

## 3. Ortak kod: `src/Moodle.Application/Events/`

```csharp
using System.Data.Common;
using System.Text.Json.Serialization;

namespace Moodle.Application.Events;

/// <summary>Modüller arası olay. Yalnız kimlik ve bayrak taşır. ActorUserId işlemi yapan kullanıcıdır.</summary>
public abstract record DomainEvent(int ActorUserId)
{
    [JsonIgnore] public abstract string Kind { get; }
    [JsonIgnore] public virtual int Version => 1;
}

public sealed record AssignmentCreated(int CourseId, int AssignmentId, int ActorUserId) : DomainEvent(ActorUserId)
{
    [JsonIgnore] public override string Kind => "asg.assignment.created";
}

public sealed record AssignmentSubmitted(int CourseId, int AssignmentId, int SubmissionId, int LearnerId, int ActorUserId)
    : DomainEvent(ActorUserId)
{
    [JsonIgnore] public override string Kind => "asg.assignment.submitted";
}

public enum GradeChange { FirstGrade = 1, GradeUpdated = 2, FeedbackOnly = 3 }

public sealed record AssignmentGraded(int CourseId, int AssignmentId, int LearnerId, GradeChange Change, int ActorUserId)
    : DomainEvent(ActorUserId)
{
    [JsonIgnore] public override string Kind => "grd.assignment.graded";
}

public sealed record EnrolmentRequestCreated(int CourseId, int RequestId, int StudentUserId, int ActorUserId)
    : DomainEvent(ActorUserId)
{
    [JsonIgnore] public override string Kind => "adv.enrolment_request.created";
}

public sealed record EnrolmentRequestDecided(int CourseId, int RequestId, int StudentUserId, bool Approved, int ActorUserId)
    : DomainEvent(ActorUserId)
{
    [JsonIgnore] public override string Kind => "adv.enrolment_request.decided";
}

public interface IDomainEventPublisher
{
    /// <summary>Olayı çağıranın açık transaction'ında yazar; commit ve rollback çağıranındır.</summary>
    Task PublishAsync(DomainEvent domainEvent, DbTransaction transaction, CancellationToken ct = default);
}

public sealed record DomainEventEnvelope(long Id, DateTimeOffset OccurredAt, DomainEvent Event);

/// <summary>Commit sonrası dinleyici. Id sabittir. HandleAsync tekrar çağrılabilir olmalıdır.</summary>
public interface IDomainEventHandler
{
    string Id { get; }
    Task HandleAsync(DomainEventEnvelope envelope, CancellationToken ct = default);
}
```

`DbTransaction` kullanımı yeni değil: `IGradeItemProvisioner` aynı deseni kullanıyor. EF'de `Database.CurrentTransaction!.GetDbTransaction()` ile alınır. Modülün veritabanı olay tablosununkiyle aynı değilse yayıncı hiçbir şey yazmadan 503 `event_transaction_unavailable` verir (öneri).

**Tablolar** (ortak, NTF'ye ait değil):

- `domain_events`: `Id`, `Kind`, `Version`, `ActorUserId`, `OccurredAt`, `Payload` (jsonb).
- `domain_event_deliveries`: `EventId` + `HandlerId` (birincil anahtar), `Attempts`, `NextAttemptAt`, `DeliveredAt`.

**Arka plan görevi** (öneri): saniyede bir bakar ve olayları `FOR UPDATE SKIP LOCKED` ile alır. Hatalı olay artan aralıklarla en çok 10 kez denenir, sonra günlüğe yazılıp bırakılır. CRS dağıtıcısından farkı: hatalı bir olay arkadakileri bekletmez. Aralık `Events:Dispatch:IntervalMilliseconds` ile değişir. Teslimi biten olaylar 30 gün sonra silinir. CRS'nin `crs_events` düzeni değişmez.

**Yeni olay türü eklerken** tür `DomainEventTypes` listesine de yazılır; yazılmazsa birim testi kırılır.

**Kendi testinizde:** Olay yayınlayan testlerde önce `EventsTestDatabase.MigrateAsync(bağlantı)` çağrılır, test konağında `services.UseEventsDatabase(bağlantı)` kullanılır. Aksi hâlde yayın 503 verir ya da tabloyu bulamaz. `UseEventsDatabase` NTF dinleyicisini de kaldırır; kendi dinleyicinizi bu çağrıdan sonra kaydedin.

**Uyumluluk:** Var olan bir olayın alanı silinmez, anlamı değiştirilmez. Gerekirse `Version` artar.

## 4. Olaylar: ne zaman yayınlanır

| Olay | Nerede | Yayınla | Yayınlama |
|---|---|---|---|
| `AssignmentCreated` | `AssignmentStore.AddAsync`: not kalemi açıldıktan sonra, aynı transaction'da | "Öğrencilere bildir" işaretliyse | Kutu boşsa (varsayılan) |
| `AssignmentSubmitted` | `AssignmentService.SaveAsync` ve `SubmitAsync`, `store.WriteAsync` içinde | Durum `submitted` olduğunda; onay istemeyen ödevde her yeniden kayıtta (Moodle gibi) | Taslak kaydında |
| `AssignmentGraded` | `GrdService.SaveAssignmentGradeAsync`: `SaveChangesAsync` sonrası, commit öncesi | Puan görünürse ve puan ya da geri bildirim değiştiyse | Aşağıdaki GRD kurallarına bakın |
| `EnrolmentRequestCreated` | `AdvEnrolmentRequestService.InsertPendingAsync`: commit öncesi | `RequiresAdvisorApproval = true` ise | Otomatik onaylanan talepte |
| `EnrolmentRequestDecided` | `AdvAdvisorDecisionService.DecideLockedAsync`: commit öncesi | `Approved` veya `Rejected` olduğunda | `AutoApproved` ve `CourseDeleted` durumlarında |

**GRD kuralları (Zehra)**
- `Change` değeri:
  - `FirstGrade`: bu denemenin önceki puanı boş, yenisi dolu. Öğrenci "ödevin notlandı" görür.
  - `GradeUpdated`: var olan puan değişti ya da kaldırıldı. Öğrenci "notun güncellendi" görür.
  - `FeedbackOnly`: puan aynı (ya da hiç verilmedi), geri bildirim yazıldı veya değişti. Öğrenci "yeni geri bildirim" görür. Moodle'da da bildirim gider (§7).
- Geri bildirim yalnız silindiyse ve puan aynıysa yayınlanmaz (öneri; Moodle bu durumda da bildirim gönderir).
- Hiçbir şey değişmediyse yayınlanmaz.
- Görünürlük `GradeVisibility.IsHidden` ile hem kalemde hem öğrenci notunda denetlenir. Gizliyse yayınlanmaz; sonradan görünür olunca geriye dönük bildirim de gitmez (Zehra, 24.12.2026).
- Eski bir deneme düzeltildiyse (`transfer = false`) yayınlanmaz (Zehra, 24.12.2026).

**ASG notları (Aslı)**
- `CreateAssignment` isteğine `bool NotifyStudents = false` eklenir. Ödev tablosuna sütun gerekmez.
- `AssignmentService` transaction'ı görmez. Yayını `IAssignmentStore` üzerinden yapın. Yeni teslimin `SubmissionId`'si `SaveChangesAsync` sonrasında oluşur; önce kaydedin, sonra yayınlayın.
- "Teslimin alındı" için ayrı olay yok. NTF aynı `AssignmentSubmitted` olayından hem öğretmen bildirimini hem öğrenci onayını üretir.

**Örnek (GRD)**

```csharp
await db.SaveChangesAsync(ct);
if (change is { } value)   // null: yayınlanacak değişiklik yok, not gizli ya da eski deneme
    await events.PublishAsync(
        new AssignmentGraded(assignment.CourseId, assignmentId, learnerId, value, graderId),
        transaction.GetDbTransaction(), ct);
await transaction.CommitAsync(ct);
```

## 5. NTF: alıcı, metin, bağlantı

Arayüz dili İngilizce olduğu için metinler İngilizcedir. Ders ve ödev adları teslim anında okunur.

| Bildirim türü | Alıcı | Başlık | Bağlantı |
|---|---|---|---|
| `assignment_created` | Dersin etkin öğrencileri (`IAssignmentLearnerQuery`) | New assignment: {ödev} | `/assignments/{id}` |
| `submission_received` | Dersin etkin öğretmenleri (`ICourseTeacherQuery`) | {öğrenci} submitted {ödev} | `/assignments/{id}/submissions/{submissionId}` |
| `submission_receipt` | Teslim eden öğrenci | Your submission for {ödev} was received | `/assignments/{id}` |
| `assignment_graded` | Öğrenci | Your assignment was graded: {ödev} | `/courses/{courseId}/my-grades` |
| `grade_updated` | Öğrenci | Your grade was updated: {ödev} | `/courses/{courseId}/my-grades` |
| `feedback_added` | Öğrenci | New feedback on your assignment: {ödev} | `/courses/{courseId}/my-grades` |
| `enrolment_requested` | Etkin danışman (`IAdvisorAssignmentQuery`) | {öğrenci} requested enrolment in {ders} | `/advising/requests` |
| `enrolment_approved`, `enrolment_rejected` | Öğrenci | Your enrolment request for {ders} was approved / rejected | `/my-enrollment-requests/{requestId}` |

- Kişi kendi yaptığı işlemin bildirimini almaz. Tek istisna `submission_receipt`'tir; göndereni boş yazılır.
- Ders gizliyse `assignment_created` gönderilmez (Moodle gibi). Ders ya da ödev silinmişse bildirim üretilmez, olay teslim edilmiş sayılır.
- Etkin danışman yoksa bildirim üretilmez ve günlüğe uyarı yazılır. Talep, yöneticinin listesinde yine görünür.

**Öğretmen sorgusu** (Sinem, PR #223 ile main'de; `src/Moodle.Application/Abstractions/`):

```csharp
public interface ICourseTeacherQuery
{
    Task<IReadOnlyList<int>> ListActiveTeacherIdsAsync(int courseId, CancellationToken ct = default);
}
```

## 6. NTF verisi, API ve zil

**`ntf_notifications`:** `Id`, `RecipientUserId`, `SenderUserId` (boş olabilir), `Type`, `Title`, `Url`, `CourseId`, `SourceEventId`, `CreatedAt`, `ReadAt` (boş = okunmadı).
Benzersiz: (`SourceEventId`, `RecipientUserId`, `Type`). `course.deleted` gelince o dersin bildirimleri silinir (öneri).

| Uç | İş |
|---|---|
| `GET /api/v1/notifications?cursor=&limit=20` | Kendi bildirimleri, yeniden eskiye |
| `GET /api/v1/notifications/unread-count` | Okunmamış sayısı |
| `POST /api/v1/notifications/{id}/read` | Birini okundu yapar; başkasınınki 404 |
| `POST /api/v1/notifications/read-all` | Tümünü okundu yapar |

- Alıcı her zaman oturumdan okunur. `POST` uçları `CookieWriteProtection` kapsamındadır.
- **Zil:** Açmak okundu yapmaz. Bildirime tıklamak ya da "Mark all as read" okundu yapar.
- **SignalR:** `/hubs/notifications` yalnız "yeni var" sinyali gönderir; içerik API'den okunur. Bağlantı koparsa yeniden bağlanınca sayı tazelenir.
- **Temizlik:** Okunanlar okunduktan 7 gün, tüm bildirimler oluştuktan 30 gün sonra silinir.
- Sinyal yalnız olayı işleyen sunucu örneğine bağlı sayfalara gider. Birden çok örnek çalıştırılırsa SignalR için ortak bir arka uç gerekir; zil o olmadan da sayfa yüklenince güncellenir.
- İlk sürümde e-posta, mobil bildirim ve kişisel bildirim tercihi yok.

## 7. Eşleştirme matrisi için satırlar

Sütunlar `docs/ozellik-eslestirme-*.csv` düzenindedir. Test ve sonuç sütunları kod bitince dolar.

| Eski Moodle işlevi | Yeni sistemdeki karşılığı | Sınıflandırma | Fark ve gerekçesi |
|---|---|---|---|
| Not ya da yalnız geri bildirim kaydedilince öğrenciye bildirim | `assignment_graded`, `grade_updated`, `feedback_added` | korunan | Moodle cron ile gönderir ve öğretmen kapatabilir. Yeni sistemde olayla ve her zaman gider; üç durumun metni ayrıdır. Moodle hepsinde "feedback" metnini kullanır. |
| Gizli not kalemi 24 saat içinde açılırsa bekleyen bildirim gider | Gizliyken kaydedilen not için sonradan bildirim gitmez | bilinçli değiştirilen | Ekip kararı (24.12.2026). |
| Eski denemenin notu düzeltilince de bildirim gider | Yalnız son deneme için gider | bilinçli değiştirilen | Defteri değiştirmeyen düzeltme öğrenciye duyurulmaz (ekip kararı, 24.12.2026). |
| Not defterinden not girilince bildirim yok | Defter hücresinden açılan not ekranında kayıt da bildirim üretir | iyileştirilen | Öğrenci, not nereden girilirse girilsin haber alır. |
| "Send content change notification" kutusu, varsayılan boş | "Öğrencilere bildir" kutusu, varsayılan boş | bilinçli değiştirilen | Moodle tüm etkin katılımcılara gönderir, yeni sistem yalnız öğrencilere. |
| Teslimde öğretmene bildirim, varsayılan kapalı | Teslimde öğretmene her zaman bildirim | bilinçli değiştirilen | Öğretmen teslimi ayar yapmadan görür. |
| Öğrenciye teslim onayı, varsayılan açık | `submission_receipt` | korunan | Moodle ayrıca teslim özetini ekler; yeni sistem yalnız bağlantı verir. |
| Kayıt talebi bildirimi yok | Danışmana talep, öğrenciye karar bildirimi | yeni | Moodle çekirdeğinde danışman onaylı kayıt yok. |
| Zil, okundu bilgisi, 7 ve 30 günlük temizlik | Aynı kurallar | korunan | Moodle'da "tümü" süresi 2.620.800 sn, yaklaşık 30,3 gün. |
| Okunmamış sayısı sayfa yüklenince gelir | SignalR ile anlık güncelleme | iyileştirilen | Sayfa yenilemek gerekmez. |

Moodle kaynakları: `mod/assign/locallib.php` (`cron`, `apply_grade_to_user`, `notify_graders`, `notify_student_submission_receipt`), `course/classes/task/content_notification_task.php`, `message/output/popup/`, `admin/settings/messaging.php` (hepsi `public/` altında).

## 8. Testler

- **Her modül:** olay doğru koşulda yazılır; yayınlanmaması gereken durumda yazılmaz; işlem geri alınınca olay da kalmaz.
- **Seray:** tekrar teslimde tek bildirim, hatalı olayın diğerlerini bekletmemesi, başkasının bildirimine 404, okundu kuralları, temizlik süreleri, zil için Playwright.
- **İrem:** Bütün modüller aynı derlemede olduğundan derleme başvurusuna bakmak yetmez. Test, `Notifications` ad alanı dışındaki kaynakların bu ad alanını kullanmadığını denetlemeli. İzinli istisnalar: `DependencyInjection.cs`, `Program.cs` ve testler. NTF kodu `Moodle.Domain`, `Moodle.Application`, `Moodle.Infrastructure` ve `Moodle.Api` altındaki `Notifications` klasörlerindedir; arayüzü `Moodle.Web/Layout/NotificationBell.razor` ve `wwwroot/js/notifications.js`'tir.

## 9. Açık konular

1. **Danışman ataması (Sinem, Zehra):** Örnek veri PR #223 ile eklendi. Atama ucu sonraya bırakıldı (24.12.2026).
2. **Belgeler:** Kod bitince `final-rapor.md` (§3.3.8 ve sadeleştirmeler listesi), `WBS-2-tasarim.md` §3.3.4 ve `WBS-1-analiz.md` §4.3.8'deki "bildirim yok / kapsam dışı" ifadeleri sahiplerince güncellenir.
