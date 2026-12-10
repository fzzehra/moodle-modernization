# ADV dönüşüm kaydı

**Tarih:** 07.12.2026 · **Sorumlu:** Sinem Sarıçiçek (ADV 1), Fatma Zehra (ADV 2)\
**İnceleme tabanı:** Moodle 5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1` · Yeni sistem main, `c165da777c872477710358d26592d9f64d0fd2e5` (#137); §7 için main `0422394` (#139); §8 (U-8) için `sinem/adv-u8-course-deletion` dalı, `d67e945` ve bu dalın main `0422394` ile birleşimi `128a9bd`.

Kaydın dayandığı belgeler: [WBS-1 §4.3](../WBS-1-analiz.md) (ADV analizi, ADV-BUG-01–04, T-ADV-E01–E04), [WBS-2 §3.3](../WBS-2-tasarim.md) (tasarım), [ADV ortak sözleşmeleri][contracts] (K1–K7, arayüzler), [WBS-4 §1](../WBS-4-yeni-islevler-aktarim.md) (ADV 1 geliştirme ve YZ kayıtları), [WBS-5 §7](../WBS-5-karsilastirmali-test.md) (ADV kabul testleri) ve [izlenebilirlik][trace]. Moodle tablo adları kurulum öneki olmadan yazılmıştır. Moodle satır numaraları WSL'deki Moodle kaynak ağacında `cfe123f2` revizyonunda (`git rev-parse HEAD` ile) doğrulandı.

Bu kayıt ADV 1'i (ön şart, kontenjan, kayıt talebi, ders tamamlama; Sinem) ve ADV 2'yi (danışman onay akışı; Fatma Zehra, bkz. [ADV 2](#adv-2-danışman-onay-akışı)) belgeler.

## Dönüşümün kapsamı

ADV, Moodle'da karşılığı olmayan yeni bir modüldür: Moodle çekirdeğinde "danışmanlık" eklentisi, danışman rolü veya ders-arası ön şart kontrolü yoktur ([WBS-1 §4.3.1](../WBS-1-analiz.md)). Bu yüzden dönüşüm iki türlüdür:

- **Yeni işlev (Y sınıfı):** ders-arası zorunlu ve yumuşak ön şart (ADV-FR-01–03), danışman onayı (ADV-FR-04–05, ADV 2), alternatif ders önerisi (ADV-FR-07, İrem/PLAN).
- **Korunan Moodle kuralları (K sınıfı):** kontenjan dolunca yeni kaydın reddi (ADV-FR-06, ADV-BR-03), kaydı yapan ve zamanın ayrı tutulması (ADV-BR-01), aynı kullanıcının aynı derse bir kez kaydı (ADV-BR-02), bağlam ve yetenek üzerinden yetki (ADV-BR-04). Bunlar Moodle'ın kayıt altyapısındaki (`enrol_user()`, self-enrolment kontenjanı, `has_capability()`) davranışlardır.

Bilinçli değişiklik: Moodle'da kontenjan bir self-enrolment örneğinin sınırıdır; yeni sistemde ders başına tek kontenjandır ve tüm kayıt yollarını kapsar (ADV-BUG-04, K2). Dışarıda kalanlar ve henüz yapılmayanlar "Kapsam sınırları" bölümündedir.

Teknolojik dönüşümde Moodle'ın `enrol_plugin::enrol_user()`, `enrol_self` kontenjan denetimi, `course_completions` tablosu ve `accesslib` yetenek denetimi; C# / .NET 10 modüler monolitte şu katmanlara taşındı:

- **Domain:** `PrerequisiteRule`, `CourseCapacity`, `CompletedCourse`, `EnrolmentRequest`, `AdvisorAssignment` varlıkları ve enum'lar ([AdvisingEntities.cs][n-entities]); U-8 ile talebe `CourseDeletedAt` alanı ve `CourseDeleted = 5` durumu eklendi.
- **Application:** ortak arayüzler ve DTO'lar: `IPrerequisiteQuery`, `ICapacityQuery`, `ICourseEnrolmentCommand`, `IEnrolmentRequestService`, `IAdvisorDecisionService`, `IAdvisorAssignmentQuery`, `IStudentCapacityGate`, `ICourseAdvisingSettingsService`; hata kodları ([AdvisingContracts.cs][n-contracts]). CRS ders silme yolları için `ICourseDeletionGuard` (U-8).
- **Infrastructure:** EF Core/PostgreSQL ([AdvDbContext][n-db], `InitialAdv` ve `AdvCourseDeletionCleanup` migration'ları, beş iş tablosu ve `adv_course_deletion_receipts`), K1 kilidi ([AdvCourseCapacityLock][n-lock], [AdvStudentCapacityGate][n-gate]), gerçek servisler ve CRS kayıt komutu ([CrsCourseEnrolmentCommand][n-command]); `course_completions` aktarım adımı ([CourseCompletionsStep][n-completions-step]); U-8 ders yaşam döngüsü kilidi, silme ön kontrolü ve `course.deleted` temizliği ([AdvCourseLifecycleLock][n-lifecycle], [AdvCourseDeletionGuard][n-guard], [AdvCourseDeletedExtension][n-deleted]); yalnız geliştirme/testte çözülen sahteler (`Infrastructure/Fakes/`).
- **Api:** kontenjan ve onay ayarı uçları ([AdvEndpoints][n-endpoints]). Öğrenci kayıt talebinin dört ucu #158 ile main'e alındı (§3, [WBS-4 §1.13](../WBS-4-yeni-islevler-aktarim.md)).
- **Web:** ADV 1 öğrenci sayfaları (uygunluk ve talep, kendi talepleri, talep ayrıntısı) #178 ile main’e alındı (§3, [WBS-4 §1.15](../WBS-4-yeni-islevler-aktarim.md)). Kontenjan/danışman onayı ayarı ve tamamlama yönetimi sayfaları #165 ile eklendi (§5, §6). Ön şart yönetimi sayfası #175 ile eklendi (§1).

ADV ayrı bir `AdvDbContext` kullanır; diğer modüllere FK kurulmaz. CRS'ye yalnız `ICourseEnrolmentCommand` ve ders varlığı okumasıyla bağlanılır. Kimlik `ICurrentUser`'dan, zaman `TimeProvider`'dan alınır.

### Kanıtların okunması

- **Tarihsel:** Daha önce kaydedilmiş koşu (Moodle karakterizasyonu veya geçmiş yeni sistem koşusu). Tarih ve kaynakla yazılır; bu kayıt için yeniden koşulmuş sayılmaz.
- **Yeni koşu:** Bu kayıt hazırlanırken (07.12.2026) çalıştırılan koşu. Revizyon: main `c165da7` üzerine `sinem/adv-advisor-query` dalının `IAdvisorAssignmentQuery.GetAdviseeIdsAsync` değişikliği (§7). Ortam: Testcontainers PostgreSQL 17. Hedefli sınıflar; tam paket çalıştırılmadı.
  - Entegrasyon: `AdvServicesPostgresTests` 12, `AdvCourseSettingsTests` 7, `CrsCourseEnrolmentCommandPostgresTests` 17, `AdvPostgresTests` 16, `CrsEnrolmentAuditPostgresTests` 6, `CourseCompletionsMigrationTests` 1 → **59/59 başarılı**, 0 atlanan.
  - Birim: `AdvSkeletonTests`, `AdvStudentCapacityGateTests`, `AdvDatabaseConfigurationTests`, `CrsEnrolmentAuditTests`, `AdvisorAssignmentQueryFakeTests` → **51/51 başarılı**.
- **Yeni koşu (U-8, 07.12.2026):** U-8 değişiklikleri main `0422394` üzerine uygulanmış ağaçta tam paketler: birim **695/695**; entegrasyon **650 başarılı, 0 başarısız, 1 atlanan** (ClamAV gerektiren `T_FILE_14`). Koşulan ağaç (`e57ad87`) birleşim commit'i `128a9bd`'nin ağacıyla birebir aynıdır; birleşimden sonra yeniden koşulmadı.
- **Kaynak testi:** Testin depoda bulunması. Başarılı koşu kanıtı sayılmaz.
- **WBS-5:** ADV 1 K sınıfı eski–yeni karşılaştırmaları #186 ile tamamlandı. T-ADV-06 ve T-ADV-BR01 **Aynı**, T-ADV-06-TF **Fark**, T-ADV-BR02 ve T-ADV-BR04 **Kısmen**. [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md)

## 1. Ders-arası ön şart değerlendirmesi (ADV-FR-01, 02, 03)

### Eskide

Moodle'da ders-arası ön şart yoktur (ADV-BUG-01). En yakın karşılık "Restrict access → Activity completion" koşuludur; `availability_completion\condition::is_available()` ([`condition.php:135`][m-availability]) yalnız aynı dersin `modinfo` verisinde bulunan etkinliği değerlendirir. T-ADV-E02'de SENG201'deki bir etkinlik SENG101'in `modinfo`'sunda bulunamadı; koşul erişimi kapatır, ders-arası kısıt kurulamaz ([WBS-1 §4.3.10](../WBS-1-analiz.md)). Ders tamamlama `course_completions` tablosundadır (`userid, course` benzersiz, `timecompleted`) ([`lib/db/install.xml:203`][m-course-completions]), ancak kayıt sırasında sorgulanmaz. "Önerilir" türünden yumuşak kısıt yoktur.

### Yolu

Arayüzler ve veri modeli ADV ortak sözleşmelerinde ekipçe kesinleştirildi; PLAN da aynı `IPrerequisiteQuery`'yi kullandığı için toplu sorgu eklendi ([sözleşme §5.1][contracts]). Kararlar:

- Ön şart, öğrencinin ADV `adv_completed_courses` tablosunda gerekli ders için kaydı varsa sağlanmış sayılır; GRD notuna bağımlılık yoktur (ekip kararı "Ön şart tamamlama").
- Yalnız doğrudan kurallar değerlendirilir; geçişli zinciri PLAN kendisi kurar.
- Zorunlu ön şart sağlanmazsa talep `422 adv_prerequisite_not_met` ile reddedilir ve mesaj eksik dersin adını içerir; yumuşak kısıt kaydı engellemez, `SoftWarnings` olarak döner.

Kod Claude Code (Claude Opus 5.5) ile üretildi ([WBS-4 §1.9](../WBS-4-yeni-islevler-aktarim.md), #119). Ön şart **yönetimi** (ADV-FR-01) 08.12.2026'da eklendi ([WBS-4 §1.14](../WBS-4-yeni-islevler-aktarim.md)): `AdvPrerequisiteManagementService` kuralları listeler, oluşturur, günceller ve siler. Hard/Soft türleri korunur. Kendine ön şart, tekrar ve doğrudan ya da dolaylı döngü reddedilir; sürüm kontrolü yapılır. Yazımlar sözleşme §6 sırasını izler: ön şart grafiği kilidi (ADVG) → ilgili derslerin K1 kilitleri → yaşam döngüsü kilitleri, artan kimlik sırasıyla. Döngü kontrolü kilitlerden sonra güncel grafikte yapılır. Dört uç (`GET`/`POST /courses/{courseId}/prerequisites`, `PUT`/`DELETE …/{ruleId}`), `adv_prerequisite_self`/`_duplicate`/`_cycle` kodları ve sayısal `kind` K9 ile onaylandı ([sözleşme §8][contracts]). Bulunamayan, silinmekte olan ve çağırana görünmeyen gerekli ders aynı `404 course_not_found` yanıtını alır; tekrar ve döngü kontrolü bundan sonra yapıldığı için gizli derse ait bilgi sızmaz. K9b: listede görünmeyen gerekli derse ait kural tamamen çıkarılır; `PUT`'ta gerekli ders değişmedikçe kontroller tekrarlanmaz.

### Yenide

`AdvPrerequisiteQuery` ([kaynak][n-prereq]) `EvaluateAsync` (tekli ve toplu) ve `ListCompletedCoursesAsync` sunar; bilinmeyen ders `CourseNotFound`, geçersiz kullanıcı `422 invalid_user`. Kurallar `adv_prerequisite_rules` tablosundadır (`Kind`: Hard/Soft, `Version` eşzamanlılık belirteci; aynı kuralın tekrarı benzersiz indeksle engellenir). Talep servisi `AdvEnrolmentRequestService.SubmitAsync` ([kaynak][n-request]) zorunlu ön şart sağlanmazsa talep oluşturmadan `422` döndürür.

### Kanıt

| Gereksinim | Test | Kanıt türü ve sonuç |
| --- | --- | --- |
| ADV-FR-01 | T-ADV-01 | Yönetim servisi ve uçları var (08.12.2026). `AdvPrerequisiteManagementTests` 20/20 geçti; kapsam: yetki, döngü, eşzamanlı döngü, sürüm ve ders silme yarışları. Kural okuma `Prerequisite_query_evaluates_direct_rules_against_completed_courses` ile sınanır. Sözleşme K9 ile onaylandı; gerekli ders görünürlüğü ve varlık sızıntısı yokluğu da sınanıyor. Yönetim sayfası (`CoursePrerequisites.razor`) eklendi; erişim mevcut `GET /api/v1/auth/permissions` ucuyla doğrudan `adv.prerequisite.manage` yetkisine bağlı, `adv.capacity.manage` kullanılmıyor. `AdvPrerequisiteUiTests` 23/23 ve `adv-prerequisite-api.test.mjs` geçti (WBS-4 §1.16). Uçtan uca koşular (09.12.2026; [1. koşu](../../ortam/testler/adv-kabul/2026-12-09/report.md), [2. koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu2/report.md)): ilk iki koşuda oturum açma adımında süre aşıldı. **Uçtan uca (Playwright, 09.12.2026, 3. koşu): geçti.** Öğretmen zorunlu ön koşulu arayüzden tanımladı, öğrenci uygunluk ekranında gördü ([3. koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md)). T-ADV-01 kabul edildi. |
| ADV-FR-02 | T-ADV-02; `AdvServicesPostgresTests.Unmet_hard_prerequisite_is_422_naming_the_course_then_auto_approval_enrols_with_soft_warnings`, `Prerequisite_query_evaluates_direct_rules_against_completed_courses` | **Yeni koşu:** geçti (422, mesajda ders adı, talep oluşmadı). **Tarihsel (Moodle):** T-ADV-E02, ders-arası kısıt yok. Uçtan uca koşular (09.12.2026; [1. koşu](../../ortam/testler/adv-kabul/2026-12-09/report.md), [2. koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu2/report.md)): ilk iki koşuda oturum açma adımında süre aşıldı, doğrulama başarısız olmadı. **Uçtan uca (Playwright, 09.12.2026, 3. koşu): geçti.** Tarayıcıda gönderilebilir talep düğmesi yok, API `422 adv_prerequisite_not_met` ([3. koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md)). |
| ADV-FR-03 | T-ADV-03; aynı test | **Yeni koşu:** geçti (yumuşak kısıt `SoftWarnings` içinde, kayıt oluştu). Uyarı API'de (#158) ve öğrenci sayfasında (#178) gösteriliyor. **Uçtan uca (Playwright, 09.12.2026, 2. koşu): geçti.** Uyarı gösterildi, tarayıcıdaki talep `201`, öğrenci kaydoldu, ders silindikten sonra talep tarihsel kayıt olarak kaldı ([rapor](../../ortam/testler/adv-kabul/2026-12-09-kosu2/report.md)); 3. koşuda yeniden geçti ([3. koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md)). |

## 2. Kontenjan (ADV-FR-06, ADV-BR-03; K1, K2, K3)

### Eskide

Self-enrolment kontenjanı `enrol_self::can_self_enrol()` içinde denetlenir: `customint3 > 0` ise `user_enrolments` satırları **aynı kayıt örneği** (`enrolid`) için sayılır ve sınıra ulaşıldıysa `maxenrolledreached` döner ([`enrol/self/lib.php:334-339`][m-self-capacity]). Var olan kayıtlar etkilenmez. T-ADV-E01'de kontenjan 1 iken ikinci öğrencinin self-enrol denemesi reddedildi; aynı derse manuel kayıtla eklenmiş 6 kullanıcının sayaca hiç girmediği görüldü (ADV-BUG-04).

### Yolu

Ekip kararlarıyla kontenjan ADV'de ders başına tek satır oldu ve tüm Student kayıt yollarını kapsadı:

- **K2 (06.12.2026 güncellemesi):** rolü Student olan, askıda olmayan, süresi dolmamış kayıtlar sayılır; ileri tarihli kayıtlar dahildir; bekleyen talepler sayılmaz. İlk karar ileri tarihlileri saymıyordu; tarihi gelince loglanmayan aşım oluşabileceği gösterilince değiştirildi ([WBS-4 §1.12](../WBS-4-yeni-islevler-aktarim.md), #129).
- **K1:** yarış ders başına ADV danışma kilidiyle (`pg_advisory_xact_lock`) çözüldü; sıra ADV kilidi → CRS ders kilidi; CRS ADV kilidini asla almaz ([sözleşme §6][contracts]).
- **K3:** yetkili elle kayıt kontenjanı aşabilir, aynı protokole katılır, aşım loglanır.
- Sınır kontenjandan sayılan öğrenci sayısının altına indirilebilir; mevcut kayıtlar çıkarılmaz (ADV-BR-03).

Gerçek CRS komutu ve K1 protokolü #117, kontenjan sorgusu #119, ayar yönetimi #125, K2 güncellemesi #129 ile birleşti. Yeniden etkinleştirme yarışı ve K6 DI örtüşmesi geliştirme sırasında açık konu olarak kaydedilip kapatıldı ([WBS-4 §1.8](../WBS-4-yeni-islevler-aktarim.md)).

### Yenide

- `CrsCourseEnrolmentCommand` ([kaynak][n-command]) CRS ders kilidi altında mevcut kaydı okur, `CountsTowardCapacity` koşuluyla sayar, sınırı aşmıyorsa kaydeder; doluysa `CourseFull`. `AllowOverCapacity` (K3) aşımı loglar.
- `AdvStudentCapacityGate` ([kaynak][n-gate]) ADV transaction'ında K1 kilidini alır, sınırı okur ve komuta verir; ADV ve CRS'nin aynı veritabanında olduğunu doğrular. CRS elle Student kaydı ve kaydı kontenjandan sayılır hâle getiren güncellemeler de kapıdan geçer (`CrsService`).
- `AdvCapacityQuery` ([kaynak][n-capacity]) kilitsiz, bağlayıcı olmayan anlık görüntüdür (PLAN ve uygunluk için); satır yoksa sınırsız.
- Tablo: `adv_course_capacities` (`MaxActiveStudents` boş = sınırsız, `RequiresAdvisorApproval` varsayılan false, `Version`).
- Hata: `409 adv_course_full`.

### Kanıt

| Gereksinim | Test | Kanıt türü ve sonuç |
| --- | --- | --- |
| ADV-FR-06 | T-ADV-06; `AdvServicesPostgresTests.Existing_enrolments_and_full_course_are_reported_in_contract_order`, `K1_Concurrent_auto_approvals_fill_exactly_the_capacity_and_leave_no_pending_rows`, `Capacity_query_counts_capacity_students_including_future_dated_and_omits_unknown_courses`; `CrsCourseEnrolmentCommandPostgresTests` (K1/K2/K3); `AdvPostgresTests.K1_*` | **Yeni koşu:** geçti (dolu derste 409; 8 eşzamanlı talepte kontenjan 2 iken tam 2 kayıt; ileri tarihli sayılır, askıdaki/süresi dolmuş sayılmaz). **Tarihsel (Moodle):** T-ADV-E01 geçti. **Uçtan uca (Playwright, 09.12.2026): geçti.** Tarayıcıda tıklanabilir talep düğmesi yok, API `409 adv_course_full`, öğrenci kaydedilmedi; üç koşuda da geçti ([1. koşu](../../ortam/testler/adv-kabul/2026-12-09/report.md), [2. koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu2/report.md), [3. koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md)). T-ADV-06 **Aynı**. Kontenjan 1 iken ilk kayıt oluştu, ikinci deneme kayıt oluşturmadan reddedildi ve ilk kayıt korundu. T-ADV-06-TF **Fark**. Moodle aynı self-enrolment örneğinin kayıtlarını sayar. Yeni sistem dersin K2 kapsamındaki Student kayıtlarını sayar ve elle kaydı da hesaba katar. [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |
| ADV-BR-03 | `AdvCourseSettingsTests.Lowering_the_limit_below_active_students_keeps_existing_enrolments_and_blocks_new_ones` | **Yeni koşu:** geçti (mevcut kayıtlar silinmedi, ders dolu göründü). T-ADV-06 **Aynı**. Kontenjan 1 iken ilk kayıt oluştu, ikinci deneme kayıt oluşturmadan reddedildi ve ilk kayıt korundu. T-ADV-06-TF **Fark**. Moodle aynı self-enrolment örneğinin kayıtlarını sayar. Yeni sistem dersin K2 kapsamındaki Student kayıtlarını sayar ve elle kaydı da hesaba katar. [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |

## 3. Kayıt talebi ve otomatik onay (ADV-BR-02; K5)

### Eskide

Moodle'da talep ve onay kavramı yoktur; kayıt `enrol_user()` ile doğrudan yazılır ([`lib/enrollib.php:2113`][m-enrol-user]). Aynı kayıt örneğine ikinci kayıt `user_enrolments (enrolid, userid)` benzersiz indeksiyle engellenir ([`install.xml:321`][m-ue-unique]); bir derste birden çok kayıt örneği olabileceği için kural örnek başınadır.

### Yolu

Sözleşme §5.5 kontrol sırasını ve §6 protokolünü belirledi. Kararlar:

- Danışman onayı ders bazlıdır, varsayılan kapalıdır (K5). Kapalıysa talep otomatik onaylanır: Pending satırı commit edilir, ardından K1 kapısı altında komut çağrılır ve talep aynı ADV transaction'ında güncellenir.
- Bir öğrencinin aynı derste en fazla bir bekleyen talebi olur (kısmi benzersiz indeks); CRS kaydı zaten benzersizdir.
- Komut başarılı olup talep güncellenemezse ("yarım kalan onay") sonraki gönderim tamamlar; komut başarısızsa engelleyici satır kalmaz. Kilit beklenirken eşzamanlı bir gönderimle tamamlanmış talep yeniden okunur ve hatasız döner; bu yarış ilk sürümde başarısızdı ve test eklenerek düzeltildi ([WBS-4 §1.9](../WBS-4-yeni-islevler-aktarim.md)).
- Talebi yalnız sahibi, öğrencinin etkin danışmanı ve site yöneticisi görür; görme yetkisi olmayana `404` (varlık sızdırılmaz).

### Yenide

`AdvEnrolmentRequestService` ([kaynak][n-request]): `SubmitAsync`, `ListMineAsync`, `GetAsync`, `GetEligibilityAsync`. Kontrol sırası ([sözleşme §5.5][contracts]): `401 not_authenticated` → bilinmeyen veya gizli ders `404` → var olan kayıt `409 adv_already_enrolled` / `adv_enrolment_conflict` → bekleyen talep `409 adv_request_pending` → zorunlu ön şart `422 adv_prerequisite_not_met` (talep oluşturulmaz) → dolu ders `409 adv_course_full`. Tablo: `adv_enrolment_requests` (durum, karar zamanı, karar veren, gerekçe, `Version`). Otomatik onayda talep `AutoApproved` olarak karar zamanıyla kaydedilir. Ders silinirse bekleyen talep `CourseDeleted` olur (§8).

**Öğrenci API'si (#158 ile main'de).** Dört uç servisi çağırır, iş kuralını tekrar yazmaz: `GET /courses/{courseId}/enrollment-eligibility` (geçici yol), `POST /courses/{courseId}/enrollment-requests` (WBS-2 §3.3.2; yeni talep `201` + `Location`, var olan kendi talebi tamamlandıysa `200`), `GET /enrollment-requests/mine` (geçici yol), `GET /enrollment-requests/{requestId}`. `POST` ders bağlamında `adv.request.create` (K4) ister; öğrenci kimliği yalnız oturumdan alınır.

**K4 ile yarım kalan otomatik onay (uygulandı; ekip kararı 08.12.2026).** Yarım kalan onayda öğrenci etkin Student olduğu için K4 `POST`'u reddeder. K4 değiştirilmedi; reddedilen istekte uç `CompleteOwnHalfFinishedAsync`'i çağırır ([sözleşme §5.5][contracts]). Yalnız oturum sahibinin danışman onayı gerektirmeyen `Pending` talebi tamamlanır; yeni talep ve CRS yazımı yoktur. Yönetici, başka kullanıcı, onay gerektiren talep ve etkin olmayan kayıtta `403` korunur. Kilit sırası talep satırı → K1 → U-8 yaşam döngüsü → CRS kayıt satırı (`FOR SHARE`); satır kilidi, K1 almayan CRS güncellemelerinin ve kayıt silmenin etkin Student doğrulamasını commit'e kadar geçersiz kılmasını önler. Kurtarma yeni bir kayıt/onay kararı değildir: kontenjan (öğrenci bir kez sayılır) ve zorunlu ön koşul kilit altında yeniden değerlendirilir, ihlal engellemez ve talebin `Reason` alanına yazılır; site yöneticisi talep detayında görür. Ders silinmiş ya da silinmekteyse `409 adv_course_deleted` döner, talep değişmez. Normal akıştaki kurallar değişmedi ([sözleşme §6][contracts]). `403`, HTTP katmanındaki K4 denetimidir; servis iş kuralı ihlalinde `409`/`422` verir. Ayrıntı [WBS-4 §1.13](../WBS-4-yeni-islevler-aktarim.md)'tedir.

**Gizli ön koşullar (K9b).** Eligibility ve talep yanıtları gerekli dersin görünürlüğüne göre süzülür. Gizli zorunlu koşul engeller, gizli önerilen koşul uyarı üretir. Görünür diziler yalnız görünür kural sayısını verir. Otomatik kurtarma notu zorunlu ön koşul ihlalini genel biçimde ifade eder ve varsa kontenjan sayılarını korur. Eski otomatik notlar okunurken aynı biçime getirilir. Manuel karar gerekçeleri ve geçmiş veritabanı kayıtları korunur.

**Öğrenci sayfaları (#178 ile main’de).**
- **Sayfalar:** `/courses/{id}/enrollment` (uygunluk ve talep), `/my-enrollment-requests` ve `/my-enrollment-requests/{id}`.
- **Kararlar sunucuda:** sayfalar dört ucu ayrı bir istemci ve izin listesiyle (`AdvStudentApiClient`, `adv-student-api.js`) çağırır; öğrenci kimliği, gövde ya da sorgu göndermez. Düğme yalnız `canSubmit` ile açılır; yarım kalan kendi talebi için aynı `POST` gönderilir. `201`/`200` ayrı mesajla, hata kodları öğrenci diliyle gösterilir.
- **Ders adları:** CRS'nin mevcut `GET /courses/{id}` ucundan alınır; alınamazsa "Ders #id" gösterilir. API ve DTO değişmedi.
- **Gizli ön şartlar:** yanıtlardaki kural dizileri yalnız görünür kuralları içerir; `hasHidden*` göstergeleri doğruysa sunucunun genel uyarısı gösterilir, gizli ders kimliği ya da adı gösterilmez. Uygunluk kararı `hardSatisfied` ve `canSubmit`'ten okunur, boş listeden çıkarılmaz.
- **Değişmeyenler:** ADV 2 danışman ekranı ve taşıması. Ayrıntı [WBS-4 §1.15](../WBS-4-yeni-islevler-aktarim.md)'tedir.

### Kanıt

| Gereksinim | Test | Kanıt türü ve sonuç |
| --- | --- | --- |
| ADV-BR-02 | `AdvPostgresTests.Unique_indexes_reject_duplicate_rules_completions_pending_requests_and_active_advisors`; `AdvServicesPostgresTests.K5_Course_requiring_approval_creates_one_pending_request_and_no_enrolment`, `Existing_enrolments_and_full_course_are_reported_in_contract_order` | **Yeni koşu:** geçti (eşzamanlı iki gönderimde tek Pending; var olan kayıtta 409). T-ADV-BR02 **Kısmen**. Aynı yöntemle ikinci deneme iki sistemde de ikinci kayıt oluşturmadı. Moodle aynı derste farklı yöntem örnekleriyle iki satıra izin verdi. Yeni sistem ders başına tek kayıt tutup ikinci yazımı reddetti. [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |
| Öğrenci API'si (ADV-FR-02, 03, 06; ADV-BR-02, 04) | `AdvStudentApiTests` (birim 6, entegrasyon 16) | **Geliştirme testi:** geçti (`401`, K4 `403`, ilgisiz kullanıcıya `404`, öğrenci seçiminde `400`, `201` + `Location`, servis hata kodları, kurtarmada `200`, eşzamanlı gönderim ve kurtarma). Tarayıcı kabulü için #183 kayıtlarına, Moodle karşılaştırması için WBS-5 §7’ye bakılır. |
| Öğrenci sayfaları (ADV-FR-02, 03, 04, 05, 06) | `AdvStudentUiTests` (bUnit 58), `adv-student-api.test.mjs` (node 4), `AdvStudentBlazorHostingTests` (5) | **Geliştirme testi (08.12.2026):** geçti. Kapsam: uygunluk gösterimi, düğmenin `canSubmit`'e bağlı olması, gövdesiz `POST`, `201`/`200` mesajları, hata kodu mesajları, liste, ayrıntı ve "Ders #id" geri dönüşü. Bu koşu bileşen düzeyindedir. T-ADV-02, 03 ve 06’nın tarayıcı kabulü #183 ile ayrıca kaydedildi. |
| Yarım kalan onayın kurtarılması | `AdvServicesPostgresTests`, `AdvSkeletonTests`, `AdvLifecycleWritePathsTests` | **Geliştirme testi (#158):** geçti (yetkisiz/yönetici/onay gerektiren/etkin olmayan kayıtta yazım yok; silinmiş ya da silinmekte olan derste `409 adv_course_deleted`; kontenjan, ön koşul ve birlikte ihlalde tamamlanma ve `Reason` kaydı; normal akışta `422`/`409`; eşzamanlı kurtarmada tek güncelleme; eşzamanlı CRS askıya alması). |
| Otomatik onay ve dayanıklılık | `Half_finished_auto_approval_is_completed_and_failed_command_leaves_no_blocking_row`, `Auto_approval_completed_meanwhile_by_a_concurrent_submission_returns_it_without_error`, `Submit_checks_session_and_course_visibility_first`, `K4_Request_is_visible_to_owner_assigned_advisor_and_site_manager_only` | **Yeni koşu:** geçti. Ayrı gereksinim kimliği yok (sözleşme §5.5, §6). |

### Reddedilen talepte alternatif ders önerileri (ADV-FR-07)

Öğrencinin kendi `Rejected` talebinin ayrıntısında ret gerekçesinin altında PLAN alternatifleri gösterilir. [Talep ayrıntısı](../../src/Moodle.Web/Pages/EnrollmentRequestDetail.razor) oturum kimliğini talep sahibiyle karşılaştırır. Danışman veya yönetici başka bir öğrencinin talep ayrıntısını açtığında öneri çağrısı yapılmaz. [Öneri bölümü](../../src/Moodle.Web/Plan/EnrollmentAlternatives.razor) yükleniyor, boş sonuç ve yeniden denenebilir hata durumlarını gösterir. Ret gerekçesi öneri çağrısından bağımsız görünür kalır.

[PlanApiClient](../../src/Moodle.Web/Plan/PlanApiClient.cs) mevcut `GET /api/v1/students/me/plan/alternatives/{rejectedCourseId}` ucunu çağırır. Öğrenci kimliği URL'ye eklenmez. Öneriler PLAN'ın oturum sahibine uyguladığı görünürlük ve uygunluk kontrollerinden geçer. Arayüz sunucunun döndürdüğü ders kodu, adı ve gerekçeleri gösterir.

**Geliştirme kanıtı.** ADV öğrenci arayüzü ve PLAN hedefli birim testleri 83/83, ADV barındırma ve PostgreSQL entegrasyonu 10/10, PLAN ve ADV öğrenci taşıması testleri 6/6 geçti. Bileşen testinde görünür alternatif ret gerekçesinin altında gösterildi. Gerçek PLAN ucu ile yapılan entegrasyon testinde görünür alternatif döndü, gizli ders ve reddedilen ders listede yer almadı.

**T-ADV-07 gerçek tarayıcı kabulü geçti (#185).** #184’ü içeren `198755d` imajında öğrenci kendi gerekçeli reddini açtı. PLAN isteği 200 döndü, görünür alternatif gerekçenin altında yer aldı ve gizli ders listelenmedi. [#185 T-ADV-07 raporu](../../ortam/testler/adv-kabul/2026-12-09-t07/report.md)

**Tekrar koşusu.** [Playwright senaryosu](../../tests/e2e/specs/adv-alternatives.spec.mjs) için ayrı kabul ortamında bir öğrenciye ait gerekçeli reddedilmiş talep, koşulları karşılayan görünür bir alternatif ve öğrencinin görme yetkisi bulunmayan bir gizli alternatif hazırlanır. `E2E_BASE_URL` ve `ADV_ALTERNATIVES_` önekli öğrenci, parola, talep kimliği, reddedilen ders kimliği ve iki dersin kısa adı senaryoya ortam değişkenleriyle verilir. Test öğrenci hesabıyla oturum açar, Kayıt taleplerim üzerinden talebi açar, ret durumunu ve gerekçesini doğrular. Gerekçenin altında görünür alternatifi bekler ve gizli alternatifin bulunmadığını kontrol eder. `tests/e2e` dizininde `npx playwright test specs/adv-alternatives.spec.mjs` ile çalıştırılır.

## 4. Kaydı yapan ve kayıt zamanı (ADV-BR-01, ADV 1 tarafı)

### Eskide

`enrol_user()` yeni `user_enrolments` satırında `modifierid = $USER->id` ve `timecreated = time()` yazar ([`enrollib.php:2145-2147`][m-modifier-create]). `update_user_enrol()` her güncellemede `modifierid`'i üzerine yazar ([`enrollib.php:2261-2262`][m-modifier-update]); yani Moodle'da `modifierid` ilk kaydı yapanı değil son değiştireni gösterebilir.

### Yolu

Ekip kararıyla CRS kayıt tablosuna `EnrolledBy` ve `EnrolledAt` eklendi (#85). Değerler yalnız kayıt oluşturulurken yazılır, güncellemeler değiştirmez; istemci bu alanları gönderemez. Eski kayıtlar ve örnek veri için bilgi uydurulmadı, `null` kalır. **U-10 ekip kararı (10.12.2026):** `EnrolledBy` elle kayıtta oturumdaki kullanıcı, danışman onayında kararı veren danışman, otomatik onayda öğrencinin kendisidir; `EnrolledAt` sunucu saatidir (`TimeProvider`). Karar üç kayıt yolunda da uygulanır. `EnrolledBy` kurala zaten uyuyordu. `EnrolledAt` #196 ile üç yolda da kayıtlı `TimeProvider`'dan okunur ve veritabanı hassasiyetine (mikrosaniye) kırpılır (`CrsService.UtcNowAtDatabasePrecision`). ADV yolunda `CrsCourseEnrolmentCommand` aynı alanları yazar (#117). Aktarımdaki `modifierid → EnrolledBy` eşlemesi Seray'ın işidir (#127).

### Yenide

`crs_enrolments.EnrolledBy` (`integer`, FK yok) ve `EnrolledAt` (`timestamptz`), nullable ve varsayılansız (migration `20261205134752_CrsEnrolmentAudit`). Elle kayıtta oturum kullanıcısı, ADV danışman onayında kararı veren danışman, ADV otomatik onayında talebi veren öğrenci yazılır. Kayıt zamanı üç yolda da `TimeProvider`'dan okunan sunucu zamanıdır (U-10, #196). Danışman kararının bilgisi (karar veren, gerekçe) ADV 2'dedir.

### Kanıt

| Gereksinim | Test | Kanıt türü ve sonuç |
| --- | --- | --- |
| ADV-BR-01 (ADV 1 tarafı) | `CrsEnrolmentAuditPostgresTests` (6), `CrsEnrolmentAuditTests` (birim), `CrsCourseEnrolmentCommandPostgresTests.Command_enrols_with_audit_counts_only_active_students_and_retries_idempotently`, otomatik onay testi; U-10 `TimeProvider` regresyonları (#196, sahte saatle): `CrsEnrolmentAuditPostgresTests.ADV_BR_01_Manual_enrolment_takes_EnrolledAt_from_the_registered_TimeProvider_at_database_precision`, `AdvStudentApiTests.Auto_approval_records_the_student_and_EnrolledAt_from_the_registered_TimeProvider`, `AdvDecisionPostgresTests.ADV_BR_01_approval_records_the_deciding_advisor_and_EnrolledAt_from_the_same_TimeProvider_as_DecidedAt` | **Yeni koşu:** geçti. #196 dalında (ağacı main `85e227f` ile aynı) sahte saat regresyonları 3/3; düzeltme geri alınınca iki API testi gerçek saati yazdığı için başarısız oldu, danışman testi derlenmedi. Aynı dalda ADV ve CRS entegrasyon 401/401, birim 383/383 (10.12.2026). Merge sonrası main `85e227f`: CI #378 ve SonarCloud #225 başarılı (birim 912/912; entegrasyon 863 başarılı, 2 atlanan, 0 başarısız). Danışman karar kaydı ADV-FR-05 altında izlenir. T-ADV-BR01 **Aynı**. Öğrencinin kendi kaydında ve yöneticinin elle kaydında, iki sistem de işlemi yapan kullanıcıyı ve kayıt anını (±5 sn) yazdı. [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |

## 5. Ders tamamlama verisi ve aktarımı

### Eskide

`course_completions` satırı öğrenci, ders, `timeenrolled`, `timestarted`, `timecompleted` (boş olabilir) ve `reaggregate` alanlarını tutar ([`install.xml:203`][m-course-completions]).

### Yolu

Ekip kararıyla tamamlama ADV'de ayrı tabloda tutulur ve Moodle verisi aktarımla taşınır; aktarım boş veritabanına, Moodle kimlikleri korunarak yapılır. Adım ortak aktarım CLI'ına bağlandı (#118, #128). Öğretmen veya yöneticinin tamamlama işaretlemesi (`adv.completion.manage`, #123 ile `CapabilityRules`'ta tanımlı) için [servis altyapısı](../../src/Moodle.Infrastructure/Advising/AdvCompletionManagementService.cs) eklendi. Ders bağlamında yetki kontrolü yapılır. Yazımlar K1 → yaşam döngüsü kilidini alır ve dersin silinme durumunu tekrar okur. MoodleImport kayıtları listelenebilir ve yönetim yazımına kapalıdır. GET/PUT/DELETE uçları tamamlandı. Aktarılmış kayda yazım `409 adv_completion_imported` verir. Hedefin AUTH kaydı doğrulanır; etkin ders kaydı aranmaz. Sürüm alanı yoktur, kilit altında en son geçerli yazım kalır. Commit sonrası uygulama günlüğü işlem türünü, yapanı, işlem zamanını ve hedefi kaydeder. [Ortak sözleşme](../ADV-Ortak-Sozlesmeler-v3.md#ders-tamamlama-yönetimi-adv-1)

### Yenide

`adv_completed_courses` (`StudentUserId, CourseId` benzersiz, `CompletedAt`, `Source`: `MoodleImport` / elle). `CourseCompletionsStep` ([kaynak][n-completions-step]) kimliği korur, kullanıcı ve ders eşlemesi yoksa satırı atlar ve kayıp bilgi raporuna yazar; pozitif `timecompleted` UTC'ye çevrilir, boş/sıfır tamamlanmamış sayılır; `timeenrolled`, `timestarted`, `reaggregate` hedefte karşılıksızdır ve raporlanır. Tekrar koşusu yeni satır eklemez; deneme modu hedefe yazmaz.

### Kanıt

`CourseCompletionsMigrationTests.Runner_imports_using_mapped_references_and_preserves_ids_across_retries` — **Yeni koşu:** geçti. **Tarihsel (06.12.2026, main `428a126`):** CLI ile geçici PostgreSQL veritabanlarında örnek veriyle deneme / ilk aktarım / tekrar koşuları ([deneme][e-dry], [ilk][e-first], [tekrar][e-second]).

- **Gerçek Moodle kurulumuyla koşu (tarihsel, 07.12.2026, main `d734aee`):** izole Moodle 5.3.1 ve ekip örnek verisi senaryosu üzerinde deneme, ilk aktarım ve tekrar koşularının üçü de başarılı. Üçünde de `adv.completed_courses` 0 kaynak, 0 eklenen, 0 güncellenen ([ilk koşu raporu](../../ortam/testler/wbs4-auth-crs-gercek/ilk-report.md), [WBS-4 §1.10](../WBS-4-yeni-islevler-aktarim.md)).
- **Kaynakta tamamlama kaydı yoktu.** Bu koşu yalnız boş kaynak yolunu doğrular. Özgün Moodle volume'ünün 06.12 soğuk kopyasının tablo envanterinde de `m_course_completions` 0 satırdır; o koşularda ADV adımı çalıştırılmadı.
- **Bağımsız sayım yapılmadı.** Canlı Moodle veritabanında bağımsız bir tamamlama sayımı yapılmadı. 07.12 bağımsız sayım betikleri tamamlama tablolarını kapsamaz; 0 değerleri adım raporundan gelir.
- **Dolu veri:** sentetik test verisiyle ve kontrollü yerel Moodle verisiyle (aşağıdaki 10.12.2026 koşusu) doğrulandı. Gerçek üretim verisiyle doğrulanmadı.
- **Kontrollü yerel Moodle verisiyle uçtan uca koşu (10.12.2026, main `7bc541f`):** ekip örnek verisinin izole kopyasında (Moodle 5.3.1 `cfe123f2`, PostgreSQL 17.12) `ogretmen1` web arayüzünden SENG101 ve SENG201'de tamamlama takibini ve "Manual completion by others (Teacher)" ölçütünü açtı; `ogrenci1`, `ogrenci2` (SENG101) ve `ogrenci3` (SENG201) tamamlandı işaretlendi. Moodle'ın `completion_regular_task` görevi `timecompleted` alanını yazdı. Kaynakta bağımsız SQL ile 3 tamamlama doğrulandı. Ortak CLI boş hedefe deneme / ilk / tekrar olarak koşuldu (çıkış 0; `adv.completed_courses` 3/3 eklenecek, 3/3 eklenen, tekrarda 0 eklenen ve 3 atlanan). Hedefte bağımsız SQL ile 3 kayıt, 3'ü `MoodleImport`, eşlemesiz kullanıcı veya ders 0. Kaynak ve hedef sayıları, öğrenci-ders çiftleri, saniye düzeyinde tamamlama zamanları ve Moodle kimlikleri **aynı**; içerik özetleri eşit, kaynak aktarımdan sonra değişmedi. Hata veya uyumsuzluk bulunmadı. **Bu veri kontrollü test verisidir, üretim verisi değildir.** [Kanıt ve sınırlar](../../ortam/testler/adv-tamamlama-aktarim/NOT.md)
- **Aktarım kabulü bekliyor.** U-8 prosedürü onaylandı. PostgreSQL 17.12 üzerindeki izole `moodle_k11` kopyasında salt okunur sorgu 0 yetim tamamlama döndürdü. Kopyada tamamlama kaydı 0 olduğundan dolu veri davranışı bu koşunun kapsamı dışındadır. [Salt okunur kontrol kaydı](../../ortam/testler/wbs4-auth-crs-gercek/ilk-report.md#u-8-salt-okunur-hedef-kontrolü-09122026)

## 6. Kontenjan ve danışman onayı ayarı yönetimi (ADV-BR-04, ADV 1 tarafı)

Ders detayındaki yönetim bağlantıları ilgili API yetkisine bağlıdır. Blazor ayar sayfası sınırsız kontenjanı ve danışman onayı seçeneğini destekler. Sürüm çakışmasında yerel taslak korunur. Güncel değerlerin yüklenmesi bir okuma işlemidir ve yeniden yazım kullanıcının Kaydet seçimini gerektirir.

### Eskide

Moodle'da kayıt ve yetki kontrolleri bağlam ve yetenek üzerinden `has_capability()` ile yapılır ([`accesslib.php:432`][m-has-capability]; WBS-1 ADV-BR-04). T-ADV-E03'te `danisman1`'in `enrol/manual:enrol` yeteneği olmadığı doğrulandı: Moodle'da danışman yetkisi tanımlı değildir (ADV-BUG-03).

### Yolu

K4 ile ADV yetenekleri `CapabilityRules`'a eklendi (İrem, #123). WBS-2 ve sözleşmeler kontenjan yönetimi için yol tanımlamadığından `/advising-settings` yolları önce geçici tasarım kararı olarak eklendi ([WBS-4 §1.11](../WBS-4-yeni-islevler-aktarim.md), #125); ekip 10.12.2026'da yolları mevcut haliyle kabul etti. Ayar yazımı K1 kilidini alır ve dersin varlığını kilit altında yeniden doğrular (silme işi bekleyen ders `404`).

### Yenide

`GET`/`PUT /api/v1/courses/{courseId}/advising-settings` ([AdvEndpoints][n-endpoints], [AdvCourseAdvisingSettingsService][n-settings]) ders bağlamında `adv.capacity.manage` ister (site yöneticisi ve dersin öğretmeni). Kontrol sırası `401` → `403` → `422` → `404` → `409 version_conflict`; bilinmeyen alan `400`.

### Kanıt

| Gereksinim | Test | Kanıt türü ve sonuç |
| --- | --- | --- |
| ADV-BR-04 (ADV 1 tarafı) | T-ADV-E03 (Moodle, tarihsel); `AdvCourseSettingsTests` (7; ör. `Endpoints_require_a_session_and_adv_capacity_manage_in_the_course_context`, `Concurrent_updates_with_the_same_version_have_exactly_one_winner`, `Update_waits_for_a_running_capacity_gate_and_the_next_gate_reads_the_new_limit`) | **Yeni koşu:** geçti. `adv.completion.manage` tamamlama servis altyapısında uygulanır (bkz. §5). Talep ve ön şart yönetiminin durumları kendi kayıtlarında izlenir. T-ADV-BR04 **Kısmen**. Altı elle kayıt denemesinde ders bağlamına göre verilen kararlar eşleşti. Kontenjan ayarında Moodle düzenleme yetkili öğretmene izin verirken yeni sistem `adv.capacity.manage` ile dersin öğretmenine de izin verdi (K4). [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |

## 7. Danışman ataması sorgusu (`IAdvisorAssignmentQuery`; K4)

### Eskide

Moodle'da danışman ataması yoktur (ADV-BUG-03); `danisman1` örnek veride özel oluşturulmuş bir hesaptır ([WBS-1 §4.3.1](../WBS-1-analiz.md)).

### Yolu

Arayüz PLAN için İrem tarafından tanımlandı (PLAN-FR-05); ADV 1 gerçek gerçeklemesini yazdı (#119) ve ADV 2 karar yetkisinde kullanıyor. "Danışmanın öğrencileri" sorgusu ADV 2 için ihtiyaç olarak belirlendi ([WBS-4 §1.9](../WBS-4-yeni-islevler-aktarim.md)). Bu ihtiyaç için arayüze `GetAdviseeIdsAsync(advisorId)` eklendi ve main'e birleşti (#139); arayüz böylece ADV'nin altıncı ortak sözleşmesi oldu. `FindActiveAdvisorIdAsync` davranışı değişmedi. Sözleşme belgesi U-8 kapsamında güncellendi: [ADV ortak sözleşmeleri][contracts] altı ortak arayüz listeler ve tanımı §5.7'de verir. Exception fırlatmama garantisi yalnız geçersiz kimlik (≤ 0) içindir; geçerli kimlikle yapılan çağrıda veritabanı hataları ve iptal çağırana yayılır (§5.0).

### Yenide

- `FindActiveAdvisorIdAsync(studentId)`: öğrencinin etkin danışmanı; yoksa veya kimlik ≤ 0 ise `null`. `adv_advisor_assignments` tablosunda öğrenci başına tek etkin atama kısmi benzersiz indeksle garanti edilir; geçmiş atamalar silinmez.
- `GetAdviseeIdsAsync(advisorId)`: yalnız etkin atamalardaki öğrenci kimlikleri, artan sırada ve tekrarsız; yoksa veya kimlik ≤ 0 ise boş liste; sayfalama yok. `(AdvisorUserId, Active)` indeksini kullanır.
- Gerçek: `AdvAdvisorAssignmentQuery` ([kaynak][n-advisor]); sahte: `FakeAdvisorAssignmentQuery` (danışman 5 → öğrenci 6, 7), yalnız geliştirme sahteleri açıkken.

### Kanıt

`AdvServicesPostgresTests.Advisor_query_returns_only_the_active_assignment` ve `Advisee_query_returns_only_students_of_active_assignments_in_ascending_order` (pasif atama, başka danışmana geçen öğrenci, geçersiz kimlik, iki sorgunun tutarlılığı); `AdvisorAssignmentQueryFakeTests` (birim) — **Yeni koşu:** geçti. Danışman atamasını yöneten servis veya aktarım yoktur; inceleme tabanında atama verisi yalnız testlerde yazılır.

## 8. Ders silindiğinde ADV verisi (U-8)

### Eskide

`delete_course()` ([`moodlelib.php:4470`][m-delete-course]) içeriği `remove_course_contents()` ([`moodlelib.php:4594`][m-remove-contents]) ile temizler. Tamamlama bilgisi notlardan ve kayıtlardan önce silinir ([`moodlelib.php:4617-4619`][m-remove-completion]): `completion_info::clear_criteria()` dersin tamamlama ölçütlerini ve başka derslerde bu dersi "ders tamamlama" ölçütü olarak gösteren kayıtları kaldırır, ardından `course_completions` satırlarını siler ([`completionlib.php:497`][m-clear-criteria], [`completionlib.php:918-922`][m-delete-completions]). Kayıtlar `enrol_course_delete()` ile silinir ([`moodlelib.php:4766`][m-enrol-delete]). Moodle'da kayıt talebi ve onay geçmişi olmadığı için korunacak bir karar geçmişi de yoktur. Ayrıntılı silme akışı: [CRS kaydı §3](CRS.md#3-senkron-ve-arka-planda-ders-silme).

### Yolu

ADV tabloları ayrı `AdvDbContext`'te ve `CourseId`'ye FK'siz olduğu için silinen dersin ADV satırları kendiliğinden temizlenmiyordu (sözleşme U-8). Çözüm, diğer modüllerdeki gibi CRS'nin commit sonrası `course.deleted` olayına bağlanan bir uzantı ve silmeden önce çalışan bir ön kontrol oldu. Kararlar ([sözleşme §6 "U-8 ders yaşam döngüsü kilidi"][contracts]):

- **Karar geçmişi korunur.** Talepler silinmez; olay zamanı `CourseDeletedAt` olarak yazılır. Karar verilmiş talepler (`Approved`, `Rejected`, `AutoApproved`) durumlarını ve karar alanlarını korur.
- **Bekleyen talep kapanır.** `Pending` talepler yeni `CourseDeleted = 5` durumuna geçer; karar veren, karar zamanı ve gerekçe boş kalır.
- **Ön şart olan ders silinemez.** Başka bir dersin ön şartı olan dersin silinmesi `409 course_required_as_prerequisite` ile reddedilir. Moodle başka derslerdeki bağlı ölçütleri sessizce kaldırır; yeni sistem ön şart grafiğini bozmamak için silmeyi engeller (bilinçli fark).
- **Yarış ders başına yaşam döngüsü kilidiyle çözülür** (`pg_advisory_xact_lock(0x55384C43, courseId)`). Silme bu kilidi CRS transaction'ında, ADV yazım yolları ADV transaction'ında K1'den sonra alır ve dersi kilit altında yeniden okur. Böylece silme sırasında yeni talep, ayar yazımı veya otomatik onay silinen derste satır bırakmaz. Önceki "danışman onayı gereken derste Pending satırı ADV kilidi olmadan eklenir" riski bu kuralla kapandı.

Aşama 1–3 (yaşam döngüsü kilidi, CRS silme ön kontrolü, temizlik ve işleme kaydı) Codex ile, aşama 4 (ADV yazım yollarının kilide katılması) Claude Code (Claude Opus 5.5) ile üretildi. Kapsam dışında kalan iki konu aşağıda açık tutuldu.

### Yenide

- **Ön kontrol:** `AdvCourseDeletionGuard` ([kaynak][n-guard]) `ICourseDeletionGuard`'ı uygular. CRS senkron silme, kuyruğa alma ve işçi yolları bu kontrolden geçer; işçi kontrolü tekrarlar ve ön şart çakışmasını kalıcı iş hatası olarak kaydeder.
- **Temizlik:** `AdvCourseDeletedExtension` ([kaynak][n-deleted], `adv.course-deleted.v1`) commit sonrası çalışır. Önce silinen derse ait işaretlenmemiş talep satırlarını `FOR UPDATE` ile kilitler, sonra K1'i beklemeden dener (meşgulse olay sonraki turda yeniden denenir). Talepleri işaretler; dersin ön şart kurallarını, kontenjan satırını ve her iki kaynaktan (`Manual`, `MoodleImport`) gelen tamamlama kayıtlarını siler. Danışman atamaları derse bağlı olmadığı için korunur. Silinen ders beklenmedik şekilde hâlâ başka bir dersin ön şartıysa temizlik durur ve alındı yazılmaz.
- **Tekrar teslim:** İşleme kaydı (`adv_course_deletion_receipts`, olay kimliği birincil anahtar) temizlikle aynı ADV transaction'ında yazılır; aynı olay ikinci kez işlenmez. CRS teslim alındısı ADV commit'inden sonra yazılır.
- **ADV 1 yazım yollarında hata kodu (ekip kararı, 08.12.2026):** var olan `Pending` talebi tamamlayan yarım kalan onay ve K4 kurtarması, ders kilit altında silinmiş ya da silinmekte bulunursa ADV 2 ile aynı `409 adv_course_deleted` (`AdvErrorCodes.CourseDeleted`) verir ve talep değişmez. Başlangıçta bulunamayan ders, yeni talep ve otomatik onay yollarındaki `404` değişmedi ([sözleşme §6][contracts]).
- **Veri bütünlüğü:** `CK_adv_enrolment_requests_course_deleted` kısıtı `CourseDeleted` durumunda `CourseDeletedAt`'in dolu ve gerekçenin boş olmasını, `Pending` talepte `CourseDeletedAt`'in boş olmasını zorlar. `AdvCourseDeletionCleanup` migration'ı eski kararları korur.

### Kanıt

| Konu | Test | Kanıt türü ve sonuç |
| --- | --- | --- |
| Temizlik, geçmişin korunması, Pending → `CourseDeleted`, tekrar teslim | `AdvCourseDeletedExtensionTests` (ör. `Committed_deletion_preserves_history_and_dispatch_replay_is_idempotent`, `Receipt_insert_failure_rolls_back_cleanup_and_delivery_can_be_retried`, `An_unexpected_incoming_prerequisite_blocks_cleanup_without_acknowledgement`, `Cleanup_waits_for_request_row_before_taking_k1`) | **Yeni koşu (U-8 tam paket):** geçti. |
| Ön şart olan dersin silinmesi | `CrsAdvDeletionGuardTests` (ör. `Delete_returns_409_for_a_required_course_without_enqueuing`, `Worker_rechecks_rules_after_enqueuing_and_does_not_retry_a_conflict`) | **Yeni koşu:** geçti. |
| Yaşam döngüsü kilidi ve ADV yazım yolları | `AdvCourseLifecycleLockTests`, `AdvLifecycleWritePathsTests` (ör. `New_request_waits_for_deletion_and_is_not_left_on_a_deleted_course`, `Settings_update_waits_for_deletion_and_rechecks_the_course`, `Half_finished_auto_approval_is_not_completed_for_a_deleted_course`), `AdvAutoApprovalLockOrderTests` | **Yeni koşu:** geçti. |
| Migration | `AdvCourseDeletionMigrationTests.Upgrade_preserves_legacy_decisions_and_requires_a_deletion_marker_for_status_five`; `dotnet ef migrations has-pending-model-changes` (bekleyen model değişikliği yok); son migration'ın hedef modeli model anlık görüntüsüyle aynı | **Yeni koşu:** geçti. |

Moodle'da aynı senaryo koşulmadı; **WBS-5 kapsam dışı** (GRD ve ASG temizliği gibi).

## ADV 2: Danışman onay akışı

ADV-FR-04, ADV-FR-05, ADV-NFR-01; `IAdvisorDecisionService`, onay sayfası. Sorumlu: Fatma Zehra. Kod: #135 (görev 12), #137 (görev 13, sayfa düzeni ve liste güvenliği), görev 15 (`fatma/adv2-tamamlama`: U-8 silinmiş ders kontrolü, altıncı sözleşmeyle liste).

### Eskide

Moodle'da danışman onayı yoktur. `enrol_user()` kaydı doğrudan oluşturur; kayıt satırı (`user_enrolments`) onay/ret durumu, gerekçe ya da onaylayan kişi taşımaz (ADV-BUG-02). "Danışman" rolü veya yeteneği de tanımlı değildir (ADV-BUG-03). Onay süreci sistem dışında (e-posta vb.) yürür. Kaynak satırları ve tablo tanımı [WBS-1 §4.3](../WBS-1-analiz.md) ADV-BUG-02/03 satırlarındadır; bu kayıt için yeniden doğrulanmadı. Moodle'da karşılaştırılacak bir davranış olmadığından bölüm Y sınıfıdır.

### Yolu

- **YZ bağlamı:** [ADV ortak sözleşmeleri][contracts] §5.6 (`IAdvisorDecisionService`) ve §6 (kilit sırası), Sinem'in ADV 1 servisleri (`AdvStudentCapacityGate`, `CrsCourseEnrolmentCommand`), İrem'in `CapabilityRules` (`adv.request.decide`, #123), mevcut CRS deseni (servis Infrastructure'da, uç Api'de, sayfa Web'de `*ApiClient` → `*BrowserHttpHandler` → `adv-api.js`). Kod Claude Code ile üretildi; her görevde plan uygulanmadan önce reviewer ajanına onaylatıldı.
- **Kararlar:**
  - Karar yetkisini ADV verir: öğrencinin etkin danışmanı (ADV ataması, K4) ya da site bağlamında `adv.request.decide` (yalnız site yöneticisi). CRS `course.role.assign`'ı tekrar sormaz (ekip kararı "Onayda yetki").
  - Kilit sırası bütün kararlarda: talep satırı `FOR UPDATE` → K1 kontenjan kilidi → U-8 ders yaşam döngüsü kilidi (ikisi `IStudentCapacityGate` içinde) → CRS ders kilidi (komutun içinde). Bütün iş tek ADV transaction'ındadır; 404/409/422'de geri alınır, talep `Pending` kalır.
  - Onayda kontenjan ve zorunlu ön şart (K7) kilit altında yeniden değerlendirilir; dolu derste `409 adv_course_full`, ön şart artık sağlanmıyorsa `409 adv_prerequisite_no_longer_met`.
  - Danışman onayı istemeyen `Pending` talep yarım kalmış otomatik onaydır; danışman ona karar veremez (`409`). Aksi durumda ADV 1'in K1 → talep sırasıyla deadlock olurdu (görev 12 reviewer bulgusu).
  - **Silinmiş ders (görev 15, ekip kararı):** yaşam döngüsü kilidi alındıktan sonra, onay ve ret dallanmasından önce ders CRS'den yeniden okunur (`AdvCourseLifecycleLock.IsCourseAvailableAsync`). Süren silme kilitte beklenir; silme commit edildiyse `409 adv_course_deleted` döner, talep değişmez ve ADV temizliği onu sonra `CourseDeleted` yapar. Önceden ret dalı dersi okumuyordu ve silinmiş dersin talebini `Rejected` yapabiliyordu. Sözleşme §6 bu durum için 404 öneriyordu; ekip kararı 409'dur (öteki ADV yazım yolları 404 verir).
  - **Liste (görev 13 ve 15):** danışman yalnız etkin danışmanı olduğu öğrencilerin danışman onayı bekleyen taleplerini görür; site yöneticisi parametresiz istekte hepsini görür. Görünürlük karar ucundakiyle aynı sözleşmeden (`IAdvisorAssignmentQuery`) gelir. Görev 13'te öğrenci başına bir sorgu (N+1) bilinçli bırakılmıştı; görev 15'te altıncı ortak sözleşme (`GetAdviseeIdsAsync`, #139) ile öğrenci sayısından bağımsız iki gidiş-dönüşe indi.
- **İnsan düzeltmeleri ve kararları:** ortak dosyalara (`DependencyInjection.cs`, `Program.cs`, `NavMenu.razor`) ve Sinem'in `AdvSkeletonTests.cs` dosyasına dokunma kullanıcı onayıyla yapıldı; 409 kararı ve kilit sırası Sinem'le birlikte alındı. YZ çıktısında elle kod düzeltmesi yapılmadı.

### Yenide

- **Servis:** `AdvAdvisorDecisionService` ([kaynak](../../src/Moodle.Infrastructure/Advising/AdvAdvisorDecisionService.cs)): `ListPendingAsync(advisorUserId?)`, `DecideAsync(requestId, {decision, reason, version})`. Kimlik `ICurrentUser`'dan, zaman `TimeProvider`'dan.
- **Karar kaydı (ADV-FR-05):** `adv_enrolment_requests` satırında `Status` (`Approved`/`Rejected`), `DecidedByUserId`, `DecidedAt` (µs hassasiyeti), `Reason`; ret gerekçesi zorunlu (`422 adv_reason_required`), 1000 karakter üstü `422 adv_reason_too_long`; `Version` eşzamanlılık belirteci (`409 version_conflict`). Onayda CRS kaydının `EnrolledBy` alanı karar verendir. Yeni tablo veya migration yok.
- **Uçlar** ([kaynak](../../src/Moodle.Api/Advising/AdvDecisionEndpoints.cs)): `GET /api/v1/enrollment-requests?status=pending[&advisorUserId=]`, `POST /api/v1/enrollment-requests/{id}/decision`. Oturumsuz `401`, AUTH yer tutucusu `503 auth_not_ready`, başka danışman `403`.
- **Sayfa:** `/advising/requests` ([kaynak](../../src/Moodle.Web/Pages/AdvisorRequests.razor)), `crs-*` tablo düzeni, Durum sütunu, gerekçe alanı (`wwwroot/adv.css`), istek zinciri `AdvApiClient` → `AdvBrowserHttpHandler` → `wwwroot/adv-api.js`.
- **Hata kodları:** `adv_course_deleted` ve `adv_reason_too_long` servis sabitleridir; `AdvErrorCodes` (Sinem) değişmedi.
- **Sahte ile fark:** Liste artık tamamen `IAdvisorAssignmentQuery`'den gelir. Önceki kod gerçek atama tablosuyla join yaptığı için geliştirme sahtesi (`FakeAdvisorAssignmentQuery`) açıkken liste boş dönebiliyordu; şimdi karar ucuyla tutarlıdır.

### Kanıt

| Konu | Test | Kanıt türü ve sonuç |
| --- | --- | --- |
| Liste: yalnız atanmış öğrenciler, site yöneticisi, 401/403/422 | `AdvDecisionPostgresTests.ADV_FR_04_advisor_lists_only_pending_approval_requests_of_assigned_students`, `AdvDecisionEndpointTests.ADV_NFR_01_pending_list_hides_requests_of_another_advisors_students` | **Yeni koşu (görev 15):** geçti, değişmeden. |
| Liste sorgu sayısı (altıncı sözleşme) | `ADV_NFR_01_pending_list_reads_advisees_once_without_per_student_queries` (sayaçlı sarmalayıcı: `GetAdviseeIdsAsync` 1, `FindActiveAdvisorIdAsync` 0 çağrı) | **Yeni koşu (görev 15):** geçti. |
| Onay sırasında ders silme yarışı | `ADV_FR_04_approve_waits_for_course_deletion_and_returns_409_when_it_commits` (commit: `409`, talep `Pending`/sürüm 1, CRS kaydı yok; rollback: `Approved`), `ADV_FR_05_reject_waits_for_course_deletion_and_keeps_the_request_pending`; karar yaşam döngüsü kilidinde beklerken `pg_locks` ile doğrulanır | **Yeni koşu (görev 15):** geçti. |
| Bekleyen silme işi olan ders | `ADV_FR_04_decision_on_a_course_with_a_pending_deletion_job_returns_409` (onay ve ret) | **Yeni koşu (görev 15):** geçti. |
| Karar, gerekçe, kontenjan, K7, kısmi başarısızlık, yetki | `AdvDecisionPostgresTests` (`ADV_FR_04_*`, `ADV_FR_05_*`, `ADV_NFR_01_*`), `AdvDecisionEndpointTests`, `AdvDecisionTests` (birim/bUnit), `tests/web/adv-api.test.mjs` | **Yeni koşu (görev 15 tam paket):** geçti. |

ADV-FR-04, ADV-FR-05 ve ADV-NFR-01 için T-ADV-04, 05 ve 08 geliştirme kanıtları yukarıdadır. #185 hazırlığında site yöneticisinin gerekçeli reddi ve saklanan karar alanları T-ADV-05 için ek kanıt sağlar. Danışman onayı akışı ve yetkisiz karar denemesi için bağımsız uçtan uca kabul kaydı bekliyor. [#185 T-ADV-07 raporu](../../ortam/testler/adv-kabul/2026-12-09-t07/report.md)

## Kapsam sınırları ve açık değerlendirmeler

| Moodle davranışı / konu | Yeni sistem karşılığı / sınır |
| --- | --- |
| Self-enrolment örneği başına kontenjan (`customint3`) | Ders başına tek kontenjan, tüm Student kayıt yollarını kapsar (K2). `customint3` → `MaxActiveStudents` aktarım eşlemesi ekip kararı değil, açık (U-9). |
| Kayıt anahtarı, kohort kısıtı (self-enrolment) | Taşınmadı; ADV'nin kapsamında değil. |
| Ön şart tanımlama (ADV-FR-01) | Servis ve API #168, yönetim arayüzü #175 ile main’de. T-ADV-01 arayüz ve API doğrulamalarıyla geçti. [#183 üçüncü koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md) |
| Öğrenci kayıt talebi API’si ve sayfası | API #158, öğrenci arayüzü #178 ile main’de. T-ADV-02, 03 ve 06 yeni sistemde geçti. Ret ayrıntısı önerileri #184 ile eklendi ve T-ADV-07 #185’te geçti. ADV-FR-06 için Moodle karşılaştırması #186’da tamamlandı. [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) [#183 üçüncü koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md) · [#185 T-ADV-07 raporu](../../ortam/testler/adv-kabul/2026-12-09-t07/report.md) |
| Tamamlanan dersin elle işaretlenmesi | **Yapıldı.** Sözleşme 08.12.2026'da kararlaştırıldı ([WBS-2 §3.3.2][wbs2-adv]). GET/PUT/DELETE uçları ders bağlamında `adv.completion.manage` kullanır. `MoodleImport` kaydı `409 adv_completion_imported` ile korunur. `Version` yok, K1 → yaşam döngüsü kilidiyle son geçerli yazım kalır. Etkin Student kaydı aranmaz. Blazor arayüzü sayısal kullanıcı kimliği ve UTC zamanla Manual kayıtları yönetir, MoodleImport kayıtlarını salt okunur gösterir. |
| K4 `adv.request.create` | `CapabilityRules`'ta kural var (#123). Talep servisi uygulamıyor; `POST` ucu ders bağlamında uyguluyor. Yarım kalan otomatik onay için K4'ü değiştirmeyen dar kurtarma yolu uygulandı ve ekip tarafından onaylandı (08.12.2026). |
| Ders silmede bağlı tamamlama ölçütlerinin kaldırılması (`clear_criteria()`) | Başka bir dersin ön şartı olan ders silinemez (`409 course_required_as_prerequisite`); bilinçli fark (§8). |
| Ders silmede kayıt ve tamamlama verisinin silinmesi | Talepler silinmez, `CourseDeletedAt` ile işaretlenir; Pending → `CourseDeleted`. Ön şart, kontenjan ve tamamlama satırları silinir (§8). |
| Tamamlama aktarımı ile ders silme eşzamanlılığı (U-8) | İrem, Zehra ve Seray’ın onayıyla tamamlama aktarımı üretime geçişten önce, ders silme kapalıyken yapılır. Bu operasyonel prosedür kod tarafından zorlanmaz. PostgreSQL 17.12 üzerindeki izole `moodle_k11` kopyasında salt okunur sorgu 0 yetim tamamlama döndürdü. Kopyada tamamlama kaydı 0 olduğundan dolu veri davranışı bu koşunun kapsamı dışındadır. [Aktarım raporu](../../ortam/testler/wbs4-auth-crs-gercek/ilk-report.md#u-8-salt-okunur-hedef-kontrolü-09122026) |
| ADV 2 ret dalında silinmiş ders kontrolü (U-8) | Görev 15’te ret yolu yaşam döngüsü kilidi altında dersi yeniden doğrular. Silme commit edilirse `409 adv_course_deleted` döner ve talep Pending kalır. Bekleyen silme işi de kararı engeller. [PostgreSQL testleri](../../tests/Moodle.IntegrationTests/AdvDecisionPostgresTests.cs) |
| `modifierid` → `EnrolledBy` | Moodle son değiştireni tutabilir; yeni sistem ilk kaydı yapanı tutar. Sonradan güncellenmiş Moodle kayıtlarında aktarılan değer farklı anlam taşır (aktarım kayıp bilgi raporu). |
| `EnrolledBy/EnrolledAt` yazımı (U-10) | Ekip kararı (10.12.2026). `EnrolledBy` elle kayıtta oturumdaki kullanıcı, danışman onayında kararı veren danışman, otomatik onayda öğrencinin kendisidir; kod uyar. Aktarımda önceki kararlar korunur: `modifierid` 0 → `null`, `modifierid` son düzenleyeni gösterebilir (yukarıdaki satır). `EnrolledAt` üç yolda da `TimeProvider`'dan okunur (#196). Karar üç kayıt senaryosunda uygulandı (§4). |
| `/advising-settings` yolları | Ekip kararıyla mevcut haliyle kabul edildi (10.12.2026, #125). |
| Danışman ataması yönetimi | Atama yazan servis, API veya aktarım yok. |
| Moodle tamamlama verisinin gerçek aktarımı | **Nihai kabul yapılmadı.** 07.12.2026'da gerçek Moodle kurulumuyla (izole, ekip örnek verisi) koşu 0/0/0 ile başarılı oldu; kaynakta tamamlama kaydı yoktu. Özgün volume'ün 06.12 soğuk kopyasında da tablo boş; orada ADV adımı çalıştırılmadı. Canlı veritabanında bağımsız sayım yapılmadı. Dolu veriyle aktarım sentetik test verisiyle ve 10.12.2026'da kontrollü yerel Moodle verisiyle doğrulandı (3 tamamlama öğretmen arayüzünden oluşturuldu; kaynak ve hedef bağımsız SQL ile aynı). Bu üretim verisi değildir ([kanıt](../../ortam/testler/adv-tamamlama-aktarim/NOT.md)). U-8 prosedürü onaylandı (yukarıdaki U-8 satırı). Nihai kabul için kaynak kopyası kararı ve bağımsız mutabakat gerekir (§5). |

## YZ kullanımı ve doğrulanabilir insan katkısı

ADV 1 kodu, testleri ve belgeleri Claude Code (Claude Opus 5.5) ile üretildi; adım adım YZ kayıtları [WBS-4 §1.5–1.14](../WBS-4-yeni-islevler-aktarim.md) bölümündedir. Doğrulanabilir insan kararları: K1–K7 ekip kararları ve K2'nin 06.12.2026 güncellemesi ([sözleşme §8][contracts]); K1 için tek sahipli ADV danışma kilidinin seçimi; fast-forward ve birleştirme adımlarının onayı; kapsamın her adımda daraltılması (ön şart yönetimi, talep API'si, U-8 bekletildi); commit, push ve PR'ların kullanıcı tarafından yapılması (#85, #114, #117, #118, #119, #125, #128, #129, #131). WBS-4'teki kayıtlara göre insan incelemesi bu adımlar için henüz kaydedilmedi. Harcanan süre ölçülmedi.

## WBS-5 karşılaştırma durumu

- **Eski sistem gözlemleri:** T-ADV-E01–E04, Moodle 5.3.1'de PHP CLI ile ([WBS-1 §4.3.10](../WBS-1-analiz.md), İrem, 22.11.2026 onaylı). Bu kayıt için yeniden koşulmadı.
- **Yeni sistem kanıtı:** Bu kayıttaki yeni koşu (59/59 entegrasyon, 51/51 birim, 07.12.2026) ve [WBS-5 §7](../WBS-5-karsilastirmali-test.md) ADV 1 koşusu (57/57, main `12ad697`, 06.12.2026). Hepsi servis/API düzeyindedir.
- **Uçtan uca ADV 1 kabulü:** #183’ün üçüncü koşusunda T-ADV-01, T-ADV-02, T-ADV-03, T-ADV-06 ve gizli ön şart maskelemesi geçti. T-ADV-07 #185’te geçti. [#183 üçüncü koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md) · [#185 T-ADV-07 raporu](../../ortam/testler/adv-kabul/2026-12-09-t07/report.md)
- **Moodle karşılaştırması:** #186’daki beş K senaryosu izole ortamlarda tamamlandı. T-ADV-06 ve T-ADV-BR01 **Aynı**, T-ADV-06-TF **Fark**, T-ADV-BR02 ve T-ADV-BR04 **Kısmen**. Eşzamanlılık ve danışman onay yolu bu karşılaştırmada ölçülmedi. [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md)

## Gereksinim, kaynak, uygulama ve test eşleme tablosu

| Gereksinim | Eski kaynak ve veri | Yeni uygulama ve veri | Test eşlemesi | Doğrulanmış sonuç / açık nokta |
| --- | --- | --- | --- | --- |
| ADV-FR-01 (§1) | Karşılığı yok (ADV-BUG-01) | `AdvPrerequisiteManagementService`, `AdvPrerequisiteEndpoints` | T-ADV-01; `AdvPrerequisiteManagementTests` | T-ADV-01 geçti. Öğretmen ön şartı arayüzden tanımladı. Kural yönetim API listesinde ve öğrenci uygunluk ekranında görüldü. [#183 üçüncü koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md) |
| ADV-FR-02 (§1) | [`condition.php:135`][m-availability], `course_completions` | `AdvPrerequisiteQuery`, `SubmitAsync`, `adv_prerequisite_rules`, `adv_completed_courses` | T-ADV-02; `AdvServicesPostgresTests`; `AdvStudentApiTests`, `AdvStudentUiTests` | T-ADV-02 geçti. Ön şart eksikken gönderim kapalı kaldı, API 422 döndürdü. [#183 üçüncü koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md) |
| ADV-FR-03 (§1) | Karşılığı yok | `SoftWarnings` | T-ADV-03 | T-ADV-03 geçti. Yumuşak ön şart uyarısı görünürken API 201 döndürdü ve kayıt oluştu. [#183 üçüncü koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md) |
| ADV-FR-06 (§2) | [`enrol/self/lib.php:334-339`][m-self-capacity] | `CrsCourseEnrolmentCommand`, `AdvStudentCapacityGate`, `adv_course_capacities` | T-ADV-06, T-ADV-E01; `AdvServicesPostgresTests`, `CrsCourseEnrolmentCommandPostgresTests` | T-ADV-06 geçti. 1/1 kontenjanda gönderim kapalı kaldı, API 409 döndürdü. WBS-1’deki T-ADV-E01 tarihsel kanıttır.  [#183 üçüncü koşu](../../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md) T-ADV-06 **Aynı**. Kontenjan 1 iken ilk kayıt oluştu, ikinci deneme kayıt oluşturmadan reddedildi ve ilk kayıt korundu. T-ADV-06-TF **Fark**. Moodle aynı self-enrolment örneğinin kayıtlarını sayar. Yeni sistem dersin K2 kapsamındaki Student kayıtlarını sayar ve elle kaydı da hesaba katar. [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |
| ADV-BR-01 (§4) | [`enrollib.php:2145-2147`][m-modifier-create], [`2261-2262`][m-modifier-update] | `crs_enrolments.EnrolledBy/EnrolledAt` | `CrsEnrolmentAuditPostgresTests`, `CrsCourseEnrolmentCommandPostgresTests` | ADV 1 tarafı geçti; karar bilgisi ADV 2. T-ADV-BR01 **Aynı**. Öğrencinin kendi kaydında ve yöneticinin elle kaydında, iki sistem de işlemi yapan kullanıcıyı ve kayıt anını (±5 sn) yazdı. [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |
| ADV-BR-02 (§3) | [`install.xml:321`][m-ue-unique] | Bekleyen talep kısmi benzersiz indeksi, CRS benzersiz kaydı | `AdvPostgresTests`, `AdvServicesPostgresTests.K5_*` | Yeni koşu geçti. T-ADV-BR02 **Kısmen**. Aynı yöntemle ikinci deneme iki sistemde de ikinci kayıt oluşturmadı. Moodle aynı derste farklı yöntem örnekleriyle iki satıra izin verdi. Yeni sistem ders başına tek kayıt tutup ikinci yazımı reddetti. [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |
| ADV-BR-03 (§2) | [`enrol/self/lib.php:334-339`][m-self-capacity] | Sınır düşürme, mevcut kayıt korunur | `AdvCourseSettingsTests` | Yeni koşu geçti. T-ADV-06 **Aynı**. Kontenjan 1 iken ilk kayıt oluştu, ikinci deneme kayıt oluşturmadan reddedildi ve ilk kayıt korundu. T-ADV-06-TF **Fark**. Moodle aynı self-enrolment örneğinin kayıtlarını sayar. Yeni sistem dersin K2 kapsamındaki Student kayıtlarını sayar ve elle kaydı da hesaba katar. [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |
| ADV-BR-04 (§6) | [`accesslib.php:432`][m-has-capability] | `adv.capacity.manage`, `adv.prerequisite.manage`, `AdvAuthorization` | T-ADV-E03; `AdvCourseSettingsTests`, `AdvPrerequisiteManagementTests` | Yeni koşu geçti; `adv.prerequisite.manage` ön şart yazımlarında uygulanıyor (08.12.2026); `adv.request.create`/`completion.manage` bu satırda uygulanmıyor. T-ADV-BR04 **Kısmen**. Altı elle kayıt denemesinde ders bağlamına göre verilen kararlar eşleşti. Kontenjan ayarında Moodle düzenleme yetkili öğretmene izin verirken yeni sistem `adv.capacity.manage` ile dersin öğretmenine de izin verdi (K4). [#186 karşılaştırma raporu](../../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |
| K4 danışman ataması (§7) | Karşılığı yok (ADV-BUG-03) | `AdvAdvisorAssignmentQuery`, `adv_advisor_assignments` | `AdvServicesPostgresTests.Advisor_query_*`, `Advisee_query_*` | Yeni koşu geçti. Main'de (#139); sözleşme §5.7. |
| U-8 ders silme (§8) | [`moodlelib.php:4594`][m-remove-contents], [`completionlib.php:497`][m-clear-criteria] | `AdvCourseDeletionGuard`, `AdvCourseDeletedExtension`, `AdvCourseLifecycleLock`, `adv_course_deletion_receipts` | `AdvCourseDeletedExtensionTests`, `CrsAdvDeletionGuardTests`, `AdvLifecycleWritePathsTests` | Yeni koşu (tam paket) geçti. Tamamlama aktarımı ve ADV 2 ret dalı açık. |
| ADV-FR-04, 05, ADV-NFR-01 | — | Danışman karar ve yetki akışı | T-ADV-04, 05, 08 | [ADV 2 geliştirme kanıtı](#adv-2-danışman-onay-akışı) mevcut. Bağımsız uçtan uca kabul bekliyor. |
| ADV-FR-07 (§3) | — | PLAN alternatifleri ve öğrenci talep ayrıntısı (#184) | T-ADV-07 | Gerçek tarayıcı kabulü geçti. [#185 T-ADV-07 raporu](../../ortam/testler/adv-kabul/2026-12-09-t07/report.md) |

**YZ çalışma kaydı (07.12.2026):** Claude Code (Claude Opus 5.5) ile mevcut belgeler (WBS-1 §4.3, ADV ortak sözleşmeleri, WBS-4 §1, WBS-5 §7, izlenebilirlik) ve main `c165da7` üzerindeki ADV kodu derlendi; belgelerdeki iddialar koda karşı denetlendi (ör. `adv.request.create`'in servislerde uygulanmadığı, ADV `course.deleted` uzantısının olmadığı). Moodle satır numaraları WSL'deki `cfe123f2` kaynak ağacında okunarak doğrulandı. Build başarılı; hedefli ADV testleri yukarıdaki "Yeni koşu" sonuçlarıyla çalıştırıldı; tam paket çalıştırılmadı.

**YZ çalışma kaydı (08.12.2026, öğrenci sayfaları):** Claude Code (Claude Opus 5.5) ile Web katmanının mevcut deseni (ADV 2 ekranı, CRS/GRD istemcileri) incelendi; öğrenci istemcisi, taşıması, üç sayfa ve testleri üretildi. Kapsam, giriş noktaları ve ders adı kaynağı Sinem'in kararıdır ([WBS-4 §1.15](../WBS-4-yeni-islevler-aktarim.md)). Main `9685bc3` (#165, #167, #168, #169) ile birleştirildikten ve gizli ön şart maskelemesi eklendikten sonra build, tam birim paketi (874/874), hedefli barındırma testleri (16/16) ve node testleri (45/45) çalıştırıldı; tam entegrasyon paketi çalıştırılmadı. ADV 2 bölümü değiştirilmedi.

**YZ çalışma kaydı (07.12.2026, U-8 güncellemesi):** Claude Code (Claude Opus 5.5) ile §7, §8 ve kapsam sınırları U-8 dalının (`d67e945`) koduna, sözleşme §6'ya ve testlerine göre güncellendi. Moodle silme akışı satırları `cfe123f2` kaynağında doğrulandı. Migration tutarlılığı EF aracıyla denetlendi. Tam paketler U-8 + main `0422394` ağacında çalıştırıldı (yukarıda); birleşim commit'inin ağacı koşulan ağaçla aynı olduğu için yeniden koşulmadı. ADV 2 bölümü değiştirilmedi.

[m-availability]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/availability/condition/completion/classes/condition.php#L135
[m-course-completions]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L203
[m-self-capacity]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/enrol/self/lib.php#L334-L339
[m-enrol-user]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/enrollib.php#L2113
[m-ue-unique]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L321
[m-modifier-create]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/enrollib.php#L2145-L2147
[m-modifier-update]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/enrollib.php#L2261-L2262
[m-has-capability]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/accesslib.php#L432
[n-entities]: ../../src/Moodle.Domain/Advising/AdvisingEntities.cs
[n-contracts]: ../../src/Moodle.Application/Advising/AdvisingContracts.cs
[n-db]: ../../src/Moodle.Infrastructure/Advising/AdvDbContext.cs
[n-lock]: ../../src/Moodle.Infrastructure/Advising/AdvCourseCapacityLock.cs
[n-gate]: ../../src/Moodle.Infrastructure/Advising/AdvStudentCapacityGate.cs
[n-command]: ../../src/Moodle.Infrastructure/Courses/CrsCourseEnrolmentCommand.cs
[n-prereq]: ../../src/Moodle.Infrastructure/Advising/AdvPrerequisiteQuery.cs
[n-capacity]: ../../src/Moodle.Infrastructure/Advising/AdvCapacityQuery.cs
[n-request]: ../../src/Moodle.Infrastructure/Advising/AdvEnrolmentRequestService.cs
[n-settings]: ../../src/Moodle.Infrastructure/Advising/AdvCourseAdvisingSettingsService.cs
[n-advisor]: ../../src/Moodle.Infrastructure/Advising/AdvAdvisorAssignmentQuery.cs
[n-endpoints]: ../../src/Moodle.Api/Advising/AdvEndpoints.cs
[n-completions-step]: ../../src/Moodle.Infrastructure/Migration/Adv/CourseCompletionsStep.cs
[m-delete-course]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/moodlelib.php#L4470
[m-remove-contents]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/moodlelib.php#L4594
[m-remove-completion]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/moodlelib.php#L4617-L4619
[m-enrol-delete]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/moodlelib.php#L4766
[m-clear-criteria]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/completionlib.php#L497
[m-delete-completions]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/completionlib.php#L918-L922
[n-lifecycle]: ../../src/Moodle.Infrastructure/Advising/AdvCourseLifecycleLock.cs
[n-guard]: ../../src/Moodle.Infrastructure/Advising/AdvCourseDeletionGuard.cs
[n-deleted]: ../../src/Moodle.Infrastructure/Advising/AdvCourseDeletedExtension.cs
[contracts]: ../ADV-Ortak-Sozlesmeler-v3.md
[trace]: ../izlenebilirlik.md
[e-dry]: ../../ortam/testler/aktarim/evidence/adv-course-completions/dry/report.md
[e-first]: ../../ortam/testler/aktarim/evidence/adv-course-completions/first/report.md
[e-second]: ../../ortam/testler/aktarim/evidence/adv-course-completions/second/report.md
