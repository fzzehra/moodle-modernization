# GRD dönüşüm kaydı

**Tarih:** 05.12.2026 · **Sorumlu:** Fatma Zehra  
**İnceleme tabanı:** Moodle 5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1` · Yeni sistem main, `cd7fda3b35edf475238e79cbf4132c58bd703d42` (#81).

Kaydın dayandığı belgeler: [WBS-1 §4.5](../WBS-1-analiz.md) (GRD analizi ve kabul ölçütleri), [WBS-2 §3.5](../WBS-2-tasarim.md) (tasarım), [WBS-3 §1.5](../WBS-3-gelistirme.md) (geliştirme ve YZ kaydı), [izlenebilirlik][trace] ve [WBS-5 GRD karşılaştırması][wbs5]. Moodle tablo adları kurulum öneki olmadan yazılmıştır. Moodle satır numaraları WSL'deki Moodle kaynak ağacında `cfe123f2` revizyonunda (`git rev-parse HEAD` ile) doğrulandı.

## Dönüşümün kapsamı

İşlevsel dönüşüm; ödev notunun girilmesi ve not defterine aktarılması, öğrencinin kendi not raporu, öğretmenin ders not defteri, kilitli ve elle değiştirilmiş notların ayırt edilmesi ve öğrenci notlarının başka öğrencilere kapalı tutulmasını kapsar (GRD-FR-01–04, GRD-BR-01–02, GRD-NFR-01; hepsi K sınıfı). Korunan kurallar: puan kalemin alt ve üst sınırı içinde olmalıdır, kilitli veya elle değiştirilmiş nihai not ödevden gelen güncellemeyle ezilmez, gizli not ve kalem öğrenciye açılmaz, not defterinde yalnız notlandırılan roldeki kullanıcılar listelenir. Bilinçli olarak dışarıda bırakılanlar: ders ve kategori toplamlarının hesaplanması, ölçek (scale) ve gelişmiş notlandırma, iş akışı (marking workflow), not defteri gruplama ve ad gösterimi (bkz. "Kapsam sınırları").

Teknolojik dönüşümde Moodle'ın `gradelib` / `grade_item` / `grade_grade` sınıfları, `mod_assign` geri çağırmaları, `accesslib` yetenek denetimi ve PHP rapor sayfaları; C# / .NET 10 modüler monolitte şu katmanlara taşındı:

- **Domain:** `AssignmentGrade`, `GradeCategory`, `GradeItem`, `LearnerGrade` varlıkları ([GradingEntities.cs][n-entities]).
- **Application:** saf kurallar: puan sınırı ve deneme doğrulaması, kilit zamanı ([GradeValidation][n-validation]), gizleme ([GradeVisibility][n-visibility]), imleçli sayfalama ([GradebookPaging][n-paging]), çakışma türleri ([GrdConflictException][n-conflict]).
- **Infrastructure:** iş mantığı ve EF Core/PostgreSQL erişimi ([GrdService][n-service], [GrdDbContext][n-db], `InitialGrd` migration'ı); `course.deleted` temizliği ([GrdCourseDeletedExtension][n-deleted]).
- **Api:** Minimal API uçları ([GrdEndpoints][n-endpoints]), yetenek denetimi ([GrdAuthorization][n-authz]) ve hata çevirisi ([GrdEndpointFilter][n-filter]).
- **Web:** Blazor sayfaları ([GradeEditor][n-editor], [MyGrades][n-mygrades], [Gradebook][n-gradebook], `Grades.razor`) ve `GrdApiClient` → `GrdBrowserHttpHandler` → `wwwroot/grd-api.js` istek zinciri.

Diğer modüllere yalnız `Application/Abstractions` arayüzleriyle bağlanılır: `IAssignmentQuery` (ödev ve ders), `IEnrolmentQuery` (kayıt), `IAssignmentLearnerQuery` (not defterindeki öğrenciler), `ICourseDirectory`, `ICurrentUser`, `IAccessPolicy`. Zaman `TimeProvider`'dan alınır.

### Kanıtların okunması

- **Tarihsel:** Daha önce kaydedilmiş koşu (Moodle karakterizasyonu veya geçmiş yeni sistem koşusu). Tarih ve kaynakla yazılır; bu kayıt için yeniden koşulmuş sayılmaz.
- **Yeni koşu:** Bu kayıt hazırlanırken çalıştırılan koşu. Bu kayıt için **test çalıştırılmadı**; aşağıda "Yeni koşu" türünde kanıt yoktur.
- **Kaynak testi:** Testin depoda bulunması. Başarılı koşu kanıtı sayılmaz.
- **WBS-5:** Eski ve yeni sistemde aynı senaryoyla yapılan karşılaştırma ([WBS-5 GRD][wbs5], 03.12.2026). Yapılmadıysa "Bekliyor" yazılır.

## 1. Ödev notunun girilmesi ve not defterine aktarılması (GRD-FR-01, GRD-BR-01)

### Eskide

Öğretmen ödev değerlendirme formundan puanı kaydeder; `assign::save_grade()` önce not yetkisini denetler ([`mod/assign/locallib.php:10245`][m-save-grade]). Kayıt akışında `grading_disabled()` ve `grading_locked()` sonucu alınır; puan değeri kilitliyse değiştirilmez ([`locallib.php:10025-10032`][m-value-locked]). `grading_disabled()`, not defterindeki notun **kilitli veya elle değiştirilmiş** olmasını değerlendirmeyi kapatma nedeni sayar ([`locallib.php:8846-8848`][m-grading-disabled]). Puan `assign_grades` satırına ödev, öğrenci, değerlendirici ve deneme numarasıyla yazılır ([`mod/assign/db/install.xml:83`][m-assign-grades]). Ardından `assign_update_grades()` ve `assign_grade_item_update()` ([`mod/assign/lib.php:1011`][m-item-update], [`lib.php:1118`][m-update-grades]) `grade_update()` üzerinden ([`lib/gradelib.php:64`][m-grade-update]) not defterine aktarır. `grade_item::update_raw_grade()` kilitli notu hiç güncellemez ([`lib/grade/grade_item.php:2051-2053`][m-raw-locked]). Defterde kalem `grade_items`, kalem–kullanıcı notu `grade_grades` satırındadır; `(itemid, userid)` benzersizdir ([`lib/db/install.xml:2020`][m-grade-items], [`install.xml:2069`][m-grade-grades]).

### Yolu

YZ'ye WBS-1 §4.5, WBS-2 §2 ve §3.5, CRS kodu (desen olarak) ve `Application/Abstractions` arayüzleri verildi; Claude Code (Claude Opus 5.5) beş adımda veri modelini, puan okuma/yazmayı, raporları ve sayfaları üretti ([WBS-3 §1.5](../WBS-3-gelistirme.md), PR #23). İnsan incelemesinde kabul edilen kararlar:

- Kilitli veya elle değiştirilmiş nota puan yazma `409` ile reddedilir. Moodle'da form bu durumda puanı sessizce değiştirmez; yeni API durumu açıkça bildirir.
- Daha yeni denemesi olan öğrencide eski denemenin puanı defteri ezmez (Moodle'daki gibi).
- Değerlendirici kimliği istek gövdesinden değil oturumdan (`ICurrentUser`) alınır; gövdedeki bilinmeyen alanlar reddedilir.
- Eşzamanlı yazmaya karşı `Version` eşzamanlılık belirteci eklendi (Moodle'da yok, yeni kural).

Koda elle düzeltme gerekmedi ([WBS-3 §1.5](../WBS-3-gelistirme.md)).

### Yenide

`GET`/`PUT /api/v1/assignments/{assignmentId}/learners/{learnerId}/attempts/{attempt}/grade` uçları ([GrdEndpoints][n-endpoints]) ödevin ders bağlamında `grade.edit` ister. `GrdService.SaveAssignmentGradeAsync` ([GrdService][n-service]) sırasıyla denemeyi ve puanı doğrular, sürümü karşılaştırır (`409 version_conflict`), kalem veya öğrenci notu kilitliyse (`GradeValidation.IsLocked`, `LockAt` sunucu saatine göre) ya da elle değiştirilmişse `409` döndürür, puanı `grd_assignment_grades` tablosuna yazar ve deneme en son deneme ise `grd_grades` içindeki ham ve nihai puanı günceller. Ödevin `grd_items` kalemi 0–100 sınırıyla ödev oluşturulurken ASG ile aynı transaction'da açılır (`IGradeItemProvisioner`, #149); var olan ödevler için `GrdItemBackfill` (aktarım adımı `grd.item_backfill`) vardır. İlk puan kaydındaki oluşturma yedek olarak durur. Tablolar ve kısıtlar ([GrdDbContext][n-db]): `grd_assignment_grades (AssignmentId, LearnerId, Attempt)` benzersiz, `grd_items.AssignmentId` benzersiz ve `MinScore <= MaxScore` CHECK kısıtı, `grd_grades (ItemId, LearnerId)` benzersiz. Arayüz: `/assignments/{AssignmentId}/learners/{LearnerId}/grade` ([GradeEditor.razor][n-editor]); not defterinden gelinince `?courseId=` ile not defterine dönüş bağlantısı gösterilir (yalnız gezinme; yetki ödevden sunucuda belirlenir).

Puan kaydı, ortak olay sözleşmesindeki ([NTF sözleşmesi §4](../NTF-Ortak-Olay-Sozlesmesi.md)) `AssignmentGraded` olayını yayınlıyor. Kural saf `GradeChangeRule` sınıfındadır: denemenin ilk puanı `FirstGrade`, değişen ya da kaldırılan puan `GradeUpdated`, puan aynıyken yazılan veya değişen geri bildirim `FeedbackOnly`. Değişiklik yoksa, yalnız geri bildirim silindiyse, kalem ya da öğrenci notu gizliyse veya eski bir deneme düzeltildiyse olay yayınlanmaz; gizlilik sonradan kalkınca geriye dönük olay üretilmez. Olay notla aynı transaction'da `domain_events` tablosuna yazılır (yazılamazsa not da geri alınır; `GRD_CONNECTION_STRING` olay veritabanından farklıysa olay üreten kayıt `503 event_transaction_unavailable` döner) ve yalnız ders, ödev, öğrenci, değişiklik türü ve işlemi yapan kimliklerini taşır. Bildirimi üretecek NTF modülü bu değişikliğin kapsamında değildir.

### Kanıt

| Gereksinim | Test | Kanıt türü ve sonuç |
| --- | --- | --- |
| GRD-FR-01 | T-GRD-01; `GrdGradeEndpointTests.GRD_FR_01_*` (ör. `GRD_FR_01_GRD_BR_01_valid_score_is_saved_for_learner_and_attempt_and_transferred_to_gradebook`, `GRD_FR_01_attempts_are_stored_separately_and_gradebook_follows_the_latest_attempt`), `GrdApiTests`, `GrdBlazorTests.GRD_FR_01_*`, `GrdWebClientTests`, `GrdPostgresTests` | **Tarihsel (Moodle):** Geçti; 100 puan değerlendirici ekranında ve öğrenci raporunda, deneme 0 eşleşmesi SQL ile doğrulandı ([WBS-1 §4.5](../WBS-1-analiz.md), [deneme kaydı][e-attempt]). **Tarihsel (yeni, 03.12.2026):** `GrdGradeEndpointTests \| GrdReportEndpointTests` 69/69; izole Docker'da 100 aynı denemede kaydolup rapora aktarıldı ([WBS-5 GRD][wbs5]). **WBS-5:** uyumlu. |
| GRD-FR-01 (not olayı) | `GrdGradeChangeRuleTests`, `GrdGradedEventTests` (gerçek PostgreSQL) | Geliştirme testi: olayın yayınlanma ve yayınlanmama koşulları ile geri alma geçti. Moodle ile karşılaştırmalı koşu yapılmadı. |
| GRD-BR-01 | T-GRD-01; `GrdGradeEndpointTests.GRD_BR_01_protected_gradebook_value_rejects_teacher_write_with_409_and_nothing_changes`, `GRD_BR_01_unprotected_gradebook_value_follows_score_updates`, `GRD_BR_01_future_lock_time_does_not_block_writes_yet`; `GrdValidationTests.GRD_BR_01_lock_flag_and_lock_time_are_evaluated_against_server_time` | **Tarihsel (Moodle):** kilitli 85 ve elle değiştirilmiş 72 korundu, korumasız 90 → 88 ([koruma kaydı][e-protection]). **Tarihsel (yeni, 03.12.2026):** izole veritabanında 85, 72, 88 doğrulandı; korunan yazma 409. **WBS-5:** nihai değer uyumlu; fark: yeni API korunan yazmayı çatışma olarak reddeder. |

## 2. Öğrencinin kendi not raporu (GRD-FR-02, GRD-NFR-01)

### Eskide

Kullanıcı raporu ders bağlamında `gradereport/user:view` ister; başka kullanıcının raporu için `moodle/grade:viewall` gerekir, öğrenci yalnız kendi notunu `moodle/grade:view` ve dersin `showgrades` ayarıyla görür, aksi hâlde erişim reddedilir ([`grade/report/user/index.php:52-73`][m-user-report]). Gizli not ve kalem `grade_grade::is_hidden()` ile belirlenir ([`lib/grade/grade_grade.php:626`][m-is-hidden]); `hidden` alanı kalıcı gizleme ya da "şu zamana kadar gizli" değeri taşır. Geri bildirim sütunu `grade_grades.feedback` değerini puan şartı olmadan gösterir; not ya da kalem gizliyse ve kullanıcı gizli notu göremiyorsa hücre boştur ([`grade/report/user/classes/report/user.php:879-902`][m-user-feedback]). Deftere yalnız en son denemenin puanı ve geri bildirimi aktarılır (`assign::update_grade()`, `mod/assign/locallib.php`).

### Yolu

Öğrenci kimliği hiçbir parametreden alınmaz; "başka öğrenciyi seçme" isteği kaynağa ulaşmadan reddedilir. Gizli kalem listeden çıkarılır, gizli notun puanı boş döner (Moodle'da satır görünümü rapor ayarına bağlıdır; yeni sistem tek davranış seçti). `HiddenUntil` sunucu saatine (`TimeProvider`) göre değerlendirilir. Ders ve kategori toplamları 1. sürümde listelenmez (PR #23). Geri bildirim (25.12.2026): defterdeki puanla aynı denemeden, yani öğrencinin en son değerlendirilmiş denemesinden okunur; gizli notta sorguya hiç girmez. Düz metin olarak gösterilir (HTML işlenmez). Migration eklenmedi. Aktarım aracı geri bildirimi taşımaz (`AsgMigrationProjection` `Feedback` alanını boş yazar), bu yüzden eski sistemden HTML etiketli metin gelmez.

### Yenide

`GET /api/v1/courses/{courseId}/my-grades` `grade.view` ister; sorguda veya gövdede öğrenci seçimi `400` ile reddedilir ve not verisi dönmez ([GrdEndpoints][n-endpoints]). `GrdService.GetMyGradesAsync` öğrenciyi `ICurrentUser`'dan alır, yalnız doğrudan notlanan kalemleri (`ReportableItemsAsync`) ve `GradeVisibility.IsHidden` ile görünür olanları döndürür ([GrdService][n-service], [GradeVisibility][n-visibility]). Arayüz: `/grades` (`src/Moodle.Web/Pages/Grades.razor`) görüntülenebilir dersleri CRS'nin mevcut `GET /api/v1/courses` ucundan (`CrsApiClient`) listeler ve her ders için Notlarım / Not defteri bağlantısı verir; ders kimliğiyle açma alanı da durur. `/courses/{CourseId}/my-grades` ([MyGrades.razor][n-mygrades]) başlıkta ders adını `src/Moodle.Web/Grd/GrdCourseHeading.razor` ile (`GET /api/v1/courses/{id}`, ders başına bir kez, alınamazsa "Ders #id") gösterir; `grd-api.js` bu istekte öğrenci parametresi göndermez. Yanıt satırındaki `feedback` alanı tabloda "Feedback" sütununda satır sonları korunarak gösterilir. 8 KB üstü GRD yanıtları tarayıcıdan sunucuya akış (`IJSStreamReference`) olarak taşınır; aksi hâlde Blazor Server'ın 32 KB mesaj sınırı uzun geri bildirimde devreyi koparıyordu.

### Kanıt

| Gereksinim | Test | Kanıt türü ve sonuç |
| --- | --- | --- |
| GRD-FR-02 | T-GRD-02; `GrdReportEndpointTests.GRD_FR_02_*` (ör. `GRD_FR_02_hidden_items_are_omitted_and_hidden_grades_return_empty_scores`, `GRD_FR_02_hidden_until_uses_server_time`), `GrdReportRulesTests.GRD_FR_02_*`, `GrdBlazorTests.GRD_FR_02_*` | **Tarihsel (Moodle):** öğrenci 85'i gördü; gizli not Behat paketi 4/4 ([izin günlüğü][e-permissions], [gizli notlar][e-hidden]). **Tarihsel (yeni, 03.12.2026):** izole HTTP'de 85 görünür, gizli puan boş, gizli kalem listede yok. **WBS-5:** uyumlu; fark: Moodle'da gizli satır görünümü ayara bağlı, yeni sistem gizli kalemi hep çıkarır. |
| GRD-FR-02 (geri bildirim) | `GrdReportEndpointTests.GRD_FR_02_feedback_*`, `GrdBlazorTests.GRD_FR_02_my_grades_shows_feedback_as_text_and_marks_missing_feedback` | Geliştirme testi (25.12.2026): son deneme, puansız geri bildirim, gizli not/kalemde metnin yanıtta olmaması, başka öğrenciye kapalılık ve düz metin gösterimi geçti. Moodle ile karşılaştırmalı koşu yapılmadı. |
| GRD-NFR-01 | T-GRD-05; `GrdReportEndpointTests.GRD_NFR_01_selecting_another_learner_in_the_query_returns_400_without_grade_data`, `..._in_the_body_...`, `GRD_NFR_01_student_cannot_open_the_course_gradebook`, `GRD_NFR_01_reports_require_their_capability`; `GrdWebClientTests.GRD_NFR_01_my_grades_never_sends_a_learner_or_query` | **Tarihsel (Moodle):** hata ayıklama kapalıyken 404, not tablosu yok ([izin günlüğü][e-permissions]). **Tarihsel (yeni, 03.12.2026):** `my-grades?learnerId=7` → 400, yanıtta not verisi yok. **WBS-5:** koruma uyumlu; fark: HTTP kodu ürün sözleşmesine göre farklı (404 → 400/403). |

## 3. Öğretmenin not defteri (GRD-FR-03)

### Eskide

Notlandırıcı raporu `gradereport/grader:view` ve `moodle/grade:viewall` ister ([`grade/report/grader/index.php:82-83`][m-grader]). Satırlar `grade_report_grader::load_users()` içinde yalnız **notlandırılan rollerdeki** (`$CFG->gradebookroles`, varsayılan öğrenci) kullanıcılarla sınırlanır ([`grade/report/grader/lib.php:416-417`][m-gradebookroles]); öğretmen ve asistan öğrenci satırı olarak görünmez. Hücrelerdeki kilit ve elle değiştirme durumu `grade_grade::is_locked()` ve `is_overridden()` ile okunur ([`grade_grade.php:331`][m-is-locked], [`grade_grade.php:345`][m-is-overridden]). Şema: `grade_categories` ([`install.xml:1997`][m-grade-categories]), `grade_items`, `grade_grades`.

### Yolu

İlk uygulama (#23) öğrencileri `IEnrolmentQuery.ListEnrolledUserIdsAsync` ile, yani rol filtresi olmadan alıyordu. WBS-3 testleri bunu yakalamadı: `GrdApiFixture` kayıt sorgusunu test ikiziyle değiştirip öğrenci kimliklerini hazır veriyordu. WBS-5 T-GRD-03 koşusu not defterinin etkin öğretmen ve asistan kayıtlarını da döndürdüğünü gösterdi (12 satır). #67 ile not defteri `IAssignmentLearnerQuery.ListRequiredLearnerIdsAsync` sorgusuna geçirildi; CRS bu sorguda `Role == "Student"` koşulunu sayfalama öncesi uygular. Genel kayıt sorgusunun sözleşmesi değiştirilmedi. Düzeltme gerçek CRS ile çalışan bir regresyon testiyle kanıtlandı ([kök neden ve düzeltme kaydı][wbs5-t03]). Not defteri ve puan ekranı öğrenciyi adıyla gösterir (AUTH ad soyad; yoksa kullanıcı adı; ad alınamazsa "Student #id"). Adlar `IUserNameQuery` ile sayfa başına tek sorguda okunur; gerçeklemesi (`Infrastructure/Grading/GrdUserNameQuery.cs`) AUTH'un kullanıcı tablosunu GRD tarafında salt okur, AUTH verisine yazmaz. Yetki kuralları değişmedi.

### Yenide

`GET /api/v1/courses/{courseId}/gradebook?cursor=&limit=` ders bağlamında `grade.viewall` ister; `groupId` yok sayılır ([GrdEndpoints][n-endpoints]). `GrdService.GetGradebookAsync` öğrencileri `IAssignmentLearnerQuery` ile alır, `GradebookPaging` ile imleçli sayfalar (varsayılan 50, 1–200; imleç önceki sayfanın son öğrenci kimliği) ve her hücre için puanı, gizli, kilitli ve elle değiştirilmiş bayraklarını döndürür ([GrdService][n-service], [GradebookPaging][n-paging]). Arayüz: `/courses/{CourseId}/gradebook` ([Gradebook.razor][n-gradebook]); başlıkta ders adı (`GrdCourseHeading.razor`), hücreden not düzenleme sayfasına `courseId` ile bağlantı verilir. Ders seçimi `/grades` ([Grades.razor](../../src/Moodle.Web/Pages/Grades.razor)).

### Kanıt

| Gereksinim | Test | Kanıt türü ve sonuç |
| --- | --- | --- |
| GRD-FR-03 | T-GRD-03; `GrdRealCrsGradebookTests.T_GRD_03_gradebook_pages_only_active_students_from_real_crs`, `GrdReportEndpointTests.GRD_FR_03_*` (ör. `GRD_FR_03_teacher_sees_enrolled_learners_and_course_items_with_protection_flags`, `GRD_FR_03_gradebook_is_paged_by_cursor_and_limit_and_group_is_ignored`), `GrdReportRulesTests.GRD_FR_03_*`, `GrdBlazorTests.GRD_FR_03_*` | **Tarihsel (Moodle):** ödev kalemi ve izinli öğrenci satırı görüldü; öğretmen/asistan satırının yokluğu ayrıca kanıtlanmadı ([izin günlüğü][e-permissions]). **Tarihsel (yeni):** WBS-5 ilk koşu **Kaldı** (öğretmen ve asistan listelendi); #67 sonrası 03.12.2026: entegrasyon 80/80, birim/bileşen 79/79, izole .NET'te yalnız 10 öğrenci ve `limit=4` ile doğru sayfa/imleçler ([düzeltme kaydı][wbs5-t03]). **WBS-5:** yeni sistem tarafı geçti. **Yeni koşu (05.12.2026, ortak çatı, iki sistem):** öğrenci kapsamı uyumlu; Moodle grader raporunda ve yeni not defterinde yalnızca 10 öğrenci satırı var, öğretmen ve asistan yok. **Fark (kalem):** Moodle Ödev 1 kalemini gösterdi; yeni sistemde kalem ilk puan kaydında oluştuğu için puanlanmamış ödevin kalemi not defterinde yoktu ([T-GRD-03 kanıtı][e-t03-yeni], [WBS-5 §5.3][wbs5-53]). **Yeni koşu (08.12.2026, `61618ec`): Aynı.** #149 düzeltmesinden sonra iki sistemde de Ödev 1 kalemi ve yalnızca 10 öğrenci satırı göründü. Yeni sistem verisi Moodle'dan aktarım yolunu taklit etmek için `grd.item_backfill` adımından geçirildi (`grd_items` 0 → 4); API ile oluşturulan ödevde kalemin açıldığı Sinem'in entegrasyon testleriyle gösteriliyor ([kanıt][e-t03-backfill]). Fark (kalem) kapandı. |

## 4. Kilitli ve elle değiştirilmiş notların ayırt edilmesi (GRD-FR-04)

### Eskide

Moodle notlandırıcı raporu kilitli hücrede kilit, elle değiştirilmiş hücrede kalem simgesi gösterir; iki durum aynı hücrede birlikte bulunabilir. Durum bilgisi `grade_grade::is_locked()` ve `is_overridden()`'den gelir ([`grade_grade.php:331`][m-is-locked], [`grade_grade.php:345`][m-is-overridden]). WBS-5 tarayıcı kontrolüne göre elle değiştirilmiş hücrenin erişilebilir adı yalnız "Overridden"dır; puan ve birleşik hücredeki kilit bilgisi hücre adında okunmaz ([T-GRD-06][wbs5-t06]).

### Yolu

Gereksinim anket bulgusuna (WBS-1 §3.4 Tema 6, 2/2 öğretmen) dayanarak WBS-4–7 iş dağılımında GRD-FR-04 olarak WBS-5 kabul kapsamına alındı; kabul ölçütleri [WBS-1 §4.5.9](../WBS-1-analiz.md) bölümündedir. Görsel özellik #23'te zaten vardı; yeni kod yazılmadı, kabul ölçütleri ve T-GRD-06 karşılaştırması eklendi. GRD-FR-04'ün WBS-4 bölümü Sinem'e aittir ([WBS-4 §7](../WBS-4-yeni-islevler-aktarim.md)).

### Yenide

`GetGradebookAsync` kilit (etkin `LockAt` dahil) ve elle değiştirme durumunu ayrı API bayrakları olarak verir. `GrdFlags.razor` ([GrdFlags][n-flags]) hücrede renk dışı simge, başlık ve ekran okuyucu metni üretir; birleşik hücrenin erişilebilir adı iki durumu birlikte içerir. Öğrenci not defterine `403` alır.

### Kanıt

| Gereksinim | Test | Kanıt türü ve sonuç |
| --- | --- | --- |
| GRD-FR-04 | T-GRD-06; `GrdBlazorTests.GRD_FR_03_gradebook_shows_learners_items_flags_and_editor_links`, `GrdReportEndpointTests` (API bayrakları ve öğrenci reddi) | **Tarihsel (Moodle, 03.12.2026):** izole kopyada headless Chrome ile DOM, erişilebilirlik ağacı ve ekran görüntüsü; dört durum simgeyle ayrılıyor, öğrenci reddedildi ([tarayıcı kaydı][e-mdl06]). İnsan gözüyle yapılmış manuel kontrol değildir. **Tarihsel (yeni, 03.12.2026):** `GrdBlazorTests` 35/35; Chrome'da manuel kabul (Sinem'in bildirdiği). **WBS-5:** eski–yeni kabulü başarılı. WBS-4 §7 YZ kaydı **Bekliyor** (Sinem). |

## 5. Puan sınırı (GRD-BR-02)

### Eskide

`mod_assign_grade_form::validation()` sayısal puanı denetler: geçersiz sayı, kalemin üst sınırının üstü ve sıfırın altı hata verir ([`mod/assign/gradeform.php:76-102`][m-gradeform], üst ve alt sınır [`gradeform.php:86-93`][m-gradeform-bounds]). Kalem sınırları `grade_items.grademin` / `grademax` alanlarındadır ([`install.xml:2020`][m-grade-items]). Boş puan "notlandırılmamış" anlamındadır; 0 geçerli puandır.

### Yolu

Sınırlar dahil (0 ve 100 kabul) korundu. Yeni kurallar: beşten fazla ondalık basamak yuvarlanmaz, reddedilir; ters sınırlı kalem veritabanı CHECK kısıtıyla da engellenir. Geçersiz puanda önceki değer korunur ve ilk kayıt geçersizse hiçbir şey oluşturulmaz.

### Yenide

`GradeValidation` ([GradeValidation][n-validation]) puanı kalemin `MinScore`–`MaxScore` aralığına göre denetler; hata `422` olarak döner ve `GradeEditor` formda alan hatası gösterir. `grd_items` tablosunda `MinScore <= MaxScore` CHECK kısıtı vardır ([GrdDbContext][n-db]).

### Kanıt

| Gereksinim | Test | Kanıt türü ve sonuç |
| --- | --- | --- |
| GRD-BR-02 | T-GRD-04; `GrdValidationTests.GRD_BR_02_*`, `GrdGradeEndpointTests.GRD_BR_02_out_of_range_score_returns_422_and_keeps_the_previous_score`, `GRD_BR_02_inclusive_bounds_are_accepted`, `GrdPostgresTests.Check_constraint_requires_min_score_not_above_max_score`, `GrdBlazorTests.GRD_BR_02_*` | **Tarihsel (Moodle):** 1/1 senaryo, 33/33 adım; 0 ve 100 kaydedildi, −1 ve 101 reddedildi ([puan sınırı günlüğü][e-grading]). **Tarihsel (yeni, 03.12.2026):** `GrdBlazorTests \| GrdValidationTests` 52/52; izole HTTP'de 0/100 → 200, −1/101 → 422, okunan değerler 0 ve 100. **WBS-5:** uyumlu; fark: Moodle form hatası, yeni API 422. |

## 6. Ders silindiğinde GRD verisinin temizlenmesi (CRS-FR-05 ile bağlantılı)

### Eskide

Moodle ders silmede `remove_course_contents()` ile not defteri verisini de temizler (ayrıntı: [CRS kaydı §3](CRS.md#3-senkron-ve-arka-planda-ders-silme)).

### Yolu ve Yenide

Modüller arası FK kurulmadığından temizlik olayla yapılır: CRS'nin `course.deleted` olayı commit sonrasında `GrdCourseDeletedExtension`'a (`grd.course-deleted.v1`) iletilir; uzantı dersin ödev notlarını, not kalemlerini ve kategorilerini siler ([GrdCourseDeletedExtension][n-deleted], #50–52).

### Kanıt

`AsgCourseDeletionTests` (ASG ve GRD temizliği) — **Kaynak testi**; ayrıntılı koşu sonuçları CRS-FR-05 satırındadır ([izlenebilirlik][trace]). Ayrı bir GRD gereksinim kimliği yoktur. **WBS-5:** kapsam dışı.

## Kapsam sınırları ve açık değerlendirmeler

| Moodle davranışı | Yeni sistem karşılığı / sınır |
| --- | --- |
| Ders ve kategori toplamları (`grade_categories` toplama yöntemleri) | Tablo ve `Aggregation` alanı var, toplam hesaplanmaz ve raporlarda listelenmez; toplam politikası tanımlanınca eklenecek (WBS-3 §1.5). |
| Ölçek (scale) ve gelişmiş notlandırma (rubrik, işaretleme kılavuzu) | Yalnız sayısal puan. |
| Değerlendirme iş akışı (`markingworkflow`) ve not tahsisi | Taşınmadı; `grading_disabled()`'ın iş akışı dalı karşılıksız. |
| Not defterinde grup filtresi | `groupId` yok sayılır. |
| `gradebookroles` site ayarı | Sabit kural: yalnız `Student` rolü (CRS `ListRequiredLearnerIdsAsync`). |
| Korunan nota yazma | Moodle sessizce değiştirmez; yeni API `409` döndürür. |
| Gizli satırın rapordaki görünümü | Moodle'da rapor ayarına bağlı; yeni sistem gizli kalemi çıkarır, gizli puanı boş döndürür. |
| Moodle not verisinin aktarımı | WBS-4 veri aktarımı 2 (Aslı Ceren) kapsamında; henüz yapılmadı. |

## YZ kullanımı ve doğrulanabilir insan katkısı

GRD kodu Claude Code (Claude Opus 5.5, düşünme seviyesi Medium) ile beş adımda üretildi; adım promptları ve çıktı incelemesi için claude.ai sohbet asistanı kullanıldı. Harcanan süre WBS-3 §1.5'te yaklaşık 1,1 saat (18.11.2026, 20:30–21:52) olarak kayıtlıdır; bu süre YZ çalışmasıyla insanın prompt hazırlama ve okuma süresini birlikte içerir. İnsan katkısı: her adımın raporunun belgeyle karşılaştırılması ve belgeden sapmaların (409, deneme kuralı, toplamların ertelenmesi, kimlikle gösterim) tek tek kabulü; koda elle düzeltme gerekmedi ([WBS-3 §1.5](../WBS-3-gelistirme.md), PR #23). T-GRD-03 düzeltmesi (#67) WBS-5 bulgusuna dayanır; bu düzeltmenin YZ süresi bu kayıtta ölçülmedi. GRD-FR-04 YZ kaydı WBS-4 §7'de **Bekliyor** (Sinem).

## WBS-5 karşılaştırma durumu

- **Eski sistem gözlemleri:** T-GRD-01–05 tarihsel Moodle koşuları ([WBS-1 §4.5](../WBS-1-analiz.md), [ASG ve GRD test paketi](../../ortam/testler/asg-grd/README.md)); T-GRD-06 03.12.2026'da izole Moodle kopyasında headless Chrome ile.
- **Yeni sistem kanıtı:** 03.12.2026 koşuları: `GrdBlazorTests | GrdValidationTests` 52/52, `GrdGradeEndpointTests | GrdReportEndpointTests` 69/69; #67 sonrası entegrasyon 80/80, birim/bileşen 79/79; izole Docker HTTP gözlemleri. Bu kayıt için yeni koşu yapılmadı; izlenebilirlikteki "Geçti (geliştirme testi)" sonuçlarının (FR-01, FR-02, BR-01, BR-02, NFR-01) koşu tarihi kayıtlı değil.
- **WBS-5:** T-GRD-01, 02, 04, 05 sonuçta uyumlu (farklar yukarıda); T-GRD-06 eski–yeni kabulü başarılı; T-GRD-03 öğrenci kapsamı yeni sistemde düzeltildi ve 05.12.2026 ortak çatı koşusunda Moodle ile uyumlu çıktı; aynı koşuda puanlanmamış ödevin kalemi için **Fark (kalem)** bulundu ([WBS-5 §5.3][wbs5-53]). #149 düzeltmesinden sonra 08.12.2026 yeni koşusu **Aynı** ([kanıt][e-t03-backfill]).

## Gereksinim, kaynak, uygulama ve test eşleme tablosu

| Gereksinim | Eski kaynak ve veri | Yeni uygulama ve veri | Test eşlemesi | Doğrulanmış sonuç / açık nokta |
| --- | --- | --- | --- | --- |
| GRD-FR-01 (§1) | [`locallib.php:10245`][m-save-grade], `assign_grades` | `SaveAssignmentGradeAsync`, `PUT …/grade`, `grd_assignment_grades` | T-GRD-01; `GrdGradeEndpointTests.GRD_FR_01_*` | Tarihsel: Moodle Geçti; yeni 69/69 (03.12.2026). WBS-5 uyumlu. |
| GRD-BR-01 (§1) | [`lib.php:1011`][m-item-update], [`lib.php:1118`][m-update-grades], [`gradelib.php:64`][m-grade-update], [`locallib.php:10025-10032`][m-value-locked], `grade_grades` | `SaveAssignmentGradeAsync` (aktarım, 409), `grd_grades` | T-GRD-01; `GrdGradeEndpointTests.GRD_BR_01_*` | Tarihsel: iki sistemde 85/72 korundu, 90→88. WBS-5 uyumlu (409 farkı). |
| GRD-FR-02 (§2) | [`user/index.php:52-73`][m-user-report] | `GetMyGradesAsync`, `GradeVisibility`, `GET …/my-grades` | T-GRD-02; `GrdReportEndpointTests.GRD_FR_02_*` | Tarihsel: iki sistemde 85 görünür, gizli değer açılmaz. WBS-5 uyumlu. |
| GRD-FR-03 (§3) | [`grader/index.php:82-83`][m-grader], [`grader/lib.php:416-417`][m-gradebookroles] | `GetGradebookAsync`, `GradebookPaging`, `GET …/gradebook` | T-GRD-03; `GrdRealCrsGradebookTests`, `GrdReportEndpointTests.GRD_FR_03_*` | WBS-5 ilk koşu Kaldı → #67 → Geçti (03.12.2026). Yeni koşu (05.12.2026, ortak çatı): öğrenci kapsamı uyumlu, **Fark (kalem)**. #149 → yeni koşu (08.12.2026): **Aynı**. |
| GRD-FR-04 (§4) | [`grade_grade.php:331`][m-is-locked], [`grade_grade.php:345`][m-is-overridden] | `GrdFlags.razor`, `Gradebook.razor`, API bayrakları | T-GRD-06; `GrdBlazorTests` | WBS-5 eski–yeni kabulü başarılı (03.12.2026). WBS-4 §7 YZ kaydı **Bekliyor**. |
| GRD-BR-02 (§5) | [`gradeform.php:76-102`][m-gradeform], `grade_items.grademin/grademax` | `GradeValidation`, `grd_items` CHECK | T-GRD-04; `GrdValidationTests.GRD_BR_02_*` | Tarihsel: iki sistemde 0/100 kabul, −1/101 ret. WBS-5 uyumlu (422 farkı). |
| GRD-NFR-01 (§2) | [`user/index.php:52-73`][m-user-report] | `GetMyGradesAsync` (oturumdan kimlik), `my-grades` parametre reddi | T-GRD-05; `GrdReportEndpointTests.GRD_NFR_01_*` | Tarihsel: iki sistemde not verisi dönmedi. WBS-5 uyumlu (HTTP kodu farkı). |

**YZ çalışma kaydı (05.12.2026):** Claude Code (Claude Opus 5.5) ile mevcut belgeler (WBS-1 §4.5, WBS-3 §1.5, izlenebilirlik, WBS-5 GRD) ve GRD kaynak kodu derlendi; Moodle satır numaraları WSL'deki `cfe123f2` kaynak ağacında okunarak doğrulandı. Bu belge hazırlanırken build veya test çalıştırılmadı.

[m-save-grade]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/locallib.php#L10245
[m-value-locked]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/locallib.php#L10025-L10032
[m-grading-disabled]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/locallib.php#L8846-L8848
[m-assign-grades]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/db/install.xml#L83
[m-item-update]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/lib.php#L1011
[m-update-grades]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/lib.php#L1118
[m-grade-update]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/gradelib.php#L64
[m-raw-locked]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/grade/grade_item.php#L2051-L2053
[m-grade-categories]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L1997
[m-grade-items]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L2020
[m-grade-grades]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L2069
[m-user-report]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/grade/report/user/index.php#L52-L73
[m-user-feedback]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/grade/report/user/classes/report/user.php#L879-L902
[m-is-hidden]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/grade/grade_grade.php#L626
[m-is-locked]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/grade/grade_grade.php#L331
[m-is-overridden]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/grade/grade_grade.php#L345
[m-grader]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/grade/report/grader/index.php#L82-L83
[m-gradebookroles]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/grade/report/grader/lib.php#L416-L417
[m-gradeform]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/gradeform.php#L76-L102
[m-gradeform-bounds]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/gradeform.php#L86-L93
[n-entities]: ../../src/Moodle.Domain/Grading/GradingEntities.cs
[n-validation]: ../../src/Moodle.Application/Grading/GradeValidation.cs
[n-visibility]: ../../src/Moodle.Application/Grading/GradeVisibility.cs
[n-paging]: ../../src/Moodle.Application/Grading/GradebookPaging.cs
[n-conflict]: ../../src/Moodle.Application/Grading/GrdConflictException.cs
[n-service]: ../../src/Moodle.Infrastructure/Grading/GrdService.cs
[n-db]: ../../src/Moodle.Infrastructure/Grading/GrdDbContext.cs
[n-deleted]: ../../src/Moodle.Infrastructure/Grading/GrdCourseDeletedExtension.cs
[n-endpoints]: ../../src/Moodle.Api/Grading/GrdEndpoints.cs
[n-authz]: ../../src/Moodle.Api/Grading/GrdAuthorization.cs
[n-filter]: ../../src/Moodle.Api/Grading/GrdEndpointFilter.cs
[n-editor]: ../../src/Moodle.Web/Pages/GradeEditor.razor
[n-mygrades]: ../../src/Moodle.Web/Pages/MyGrades.razor
[n-gradebook]: ../../src/Moodle.Web/Pages/Gradebook.razor
[n-flags]: ../../src/Moodle.Web/Grd/GrdFlags.razor
[trace]: ../izlenebilirlik.md
[wbs5]: ../wbs5-grd-karsilastirma.md
[wbs5-t03]: ../wbs5-grd-karsilastirma.md#t-grd-03-kök-neden-ve-düzeltme-kaydı
[e-t03-yeni]: ../../ortam/testler/karsilastirma/evidence/t-grd-03/tablo.md
[e-t03-backfill]: ../../ortam/testler/karsilastirma/evidence/t-grd-03/2026-12-08-backfill/NOT.md
[wbs5-53]: ../WBS-5-karsilastirmali-test.md#53-bulgular
[wbs5-t06]: ../wbs5-grd-karsilastirma.md#t-grd-06-tarayıcı-kontrolü
[e-attempt]: ../../ortam/testler/asg-grd/evidence/final-check/grade-attempt.log
[e-protection]: ../../ortam/testler/asg-grd/evidence/final-check/grade-protection.log
[e-permissions]: ../../ortam/testler/asg-grd/evidence/final-check/production-permissions.log
[e-hidden]: ../../ortam/testler/asg-grd/evidence/final-check/hidden_grades.log
[e-grading]: ../../ortam/testler/asg-grd/evidence/final-check/grading.log
[e-mdl06]: ../../ortam/testler/legacy-comparison/evidence/t-grd-06-moodle.json
