# ASG dönüşüm kaydı: ödev ve teslim akışının modernizasyonu

**Tarih:** 02.12.2026 · **Sorumlu:** Aslı Ceren Can · **Dal:** `ceren/asg-donusum-kaydi`

## İnceleme temeli ve yöntem

Bu belge, “Siteyi nasıl yeniledik?” sorusunu eski davranış → karar/geliştirme süreci → yeni uygulama → kanıt zinciriyle yanıtlar. PHP satırlarını C#'a mekanik olarak çevirmek yerine, seçilen bireysel ödev akışı modüler monolit içinde yeniden uygulanmıştır. Domain veri yapılarını, Application kullanım senaryolarını, Infrastructure EF Core/FILE entegrasyonunu, Minimal API HTTP sözleşmesini ve Blazor kullanıcı akışını taşır. Moodle'ın bütün ödev özelliklerinin taşındığı iddia edilmez.

Yeni uygulama tabanı `9b99f11a91f2d48601e374cb73ac44d7f6a6e108`; Moodle tabanı `cfe123f26fc7071981fe949cb16cd5a08a8234f1` olarak doğrulandı. İncelenen Moodle ASG ve `moodlelib.php` kaynaklarında yerel fark yoktur. Aşağıdaki kaynak bağlantıları bu sabit revizyonlara gider; metindeki satırlar bu revizyonlara aittir. Moodle tablo adları öneksiz mantıksal adlardır; kurulumda `mdl_` gibi önek alabilir.

Dayanaklar: [WBS-1 §4.4 ve §8](../WBS-1-analiz.md), [WBS-2 §3.4/§3.6](../WBS-2-tasarim.md), [WBS-3 §1.4/§2.4](../WBS-3-gelistirme.md), [izlenebilirlik](../izlenebilirlik.md), [YZ geçmişi](../asg-wbs3/YZ-KAYDI.md), [makine kanıtı](../asg-file-wbs3/DOGRULAMA.json) ve [son bölüm teslimi](../asg-file-wbs3/SON-BOLUM-ENTEGRASYONU.md). Ortak dönüşüm şablonu taban main'de bulunmadığından görev dağılımının **Eskide / Yolu / Yenide / Kanıt** biçimi kullanıldı.

Geçmiş PR'lar: [#21](https://github.com/fzzehra/moodle-modernization/pull/21) ilk ASG; [#42](https://github.com/fzzehra/moodle-modernization/pull/42) dosyalı teslim; [#51](https://github.com/fzzehra/moodle-modernization/pull/51) silme/süreçler arası entegrasyon; [#52](https://github.com/fzzehra/moodle-modernization/pull/52) gerçek bölüm ve A/B kabulü; [#54](https://github.com/fzzehra/moodle-modernization/pull/54) İrem'in FILE takibi. Bunların birleşmiş olduğu kontrol edildi. [PR #59](https://github.com/fzzehra/moodle-modernization/pull/59) WBS-3 takip belgeleri 02.12 tarihinde açık durumdaydı;06.12 tarihinde **main’e birleşti**; bu belge02.12 tarihinde hazırlanırken branch'e taşınmamıştı. Güncel birleşme durumu aşağıdaki06.12 kaydındadır.

### Ödev ve teslim bildirimleri

[NTF sözleşmesi](../NTF-Ortak-Olay-Sozlesmesi.md) uyarınca [AssignmentStore](../../src/Moodle.Infrastructure/Persistence/AssignmentStore.cs) iş kaydıyla olayı aynı işlemde saklar. Notify students seçilmediğinde AssignmentCreated yayımlanmaz. Teslim edilen kayıt için AssignmentSubmitted, uygun öğretmenin teslim bağlantısı ve öğrencinin alındı bildirimi için ortak kaynaktır. Taslağın kaydı bildirim üretmez. [Öğrenci ve öğretmen akışı](../../tests/e2e/specs/asg-notifications.spec.mjs) ve [işlem geri alma testleri](../../tests/Moodle.IntegrationTests/AssignmentApiTests.cs) ayrı kanıtlardır.

### Ders bazında ödev oluşturma yetkisi

ASG-FR-01 kapsamında ders listesindeki **Create assignment** bağlantısı ve doğrudan açılan form, `GET /api/v1/courses/{courseId}/assignments/can-create` yanıtını kullanır. [AssignmentService](../../src/Moodle.Application/Assignments/AssignmentService.cs) ilgili ders bağlamında hem `moodle/course:manageactivities` hem `mod/assign:addinstance` yetkisini arar. Kaydetme isteği aynı kontrolü sunucuda tekrar yapar. Yetkisiz öğrenci için form gösterilmez ve API 403 döndürür. Yetkili öğretmen bildirim seçimini yapabilir.

[API ve form regresyon testi](../../tests/Moodle.IntegrationTests/AssignmentApiTests.cs) ile [Chromium öğrenci ve öğretmen akışı](../../tests/e2e/specs/asg-notifications.spec.mjs) bu davranışı sınar.

### Kanıtların okunması

- **K1 — Eski sistem karakterizasyonu:** WBS-1 §4.4.10, T-ASG-01–05 için eski Moodle sonuçlarını kaydeder. [ASG/GRD sonuçları](../../ortam/testler/asg-grd/SONUCLAR.md) ve aynı dizindeki temizlenmiş kanıtlar yeniden üretim dayanağıdır.
- **K2 — Yeni sistem geliştirme/kabul kanıtı:** `DOGRULAMA.json/finalSectionDelivery` 22.11.2026 tesliminde 505 birim + 503 entegrasyon = 1008 başarılı .NET, 54 JS, 9 Playwright, 0 başarısız/atlanan kaydeder. JSON'un gereksinim alanı altı ASG kimliğini ayrı belirtir. Bunlar geçmiş koşulardır; bu belge hazırlanırken test çalıştırılmadı. Bir test metodunun mevcut olması tek başına başarılı koşu kanıtı sayılmaz; aşağıdaki metotlar K2 kapsam eşlemesidir.
- **K3 — Ayrı WBS-3 takip koşusu:** PR #59'da 63 birim + 33 ilgili entegrasyon + 6 süreçler arası = 102 başarılı test raporlanmıştır. Bu belge branch'inde yeniden koşulmadı ve PR #59 raporu buraya taşınmadı.
- **WBS-5:** İrem’in [ASG karşılaştırmasında](../WBS-5-karsilastirmali-test.md#4-asg-karşılaştırmalı-testleri-irem) beş senaryonun beşi **Aynı**. T-ASG-01 ve 04 izole Moodle kopyasında, 02/03/05 ortak örnek veriyle çalıştırıldı. Sonuçlar ölçülen davranışlar içindir. HTTP kodlarının ve satır sayılarının birebir eşitliği varsayılmaz. [FILE §6](../WBS-5-karsilastirmali-test.md#6-file-karşılaştırmalı-testleri-aslı-ceren) 12 Aynı, 2 Düzeldi, 2 Fark kaydeder.

## 1. Ödev oluşturma ve ders/bölüm aidiyeti

**Eskide:** [mod/assign/locallib.php:787, `add_instance`][M1], `assign` satırını ders ve ödev ayarlarıyla oluşturur. Etkinlik bağlantısı `course_modules.instance`, bölümün etkinlik dizisi `course_sections.sequence` üzerinden kurulur; bu tablolar Moodle çekirdeğinin ders yapısına aittir. `assign` içinde yeni sistemdeki gibi `SectionId` alanı yoktur. [ASG şeması][M2] ve [ders çekirdek şeması:324][M14] ve WBS-1 §4.4.6 bu ayrımı gösterir. Ders/bölüm bağlantısı yalnız `add_instance` metodu tarafından bütünüyle kuruluyor diye yorumlanmaz.

**Yolu:** 17.11 YZ kaydı, WBS-1 §4.4 ve WBS-2 §3.4 bağlamından alan/servis/API/test üretimini; kullanıcının mevcut `ICourseDirectory` sözleşmesini bozmadan bölüm sorgusu eklenmesini onayladığını kaydeder. İlk sahte bölüm çözümü kabul engeliydi. 22.11 kaydında kullanıcı minimum kalıcı CRS bölümünü açıkça onayladı; `CourseSection`, gerçek sorgu, migration ve seed eşlemesi üretildi (#52). İlk FILE fixture hataları gerçek CRS migration kurulumu eklenerek düzeltildi. Bunlar ajan düzeltmeleridir; bağımsız insan kod incelemesi olarak sayılmaz.

**Yenide:** [AssignmentService.CreateAsync:27][N1] ders varlığını, `moodle/course:manageactivities` + `mod/assign:addinstance` yeteneklerini ve `ICourseSectionQuery.BelongsToCourseAsync` sonucunu kontrol eder. [CourseSectionService:10][N2] `crs_sections` içinde gerçek `Id/CourseId` ilişkisini sorgular. Tablo `Assignments` içinde `CourseId/SectionId`, başlık, talimat, isteğe bağlı UTC tarihler ve teslim türleri bulunur. `POST /api/v1/courses/{courseId}/assignments` oluşturur; `GET` aynı dersteki listeyi, `GET /api/v1/assignments/{id}` ayrıntıyı verir. Genel ödev güncelleme/silme API'si bu çekirdekte uygulanmış değildir.

**Kanıt:** ASG-FR-01 / T-ASG-02. [CourseSectionIntegrationTests:14][T1] `ASG_FR_01_T_ASG_02_real_section_creation_ownership_and_authorization`; `AssignmentApiTests.T_ASG_02_ASG_FR_01_create_persists_and_student_sees_permissions` ve `AssignmentApiTests.T_ASG_02_ASG_FR_01_invalid_fields_dates_section_and_permission`. K2 gerçek bölüm/A-B kabulünü doğrular; WBS-5 [T-ASG-02](../../ortam/testler/karsilastirma/evidence/t-asg-02/kayit.json) Aynı.

## 2. submissiondrafts → RequiresConfirmation

**Eskide:** `assign.submissiondrafts`, [locallib.php:811][M1] ile ayardan alınır. [save_submission:8701][M3] açıkken `assign_submission.status=draft`, kapalıyken `submitted` yazar. Bu ayar, dosyanın yüklenmiş olmasıyla gönderilmiş olması arasındaki farkı belirler; metin ve dosya eklentilerinden bağımsızdır.

**Yolu:** WBS-1 ASG-BR-01 bu davranışı korunacak iş kuralı yaptı; WBS-2 §3.4 bunu `requiresConfirmation` olarak tasarladı. 17.11 YZ kaydında kullanıcı BR-01/BR-02 kimliklerinin korunmasını istedi; sürüm çatışması BR-01 yerine geçirilmedi. İki ayarlı ödevin kaydetme/yeniden açma testleri üretildi (#21). Anketin teslim belirsizliği bulgusu mevcut kuralın gerekçesidir; sonradan yeni işlev icat edildiğinin kanıtı değildir.

**Yenide:** [AssignmentService.SaveAsync:139][N3] `RequiresConfirmation` üzerinden `Status`, `SubmittedAt` ve `UpdatedAt` üretir. Onay açıksa kaydetme taslaktır ve gönderilme zamanı boştur; kapalıysa doğrudan gönderilmiştir. `Assignments.RequiresConfirmation` ile `Submissions.Status/SubmittedAt` alanları kullanılır. `PUT /api/v1/assignments/{id}/my-submission`; sonuç kendi teslim sorgusuyla okunur. Tarih/saat ve durum tutarlılığı [MoodleDbContext:28][N4] check constraint'leriyle de korunur.

**Kanıt:** ASG-BR-01 ve ASG-FR-02 / T-ASG-01. [AssignmentServiceTests:44][T2] `T_ASG_01_ASG_FR_02_ASG_BR_01_save_confirmation_and_read`; [AssignmentApiTests:130][T3] `T_ASG_01_ASG_FR_02_ASG_BR_01_save_update_reopen_and_query`. K1 iki ayarın eski sonucunu, K2 yeni onay akışını kaydeder; WBS-5 [T-ASG-01](../../ortam/testler/karsilastirma/evidence/t-asg-01/kayit.json) Aynı.

## 3. Taslak kaydetme, gönderme ve düzenleme

**Eskide:** [save_submission:8661][M3] `assign_submission` üst verisini; [onlinetext/locallib.php:213][M4] `assignsubmission_onlinetext` içeriğini yönetir. [submit_for_grading:7502][M5] yetki/pencere denetimiyle ayrıca gönderir. [submissions_open:6966][M6], onay açık ve durum gönderilmişse düzenlemeyi kapatır. Onay kapalı akışta `submitted` olması tek başına düzenlemeyi kapatmaz.

**Yolu:** WBS-2'nin iki kalıcı durum ve kayıtsız teslim görünümü tasarımı #21'de uygulandı. 18.11 kullanıcı onaylı yükümlü öğrenci ve değerlendirme kapsamı sözleşmeleri okuma/yazmaya bağlandı. YZ kaydı, önceki testlerin korunmasını ve gerçek sağlayıcılar hazır olana kadar güvenli boş/false dönüşlerini belirtir. 20.11 düzeltmesi dosya yüklemesi sürerken Kaydet'i kilitlemiş, 409 sonrası metin/dosya taslağını korumuştur (#42). Tarihsel manuel liste üretimi planı gerçekte uygulanmadı; liste de YZ ile üretildi.

**Yenide:** `SaveAsync`, `SubmitAsync:176`, `MineAsync:83` ([servis][N3]); `Submissions.Text`, `Status`, `Version`, zamanlar ve `FileCount` kullanılır. `PUT .../my-submission`, `POST .../my-submission/submit`, `GET .../my-submission` uçları [AssignmentEndpoints][N5] içindedir. Gönderme yalnız mevcut `draft` ve onay gerektiren ödev için geçerlidir; onaylı gönderilmiş teslim tekrar düzenlenemez. Onaysız akış pencere/yetki izin verdiği sürece güncellenebilir. Metin boşsa dosya gereklidir. Blazor `SubmissionForm` sunucu kararlarını gösterir; UI düğmesinin gizlenmesi API denetiminin yerine geçmez.

**Kanıt:** ASG-FR-02, ASG-BR-01 / T-ASG-01. `AssignmentApiTests.T_ASG_01_ASG_FR_02_submit_and_prevent_further_edits`; `AssignmentRevisionTests.ASG_FR_02_submit_without_draft_and_stale_submit`; `FileUploadV2Tests.Real_cookie_SSR_file_form_conflict_list_detail_and_download`. K2 metin kaydetme/yeniden açma ve dosyalı A/B kabulünü kaydeder; WBS-5 [T-ASG-01](../../ortam/testler/karsilastirma/evidence/t-asg-01/kayit.json) Aynı.

## 4. Teslim tarihleri, uzatma ve kilitleme

**Eskide:** [submissions_open:6903][M6] `assign.allowsubmissionsfromdate/cutoffdate`, `assign_user_flags.locked/extensionduedate` ve etkin kullanıcı ayarlarını inceler. Kesim anı dahildir; daha ileri uzatma kesim sınırını büyütür. `duedate` ile `cutoffdate` aynı anlamda değildir: son tarih gecikmeyi, kesim gönderme penceresini ilgilendirir. Moodle ayrıca grup/kullanıcı `assign_overrides` ve not defteri kilitleriyle daha geniş denetimler içerir; yeni çekirdek bunların tamamını kapsamaz.

**Yolu:** WBS-1 ASG-BR-02 ve kesim sonrası doğrudan POST karakterizasyonu bağlam olarak verildi. YZ, `TimeProvider` ile sınır anlarını test etti; 18.11 düzeltmelerinde Save/Submit/UI aynı kapalı koşulları kullanacak biçimde denetlendi. WBS-2 `SubmissionRule` tasarımı kilit ve uzatma verisini ayırdı. Kullanıcı/grup override yönetiminin bütünüyle taşındığına ilişkin geçmiş kayıt yoktur.

**Yenide:** [WindowFailureAsync:120][N6], `SubmissionRules.Locked/ExtendedUntil` ve `Assignments.OpensAt/DueAt/CutoffAt` ile karar verir. `now < OpensAt` veya `now > cutoff` reddedilir; cutoff yoksa uzatma yeni kesim oluşturmaz. Kilitte `409 submission_locked`, pencere dışında `409 submission_closed` üretilir. Save/Submit transaction içinde yeniden denetler. Liste gecikmeyi `SubmittedAt > DueAt` ile hesaplar. Kural tablosu mevcut olmakla birlikte ASG'de uzatma/kilit yönetimine özel API/UI yoktur; kayıtların testte veritabanından kurulması yönetim işlevinin tamamlandığı anlamına gelmez.

**Kanıt:** ASG-BR-02 / T-ASG-04. `AssignmentServiceTests.T_ASG_04_ASG_BR_02_window_boundaries`, `AssignmentServiceTests.T_ASG_04_ASG_BR_02_extension_and_lock`; [AssignmentApiTests:181][T4] `T_ASG_04_ASG_BR_02_cutoff_rejects_update_and_submit_without_changes_extension_allows`; `AssignmentRevisionTests.ASG_BR_02_closed_conditions_reject_save_and_submit_and_disable_SSR_forms`. K1 kesim sonrası DB'nin değişmediğini, K2 pencere/uzatma/kilit regresyonlarını kaydeder; WBS-5 [T-ASG-04](../../ortam/testler/karsilastirma/evidence/t-asg-04/kayit.json) Aynı.

## 5. Teslim listesi ve ayrıntıları

**Eskide:** [view_grading_table:5010][M7] Moodle değerlendirme tablosunu kurar; `assign_submission`, kullanıcı/kayıt ve not verilerini ilgili tablo sınıfı üzerinden birleştirir. [can_view_submission:5572][M8] ayrıntı okuma için aktif kullanıcı, kayıt ve yeteneği denetler. Teslim kaydı olmayan veya henüz içerik sunmayan öğrenciyi, teslim edenlerden ayırmak gerekir.

**Yolu:** ASG-FR-03 için YZ'ye WBS-1 liste kabulü ve WBS-2 cursor/limit tasarımı verildi. 18.11 kayıtlarında liste/ayrıntı kapsamı için `IAssignmentLearnerQuery` ve `ISubmissionAccessPolicy` kullanıcı onayıyla eklendi. Kapsam filtre ve sayfalamadan önce uygulanır; bilinmeyen kapsam tüm öğrencilere erişim doğurmaz. Projeksiyon testi teslim metninin listede gereksiz yüklenmemesini denetlemek üzere eklendi.

**Yenide:** `AssignmentService.ListAsync:194`, `ReadAsync:90`, `CanAssessAsync:115`; [AssignmentStore.ListRowsAsync:39][N7] yükümlü/yetkili öğrenci kimliklerini `Submissions` ile left join yapar. Kayıt yoksa `notSubmitted` döner; bu kalıcı bir durum satırı değildir. `GET .../submissions?status=&cursor=&limit=` ve `GET .../submissions/{submissionId}`; limit 1–100'dür. Detayda kendi teslimi veya izinli değerlendirici kapsamı gerekir. Tablo bağlantıları öğrenci kimliğiyle yapılır; GRD notunun varlığı ASG okuma yetkisi üretmez.

**Kanıt:** ASG-FR-03 ve ASG-NFR-01 / T-ASG-03/05. `AssignmentApiTests.T_ASG_03_ASG_FR_03_list_missing_filter_page_empty_and_access`; [SubmissionScopeTests:19][T5] `Evaluator_scope_is_identical_in_list_and_detail`, `Mixed_enrolments_exclude_teacher_observer_and_inactive_learner_before_paging`; `AssignmentRevisionTests.O5_projection_filters_and_pages_without_loading_text_entities`. K1 liste ayrımını, K2 kapsam regresyonunu kaydeder; WBS-5 [T-ASG-03](../../ortam/testler/karsilastirma/evidence/t-asg-03/kayit.json) Aynı.

## 6. Rol, bağlam ve erişim kontrolleri

**Eskide:** [save_submission:8671][M3] `mod/assign:submit`, [can_view_submission:5572][M8] sahiplik/değerlendirme yeteneklerini kullanır. Kullanıcı/kayıt ve bağlam/rol tabloları (`user`, `user_enrolments`, `enrol`, `context`, `role_assignments`, `role_capabilities`) bu kararların altyapısıdır. Moodle'ın grup, askıya alınmış kullanıcıyı görme ve başka öğrenci adına düzenleme yetenekleri yeni sistemin çekirdeğinden geniştir.

**Yolu:** 19.11 YZ kaydı gerçek AUTH ASG uyarlamasını kullanıcı onayına bağlar. Modül kimliği doğrudan ders kimliği sanılmamış, ödev sorgusuyla ders bağlamına çevrilmiştir. Sahte yönetici/erişim sağlayıcıları üretim varsayılanı yapılmamıştır. İnsan katkısı kayıtta görev/sözleşme kararlarıdır; bağımsız insan incelemesi veya elle kod değişikliği için sayısal sonuç çıkarılmaz.

**Yenide:** [AuthAccessPolicy:16][N8] kullanıcıyı `AspNetUsers` üzerinden doğrular, modül bağlamını ödevin dersine çevirir; CRS aktif rolü ve [CapabilityRules:50][N9] karar verir. `AssignmentService.LearnerAsync/CanAssessAsync` ayrıca yükümlü ve aktif öğrenciyi doğrular; [AssignmentSubmissionAccessPolicy:8][N10] ders/ödev/öğrenci kapsamını bağlar. Oturumsuz erişim 401; işlem yetkisi reddi 403; gizlenen/yok kaynakta 404 kullanılır. Cookie yazmaları `CookieWriteProtection` ile CSRF doğrulamasından geçer. ASG'nin notlandırma yeteneği GRD yazma kuralını tek başına ikame etmez.

**Kanıt:** ASG-NFR-01, ASG-BR-02 / T-ASG-05/04. `AssignmentApiTests.T_ASG_05_ASG_NFR_01_direct_api_owner_grader_other_student_and_anonymous`; `SubmissionScopeTests.Provider_failure_does_not_fall_back_to_all_students`; `FileUploadV2Tests.Real_AUTH_course_list_and_evaluator_scope_reject_foreign_teacher`, `Cookie_writes_require_CSRF`. K1'in eski HTTP 500/404 ortam ayrımı yeni sistemle kod eşitliği kanıtı değildir. K2 içerik gizliliği sonucudur; WBS-5 [T-ASG-05](../../ortam/testler/karsilastirma/evidence/t-asg-05/kayit.json) Aynı.

## 7. Dosyalı ödev teslimi

**Eskide:** [submission/file/locallib.php:216][M9] `file_postupdate_standard_filemanager` ile kullanıcı taslağını `assignsubmission_file` bileşeninin teslim alanına kaydeder. `assignsubmission_file`, `assign_submission` ve `files` üst verileri kullanılır; indirme [submission/file/lib.php:38][M10] üzerinden erişim kontrolünden geçer. Fiziksel içerik Moodle File API'nin SHA-1 adresli deposundadır. Çevrimiçi metin editöründeki gömülü dosyalar ayrı eklenti alanıdır.

**Yolu:** WBS-3 ikinci sürümünde YZ'ye FILE tasarımı, mevcut `IFileService/IFileStore` ve doğrulama gereksinimleri verildi. 19.11 kaydı `IVirusScanner` ve yapılandırmalı başlangıç sınırlarının kullanıcı onayını, Seray/İrem servislerinin yeniden kullanılmasını belirtir. 20.11 kaydı yükleme/Kaydet koordinasyonunu ve kaybedilen 409 taslağının korunmasını; 21–22.11 kayıtları MIME, süreçler arası yarış ve gerçek bölüm A/B düzeltmelerini açıklar (#42/#51/#52). PDF/PNG/JPEG/TXT, 10 dosya ve toplam 50 MiB başlangıç ayarları uygulama kararıdır; Moodle'ın bütün yapılandırmalarının birebir taşınması değildir.

**Yenide:** [DraftUploadService.AddAsync:14][N11] karantina akışında ad/tür/boyut/ClamAV doğrular, SHA-256 üretir. `POST /api/v1/file-drafts/` ve `POST /api/v1/file-drafts/{draftId}/files` yükler; ASG `PUT .../my-submission` isteği `fileDraftId` taşır. [AssignmentStore.AttachFilesAsync:64][N12] dosyaları kontrol edip `FileService.CommitAsync` ile `mod_assign/submission` alanına bağlar. ContextId ödev, ItemId teslim kimliğidir; tablolar `file_draft/file_entry/file_blob` ve `Submissions.FileCount` olur. [AssignmentFilePolicy:10][N13] okuma kararını ASG'ye, yazmayı yalnız sunucu içi teslim scope'una bağlar. Doğrudan FILE commit ile teslim sürüm/pencere kontrolü atlanamaz. İndirme `GET /api/v1/files/{fileId}/content` yolundadır. Yeni dosya taslağı mevcut teslim dosyalarının yerini alır.

**Kanıt:** ASG-FR-02/ASG-NFR-01 ile ilişkili FILE-FR-01/07/08/10/11 ve FILE-BR-06/07/08/09. [FileUploadV2Tests:163][T6] `Real_AUTH_file_submission_scope_version_and_atomic_rollback`, `File_save_preserves_draft_when_assignment_rejects`, `Concurrent_file_saves_commit_once_and_retain_losing_draft`; [Playwright:101][T7] “Tam senaryo B: AUTH/CRS/ASG/FILE/GRD”. K2 gerçek ClamAV ve dosyalı kabulü kaydeder; WBS-5 T-ASG-01 metin akışını kapsar. Dosyalı teslim için K2 ve WBS-5 §6 FILE kanıtları ayrı değerlendirilir. Eski sisteme ait sentetik scanner ile yeni gerçek ClamAV sonucu eşdeğer sayılmaz.

## 8. Transaction ve veri bütünlüğü

**Eskide:** `assign_submission` şeması [db/install.xml:59][M2] ödev/kullanıcı/grup/deneme alanlarını ve benzersizlik indeksini taşır. [get_user_submission:4271][M11] satır oluşturma/son deneme düzenlemesinde delegated transaction kullanır. İçerik eklentilere ve File API'ye dağıldığından bütün Moodle teslim akışının tek fiziksel ACID işlem olduğu bu incelemeden çıkarılmaz; dosya sistemi ile DB sınırları ayrıca incelenmelidir.

**Yolu:** 18.11 YZ kaydı ortak DbContext'teki ilgisiz bekleyen değişiklikleri yanlışlıkla kaydetmeme, caller transaction'ını koruma ve savepoint düzeltmelerini kaydeder. 19.11 dosya bağlaması aynı PostgreSQL transaction'ına alındı. 22.11 kayıtlarındaki rollback testinin `PostgresException` yerine EF `DbUpdateException` sarmalayıcısını beklemesi ve iç SQLSTATE P0001 doğrulaması test düzeltmesidir; veri kaybını görmezden gelen assertion gevşetmesi olarak sunulmaz.

**Yenide:** [AssignmentStore.InTransactionAsync:112][N14] izole change tracker ile mevcut bağlantı/transaction'ı paylaşır; kendisi açtıysa commit/rollback, caller açtıysa savepoint kullanır. `Assignments/Submissions/SubmissionRules` check/FK/unique kısıtları [MoodleDbContext][N4] içindedir. Dosya bağlaması aynı DB/host/port/kullanıcı koşulunu doğrular; farklı yapılandırmada 503 ile bölünmüş commit'i reddeder. Taslak yükleme kendi transaction'ını önceden tamamlar; fiziksel dosya ile bütün teslimin tek dağıtık transaction olduğu iddia edilmez. Yeni yazıcılar da ortak kilit protokolüne katılmalıdır.

**Kanıt:** ASG-FR-02, ASG-BR-02 ve FILE-NFR-02 bağlantılı teknik güvence. [AssignmentRevisionTests:125][T8] `Y2_shared_pending_changes_survive_and_are_not_implicitly_saved`, `Y2_caller_transaction_owns_commit_and_rollback`, `Y2_savepoint_failure_preserves_prior_work_and_outer_transaction_can_commit`; `AssignmentApiTests.ASG_database_foreign_keys_unique_and_optimistic_token`; `FileUploadV2Tests.Failed_store_result_rolls_back_metadata_and_new_content`. K2 geçmiş regresyon, K3 seçili yükleme takip kanıtıdır; WBS-5 bağımsız işlem atomikliği ölçmedi.

## 9. Sürüm çatışmaları

**Eskide:** [save_submission:8691][M3] istek `lastmodified` taşıyorsa `assign_submission.timemodified` ile karşılaştırır; başka değişiklik ve `new` dışı durum varsa kaydı reddeder. Bu opsiyonel zaman damgası kontrolü yeni API'nin zorunlu sürüm numarasıyla aynı protokol değildir.

**Yolu:** WBS-2 sürüm/409 tasarımı YZ'ye verildi; kullanıcı bu güvencenin yeni ASG gereksinim kimliği yaratmadan tasarım davranışı olarak belgelenmesini istedi. 18.11 yarış/savepoint testleri ve 20.11 metin/dosya taslağını koruma düzeltmesi eklendi. Önceki zaman farkından güvenilir aktif efor ya da insan inceleme sayısı türetilmez.

**Yenide:** `SaveSubmission/SubmitSubmission` sözleşmelerinde `Version` zorunludur ([Contracts:7][N15]). `SaveAsync/SubmitAsync` görülen sürümü karşılaştırır; uyuşmazlık `409 version_conflict` üretir ve sürümü başarılı yazmada artırır. EF concurrency token ile ödev satırı `FOR UPDATE` kilidi birlikte kullanılır; `Submissions.Version` ve `Assignments.Version` eşzamanlılık alanlarıdır. UI çatışmada metni ve yüklenmiş taslağı korur. API yolları §3 ile aynıdır.

**Kanıt:** WBS-2 §3.4 tasarım güvencesi; ASG-FR-02/BR-01 akışına bağlıdır, bağımsız onaylı FR kimliği değildir. [AssignmentApiTests:202][T9] `WBS2_version_conflict_two_concurrent_requests_one_winner`; `AssignmentRevisionTests.ASG_save_submit_race_has_one_winner_and_no_lost_update`; `FileUploadV2Tests.Concurrent_file_saves_commit_once_and_retain_losing_draft`. K2/K3 kapsamına göre geçmiş sonuç; WBS-5 bağımsız sürüm yarışı ölçmedi.

## 10. Ders silme entegrasyonu ve paylaşılan içerik

**Eskide:** [moodlelib.php:4470][M12] ders silmeyi `remove_course_contents:4594` akışına bağlar. [assign.delete_instance:940][M13] eklenti temizliği, bağlam dosyaları ve ödev verilerinin silinmesini yürütür. `assign`, `assign_submission`, eklenti tabloları ve `files` etkilenir. Fiziksel ortak içeriğin yaşam döngüsü File API'nin görevidir; etkinlik satırının silinmesiyle bütün ortak disk dosyalarının hemen silindiği varsayılmaz.

**Yolu:** 21.11 YZ kaydı mevcut CRS `course.deleted` altyapısına ASG ve kullanıcı onaylı GRD temizliği bağlandığını kaydeder. 22.11 son entegrasyonu paylaşılan blob/kurs silme yarışlarını tamamladı (#51/#52). İrem #54 incelemesi kullanılmayan `EnsureBlobRowAsync` yolunun kaldırıldığını doğrular. Diğer modüllerin kodları bu belge için değiştirilmedi.

**Yenide:** [AsgCourseDeletedExtension.HandleAsync:18][N16] `course.deleted` v1 olayından sonra kendi transaction'ında `SubmissionRules/Submissions/Assignments` satırlarını siler; dosya kayıtlarını soft-delete eder, son etkin referans kalkarsa blob'u orphan işaretler. `AsgDeletedCourses` tombstone'u tekrar teslimi ve gecikmiş ASG yazmalarını korur; [AsgCourseWriteFence:12][N17] yazma/temizliği ders anahtarında sıraya koyar. `DELETE /api/v1/courses/{courseId}` CRS girişidir; ASG'ye özel genel delete endpoint'i yoktur. Temizlik olay sonrası olduğundan ders silme ile bütün modüllerin temizliği tek senkron transaction değildir. Disk içeriğini ASG uzantısı doğrudan silmez.

Yükleme `pg_advisory_xact_lock`, sahipsiz blob temizliği aynı SHA-256 anahtarında `pg_advisory_lock` ve ayrıca blob satırında `FOR UPDATE` kullanır ([DraftUploadService:71][N11], [FileMaintenanceService:143][N18]). Temizlik oturum kilidi DB commit'inden fiziksel silme sonuna kadar sürer. #59 teknik farkı incelemeye sundu. ASG ve FILE yükleme protokolünü Aslı Ceren ve İrem kabul etti. Yüklemede `pg_advisory_xact_lock` yeterli, ek `FOR UPDATE` gerekmiyor. [Karar kaydı](../asg-file-wbs3/WBS3-FINAL-FOLLOWUP.md#file-kilit-kararı).

**Kanıt:** ASG yaşam döngüsü entegrasyonu; ASG-FR-01/02/03 ve NFR-01'in silme sonrası tutarlılığı, CRS silme sözleşmesine bağlı teknik kapsama sahiptir. [AsgCourseDeletionTests:99][T10] `Real_event_cleans_asg_atomically_and_obeys_shared_file_retention`, `Database_failure_rolls_back_files_rules_submissions_and_receipt_then_retries`, `Concurrent_delivery_is_idempotent_and_delayed_creates_are_rejected`, `Cleanup_waits_for_inflight_submission_then_removes_it`; [FileCrossProcessTests:20][T11] `Shared_database_lock_preserves_content_across_processes_and_retry` (iki sıra × başarı/hata/iptal). K2 silme regresyonu ve K3 altı süreçler arası test kanıtıdır; WBS-5 ders silme kilidini ayrı ölçmedi.

## Kapsam sınırları ve açık değerlendirmeler

| Moodle davranışı | Yeni sistem karşılığı / sınır |
| --- | --- |
| `new` kalıcı teslim satırı | Moodle `get_user_submission` içeriksiz `new` oluşturabilir (locallib.php:4310). Yeni `Submissions` yalnız içerikli `draft/submitted` kabul eder; kayıtsız öğrenci projeksiyonda `notSubmitted` olur. `new` ile birebir veri eşitliği yoktur. |
| Çoklu/yeniden açılan denemeler | Moodle `attemptnumber/latest` kullanır; yeni ASG şeması `Attempt=0` kısıtlıdır. GRD'deki attempt alanı ASG'ye çoklu deneme desteği sağlamaz. Aktarım/eşleme kararı ayrıca gereklidir; bu belge veri taşımaz. |
| Grup teslimi ve grup bazlı değerlendirme | Yeni çekirdek bireyseldir. `AssignmentSubmissionAccessPolicy` ders kapsamlı öğretmeni modeller; Moodle grup sahipliği/eşdeğer grup yetki motoru yoktur. |
| Override ve kilit çeşitleri | `SubmissionRules` öğrenci uzatma/kilit çekirdeğidir. Grup override, kapsamlı not defteri kilidi ile ASG pencere kontrolü bağlantısı ve yönetim ekranları tam eşdeğer değildir. |
| Zengin metin, editör dosyaları ve eklentiler | Yeni `Text` ve dosya listesi, Moodle editör/format/gömülü dosya, kelime sınırı, intihal, rubrik, bildirim ve bütün eklenti ekosisteminin karşılığı değildir. |
| HTTP/DB protokolü | 401/403/404/409 ve yeni tablo/sürüm modeli bilinçli uygulama kararlarıdır; aynı kullanıcı amacı korunurken teknik protokol değişmiştir. Beş senaryoda aynı sonuç alınması HTTP ve DB protokolünün tüm ayrıntılarını kapsamaz. |
| Efor ve insan katkısı | Kullanıcı sözleşme/kapsam kararları kayıtlıdır; bağımsız insan kod incelemesi ve aktif saatler doğrulanamıyor. 5:19:16 işlem toplamı aktif YZ eforu değildir ve burada özelliklere dağıtılmadı. |

Kaynak bağlantılarının başlangıç satırları yerel dosyalardan doğrulandı. [M…] eski Moodle, [N…] yeni uygulama, [T…] test kaynağını gösterir; bağlantılar sabit commitlere gider.

## Gereksinim, kaynak, uygulama ve test eşleme tablosu

Bütün çekirdek ASG kimlikleri WBS-1 §4.4.9'dan alınmıştır. Teknik alt konular mevcut kimliklerle ilişkilendirilmiş, yeni onaylanmış gereksinim gibi numaralandırılmamıştır. Tabloda WBS-5 sonuçları ve ayrı teknik doğrulamalar kendi kapsamlarıyla gösterilir.

| Gereksinim / konu | Eski kaynak ve veri | Yeni uygulama ve veri | Test eşlemesi | Doğrulanmış sonuç / açık nokta |
| --- | --- | --- | --- | --- |
| ASG-FR-01; §1 | [M1], `assign/course_modules/course_sections` | [N1]/[N2], `Assignments/crs_sections` | [T1]; T-ASG-02 | K1 eski geçti; K2 gerçek bölüm/A-B geçti; WBS-5 [T-ASG-02](../../ortam/testler/karsilastirma/evidence/t-asg-02/kayit.json) Aynı |
| ASG-FR-02; §2/3/7 | [M3]/[M4]/[M9], `assign_submission` ve eklentiler | [N3]/[N12], `Submissions/file_entry/file_blob` | [T3]/[T6]/[T7]; T-ASG-01 | K1 metin geçti; K2 metin/dosya kabulü; K3 seçili takip; WBS-5 [T-ASG-01](../../ortam/testler/karsilastirma/evidence/t-asg-01/kayit.json) Aynı |
| ASG-FR-03; §5 | [M7], `assign_submission` ve kayıtlar | [N7], filtrelenmiş `Submissions` projeksiyonu | [T5]; AssignmentApiTests liste testi; T-ASG-03 | K1 liste geçti; K2 kapsam regresyonu; WBS-5 [T-ASG-03](../../ortam/testler/karsilastirma/evidence/t-asg-03/kayit.json) Aynı |
| ASG-BR-01; §2/3 | [M3], `assign.submissiondrafts/status` | [N3], `RequiresConfirmation/Status` | [T2]/[T3]; T-ASG-01 | K1 iki ayar geçti; K2 onay/taslak/gönderme; WBS-5 [T-ASG-01](../../ortam/testler/karsilastirma/evidence/t-asg-01/kayit.json) Aynı |
| ASG-BR-02; §4/6 | [M6], `assign/assign_user_flags/assign_overrides` | [N6]/[N8], `SubmissionRules` ve aktif CRS kaydı | [T4]; AssignmentRevisionTests kapalı koşullar; T-ASG-04 | K1 kesim POST/DB geçti; K2 sınırlar; override kapsamı sınırlı; WBS-5 [T-ASG-04](../../ortam/testler/karsilastirma/evidence/t-asg-04/kayit.json) Aynı |
| ASG-NFR-01; §5/6/7 | [M8]/[M10], kayıt/yetki ve dosya bağlamı | [N10]/[N13], ASG/FILE kapsamı | [T5]/[T6]; AssignmentApiTests doğrudan erişim; T-ASG-05 | K1 gizlilik geçti; K2 kapsam; WBS-5 [T-ASG-05](../../ortam/testler/karsilastirma/evidence/t-asg-05/kayit.json) Aynı |
| Transaction/veri bütünlüğü; §8 | [M2]/[M11] | [N4]/[N14] | [T8]; ASG_database_foreign_keys_unique_and_optimistic_token | K2 regresyon; fiziksel disk için dağıtık ACID iddiası yok; WBS-5 ayrı transaction senaryosu içermiyor |
| Sürüm çatışması; §9 | [M3]:8691, `timemodified` | [N15]/[N14], zorunlu `Version` | [T9]; save/submit yarış testi | WBS-2 tasarım güvencesi; K2; WBS-5 ayrı yarış senaryosu içermiyor |
| Ders silme/ortak içerik; §10 | [M12]/[M13], File API | [N16]/[N17]/[N18], tombstone ve soft-delete | [T10]/[T11] | K2 silme, K3 süreçler arası; kilit kararı kapandı, WBS-5 §6 sonuçları kayıtlı |
| FILE bağlantılı teslim; §7 | [M9]/[M10], `files` | [N11]/[N12]/[N13] | [T6]/[T7]; FILE-FR-01/07/08/10/11 | K2 yeni yükleme/ClamAV; WBS-5 FILE karşılaştırması #94 ile teslim edildi;T-FILE-12 davranış farkı korunur |



[M1]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/locallib.php#L787
[M2]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/db/install.xml#L7
[M3]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/locallib.php#L8661
[M4]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/submission/onlinetext/locallib.php#L213
[M5]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/locallib.php#L7502
[M6]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/locallib.php#L6903
[M7]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/locallib.php#L5010
[M8]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/locallib.php#L5572
[M9]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/submission/file/locallib.php#L216
[M10]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/submission/file/lib.php#L38
[M11]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/locallib.php#L4271
[M12]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/moodlelib.php#L4470
[M13]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/mod/assign/locallib.php#L940
[M14]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L324
[N1]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Application/Assignments/AssignmentService.cs#L27
[N2]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Infrastructure/Courses/CourseSectionService.cs#L10
[N3]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Application/Assignments/AssignmentService.cs#L139
[N4]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Infrastructure/Persistence/MoodleDbContext.cs#L28
[N5]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Api/AssignmentEndpoints.cs#L8
[N6]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Application/Assignments/AssignmentService.cs#L120
[N7]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Infrastructure/Persistence/AssignmentStore.cs#L39
[N8]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Infrastructure/Auth/AuthAccessPolicy.cs#L16
[N9]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Application/Auth/CapabilityRules.cs#L50
[N10]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Infrastructure/Assignments/AssignmentSubmissionAccessPolicy.cs#L8
[N11]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Infrastructure/Files/DraftUploadService.cs#L14
[N12]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Infrastructure/Persistence/AssignmentStore.cs#L64
[N13]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Infrastructure/Assignments/AssignmentFilePolicy.cs#L10
[N14]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Infrastructure/Persistence/AssignmentStore.cs#L112
[N15]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Application/Assignments/Contracts.cs#L7
[N16]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Infrastructure/Assignments/AsgCourseDeletedExtension.cs#L18
[N17]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Infrastructure/Assignments/AsgCourseWriteFence.cs#L12
[N18]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/src/Moodle.Infrastructure/Files/FileMaintenanceService.cs#L143
[T1]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/tests/Moodle.IntegrationTests/CourseSectionIntegrationTests.cs#L14
[T2]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/tests/Moodle.UnitTests/AssignmentServiceTests.cs#L44
[T3]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/tests/Moodle.IntegrationTests/AssignmentApiTests.cs#L130
[T4]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/tests/Moodle.IntegrationTests/AssignmentApiTests.cs#L181
[T5]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/tests/Moodle.IntegrationTests/SubmissionScopeTests.cs#L19
[T6]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/tests/Moodle.IntegrationTests/FileUploadV2Tests.cs#L163
[T7]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/tests/e2e/specs/asg-file.spec.mjs#L101
[T8]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/tests/Moodle.IntegrationTests/AssignmentRevisionTests.cs#L125
[T9]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/tests/Moodle.IntegrationTests/AssignmentApiTests.cs#L202
[T10]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/tests/Moodle.IntegrationTests/AsgCourseDeletionTests.cs#L99
[T11]: https://github.com/fzzehra/moodle-modernization/blob/9b99f11a91f2d48601e374cb73ac44d7f6a6e108/tests/Moodle.IntegrationTests/FileCrossProcessTests.cs#L20


## 06.12.2026 son güncellik ve gerçek aktarım sonucu

[Görev denetimi](../asli-ceren-gorev-denetimi.md):#59/#60/#94/#97/#109/#90/#120 main'e birleşti. Yukarıdaki sabit kaynak/satır ve geçmiş test sayıları kendi revizyonlarına aittir; yeni main için yeni koşu sayılmadı. ASG Web kaynakları #109'dan sonra değişmedi. OrtakFILE #74/#59 hash kilidi mevcut main'de kullanılır,bu tur altı gerçek süreç testi tekrar geçti; tarihsel literal FOR UPDATE tarifiyle fark belgeli kalır,yeni kolektif karar/insan incelemesi yapılmış sayılmaz ve bu bir bekleme kapısı değildir.

Gerçek AUTH/CRS/sections kimlikleriyle19 fixture ve ortakCLI dry/import/tekrar doğrulandı;toplam78 entegrasyon+8 birim geçti. Ancak özgün tam Moodle kaynağı4new/10 HTML ve dolu eşlenmeyen ayarlar/sıra/alan kapsamıyla kabul edilmedi.499 tablo değişmezliği korundu,kendi9 hedef tabloda0 satır;#105 Draft. #105 kanıtları ile kaynak/metadata/SHA1→SHA256 ve temsil engelleri [görev raporunda](../asli-ceren-gorev-denetimi.md) bağlıdır. Onaysız veri kaybı veya tam davranış eşdeğerliği kararı verilmedi.

Son geçerli performans uygulaması1209694;K10/50 VU kabulü açık. Bu güncelleme yeni yük veya bütün Moodle özelliklerinin aktarımı değildir. YZ/insan aktif eforu ölçülmedi, ek insan incelemesi beklenmiyor.

## 08.12.2026 — Onaylı WBS-4 kayıpsız arşiv (Aslı Ceren)

D03: 4 boş new teslim özgün durum/tüm alanlarla, D09: 4 ödev öğrenci bildirim ayarı ve diğer metadata/config kaynak değerleriyle arşivlendi. Yeni sistemde karşılığı olmayan veri kayıpsız özel arşivdedir; canlıya sahte draft/teslim üretilmedi, aktarılmış ayarlar geriye dönük bildirim üretmedi. Yeni ödev ve teslim olayları yukarıdaki NTF akışına tabidir. Kaynak min/max 7 kalemde(6×0–100, 1×0–200) ve raw/final puanlar korundu. Sinem#149 IAssignmentQuery/backfill başarılı asg sonrası çalıştı, mevcut 7 kalem değişmedi, mükerrer 0.

[Gerçek sayı/konum/biçim/erişim ve kesinti kanıtları](../../ortam/testler/asg-grd/aktarim-gercek/APPROVED-ARCHIVE.md). Ana arşiv `coverage/wbs4-approved-archive-accepted-private/archive/1c5d10f3def77f498590208703ef32d7bb7feeb7eb11a41bd9a6a73bd85140b4`; format `ceren-asg-archive-v1`, UTF-8 JSON+SHA256 blobs, 11 dosya/171.614 byte. Zehra/Sinem yazılı ekip kararı kullanıcı tarafından iletildi; GitHub review uydurulmadı. Gerçekdry/ilk/tekrar/backfill-tekrar exit 0; iki gerçek süreç öldürme exit 137 sonrası aynı hedef/arşiv ile devam başarılı; 499 kaynak tablo aynı. Önceki “arşiv uygulanmadı” kayıtları tarihseldir. Bu izole kaynak kabulüdür, kurum üretim cutover veya arşivlenen davranışların ürün desteği değildir. Aktif YZ/insan eforu Ölçülmedi.
