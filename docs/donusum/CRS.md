# CRS dönüşüm kaydı

**Tarih:** 03.12.2026 · **Sorumlu:** Sinem Sarıçiçek  
**İnceleme tabanı:** Moodle 5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1` · Yeni sistem main, `cc065abe4c538f71aba2d74d3ebc6a85d01224aa` (#61).

Ortak şablon henüz yayımlanmadığı için bu kayıt, [Ceren'in ASG dönüşüm kaydındaki](https://github.com/fzzehra/moodle-modernization/blob/199b871f5da0701fe7d96ff77dc7c544927f3047/docs/donusum/ASG.md) ve son WBS-4–7 iş dağılımındaki **Eskide / Yolu / Yenide / Kanıt** yapısını kullanır. Moodle tablo adları kurulum öneki olmadan yazılmıştır. PHP ve şema satırları sabit Moodle revizyonundan okunmuştur.

## Dönüşümün kapsamı

İşlevsel dönüşüm; ders oluşturma, düzenleme, görüntüleme ve silme, kategori hiyerarşisi ve manuel ders kaydı davranışlarını kapsar. Geçerli kategori, ders tanımlayıcılarının benzersizliği, kayıt tarihleri ve bağlama göre yetki gibi kurallar korunur. Kategori silme ve görünürlüğü, ders verisinin modüller arası temizliği ve çoklu kayıt yöntemleri için davranış değişiklikleri aşağıda kaydedilmiştir.

Teknolojik dönüşümde Moodle'ın PHP formları, çekirdek veri erişimi, eklenti kancaları ve cron görevleri üzerinden yürüyen akışlar C# ve .NET 10 ile modüler monolitte yeniden uygulandı. Domain varlıkları veri modelini, Application doğrulamaları ve arayüzleri iş kurallarını ve modül sözleşmelerini, Infrastructure servisleri ve EF Core PostgreSQL işlemlerini taşır. ASP.NET Core Minimal API, gerçek AUTH oturumu ve kaynak kapsamına göre yetki kontrolüyle HTTP sözleşmesini sunar. Blazor ekranları bu sözleşmeyi kullanır. Yeni CRS şeması ayrı PostgreSQL veritabanında EF Core migration'larıyla yönetilir. [WBS-2 §3.2](../WBS-2-tasarim.md) · [CRS veritabanı](../crs-veritabani.md) · [CRS arayüzü](../crs-arayuz.md)

## 1. Ders oluşturma, görüntüleme ve güncelleme

### Eskide

`create_course()` geçerli kategori arar, kısa adı ve dolu kimlik numarasını benzersizlik açısından denetler, tarihleri doğrular ve `course` satırını oluşturur. Görünürlük verilmezse kategori görünürlüğünü kullanır. `update_course()` ana sayfa dersini korur ve ders bağlamı ile biçim verisini kullanarak günceller. Oluşturma ve güncelleme çağrılarında erişim denetiminin sorumluluğu çağıran koddadır. Ders kaydı, bağlamı ve bölüm verileri ayrı yapılardır. [`course/lib.php:1774`][m-create] · [`course/lib.php:1925`][m-update] · [`install.xml:70`][m-course] · [`install.xml:382`][m-section] · [`install.xml:1201`][m-context]

### Yolu

İlk uygulama #20'de ders kurallarını servis ve veritabanı kısıtlarına taşıdı. #31 ders ve erişim sorguları için önbellek, değişiklik yoksa gereksiz yazımdan kaçınma ve veri değişikliğiyle aynı işlemde olay kaydı getirdi. #47 gerçek AUTH oturumuyla entegrasyon kanıtı ekledi. #52'de bölüm aidiyeti için kalıcı CRS bölüm kaynağı eklendi. [WBS-3 §1.3 ve §2.3](../WBS-3-gelistirme.md) · [CRS önbelleği](../crs-nfr04-cache.md) · [Bölüm entegrasyonu](../asg-file-wbs3/SON-BOLUM-ENTEGRASYONU.md)

### Yenide

`Course`, `CrsService.SaveCourseAsync`, `CourseValidation` ve `CrsAuthorization` ders işlemlerini yürütür. `GET/POST /api/v1/courses` listeleme ve oluşturmayı, `GET/PATCH /api/v1/courses/{courseId}` ayrıntı ve güncellemeyi sağlar. Gizli ders için ayrıca `course.viewhidden` gerekir. Kategori değişikliğinde hedef kategoride oluşturma yetkisi denetlenir. `crs_courses` kategori ilişkisini, adları, isteğe bağlı kimlik numarasını, görünürlüğü ve tarihleri tutar. EF Core kısa ad ve kimlik numarası için benzersiz indeks tanımlar. `CourseSection`, `CourseSectionService` ve `crs_sections` kalıcı bölüm aidiyetini sağlar. Bölüm listeleme ve oluşturma `GET/POST /api/v1/courses/{courseId}/sections` üzerinden yapılır. [CRS uçları][api] · [CRS servisi][service] · [EF Core modeli][db]

### Kanıt

CRS-FR-01, FR-02 ve FR-04 için eski sistem gözlemleri T-CRS-01–03'te kayıtlı. Yeni sistemde `CrsEndpointTests` CRUD, kısmi güncelleme ve tanımlayıcı çakışmalarını, `CrsPostgresTests` benzersizlik kısıtlarını, `CrsBlazorTests` form davranışını ve `AuthCrsIntegrationTests` yönetici/öğrenci yetki ayrımını kapsar. Gerçek bölüm oluşturma ve aidiyet için `CourseSectionIntegrationTests` bulunur. [İzlenebilirlik][trace] · [API entegrasyon testleri][endpoint-tests] · [Bölüm entegrasyon testi](../../tests/Moodle.IntegrationTests/CourseSectionIntegrationTests.cs)

## 2. Kategori yönetimi

### Eskide

`core_course_category` kategori oluşturma, güncelleme, taşıma ve görünürlük yönetimini yürütür. `course_categories` üst kategori, yol, derinlik, sıralama ve görünürlük bilgisi taşır. `hide()` ve `show()` alt kategorileri ve dersleri etkiler. `delete_full()` içerikle birlikte siler, `delete_move()` içeriği başka kategoriye taşıyarak siler. [`category.php:455`][m-cat-create] · [`category.php:567`][m-cat-update] · [`category.php:2020`][m-cat-delete] · [`category.php:2186`][m-cat-move] · [`category.php:2463`][m-cat-hide] · [`category.php:2521`][m-cat-show] · [`install.xml:123`][m-cat]

### Yolu

Kategori kapsamı, derslerin geçerli bir hiyerarşide düzenlenmesi ve kategori bazında yetkilendirilmesiyle sınırlı tutuldu. Yeni model üst kategori ilişkisini saklar ve silme sırasında referansları korur. Moodle'ın kategori görünürlüğü yayılımı ve içerik taşıyarak silme davranışları bu kapsamda uygulanmadı. [CRS API ve kapsam sınırları](../crs-api.md)

### Yenide

`CourseCategory` ve `CrsService.SaveCategoryAsync` ad ve üst kategori ilişkisini yönetir. `crs_categories` içinde `Id`, `Name` ve `ParentId` tutulur. `GET/POST /api/v1/categories` ile listeleme ve oluşturma, `GET/PATCH/DELETE /api/v1/categories/{categoryId}` ile ayrıntı, ad/üst kategori güncelleme ve silme yapılır. `DeleteCategoryAsync` alt kategori veya ders içeren kategoriyi `409 category_not_empty` ile reddeder. Oluşturma ve taşıma için ilgili üst kategori veya sistem bağlamındaki `category.manage` yetkisi denetlenir. [CRS uçları][api] · [CRS servisi][service] · [EF Core modeli][db]

### Kanıt

`CrsEndpointTests.Categories_support_CRUD_parent_changes_and_integrity_checks` CRUD, üst kategori değişikliği ve bütünlük kontrollerini kapsar. `CrsMRequirementTests` kategori ilişkilerinin silmeye karşı korunmasını model düzeyinde denetler. Kategori görünürlüğü yayılımı ve içerik taşıyarak silme, WBS-5 karşılaştırmasında ayrı kapsam farklarıdır. [API entegrasyon testleri][endpoint-tests] · [CRS gereksinim testleri][m-tests]

## 3. Senkron ve arka planda ders silme

### Eskide

`delete_course()`, ana sayfa dersini ve bekleyen veya süren yedekleme/geri yükleme işlemi bulunan dersleri silmez. Ayar ve çağrı tercihi elverirse Moodle geçici arka plan görevi kuyruğuna iş ekler. Senkron akışta `remove_course_contents()` ile içerikler, ardından bağlam, ders kaydı ve ilgili veriler temizlenir. [`moodlelib.php:4470`][m-delete] · [`moodlelib.php:4594`][m-clean]

### Yolu

#43 silme kararı ile kayıtlı ders işlemleri arasındaki yarışı ders satırı kilidi ve `CrsCourseOperationRegistry` ile ele aldı. #44'te kayda geçen insan plan onayı ve ek kararlar, iş durumu ucu, NFR-03 engelinde kalıcı başarısızlık ve hata durumunun ayrı işlemde kaydı gibi ayrıntıları kapsar. #47 olay dağıtıcısını, #50–52 güncel modül temizliği entegrasyonlarını, #140 ADV temizliğini (U-8) getirdi. CRS'nin atomik işlemi kendi verisini ve olay kaydını kapsar. Modül uzantıları commit sonrasında çalışır ve modüller arası temizlik zaman içinde tamamlanır. [Silme koruması](../crs-nfr03-delete-guard.md) · [WBS-3 §2.3 plan ve katkı kaydı](../WBS-3-gelistirme.md) · [Olay ve uzantı sözleşmesi](../crs-events-extensions.md)

### Yenide

`DELETE /api/v1/courses/{courseId}` senkron silmede `204`, arka plan seçeneği etkinken `202` ve `Location` döndürür. `GET /api/v1/courses/deletion-jobs/{jobId}` iş durumunu yetkili kullanıcıya verir. `CrsCourseDeletionJobs` ve `CrsCourseDeletionProcessor`, `crs_course_deletion_jobs` üzerinden kuyruğa alma, iş sahiplenme ve durum geçişlerini yönetir. `CrsService.DeleteCourseAsync` kayıtlı çakışan işleri denetler. `crs_enrolments` ve `crs_sections` cascade ile silinir. `crs_events` tablosuna yazılan `course.deleted`, `CrsEventDispatchWorker` ve `CrsEventDispatcher` üzerinden uzantılara iletilir. GRD ders notlarını, not kalemlerini ve kategorileri temizler. ASG ödevleri, teslimleri ve teslim kurallarını siler, `mod_assign` dosya kayıtlarını çöpe taşır. FILE genel `course` dosya kayıtlarını çöpe taşır. ADV dersin ön şart kurallarını, kontenjan satırını ve tamamlama kayıtlarını siler. Kayıt talepleri karar geçmişini korumak için silinmez: olay zamanı `CourseDeletedAt` olarak yazılır, karar verilmiş talepler durumlarını korur, bekleyen (`Pending`) talepler `CourseDeleted` durumuyla kapatılır ([ADV.md §8 (U-8)](ADV.md#8-ders-silindiğinde-adv-verisi-u-8)). Fiziksel içerik, saklama süresi sonunda kullanım durumu yeniden denetlenerek temizlenir. [CRS uçları][api] · [CRS servisi][service] · [CRS-FR-05 kaydı][trace]

### Kanıt

T-CRS-04 eski Moodle silme gözlemidir. Yeni sistemde `CrsBackgroundDeletionApiTests`, `CrsBackgroundDeletionPostgresTests`, `CrsNfr03DeleteGuardPostgresTests` ve `CrsCourseDeletionCleanupTests` iş kuyruğu, kilit ve olay iletimi davranışlarını kapsar. `AsgCourseDeletionTests`, gerçek `CrsService.DeleteCourseAsync` olayını `CrsEventDispatcher` üzerinden GRD ve ASG uzantılarına (GRD önce) ileterek ASG/GRD temizliğini kapsar. `AsgGrdCreateTransactionTests` içindeki `Item_created_before_course_deletion_is_removed_by_the_grd_cleanup` ve `Course_deleted_while_create_waits_for_the_lock_leaves_no_assignment_and_no_item` GRD not kalemi temizliğini ve silmeyle yarışan ödev oluşturmayı kapsar. `FileCourseDeletedTests` ve `FileCourseCleanupTransactionTests` FILE davranışını, `AdvCourseDeletedExtensionTests` (5 test) ADV temizliğini, talep geçmişinin korunmasını ve olay tekrarında aynı sonucu kapsar. Gerçek bir yedekleme/geri yükleme yürütücüsü ile uçtan uca kanıt eksik. CRS-NFR-02 satırı ASG, GRD, FILE ve ADV temizliğinin (ADV talep geçmişi istisnasıyla) commit sonrası `course.deleted` uzantılarıyla yürütüldüğünü belirtir ve uygulama ile test kanıtı için CRS-FR-05 satırına yönlendirir. CRS-FR-05 satırı ve üretim DI kayıtları ASG, GRD, FILE ve ADV uzantılarının mevcut olduğunu gösterir. [İzlenebilirlik][trace] · [Üretim DI kaydı](../../src/Moodle.Infrastructure/DependencyInjection.cs) · [Entegrasyon testleri](../../tests/Moodle.IntegrationTests)

## 4. Derse kayıt, kayıt güncelleme ve kayıttan çıkarma

### Eskide

`enrol_plugin::enrol_user()` kullanıcıyı bir yöntem örneğine bağlar, varsa o örnekteki kaydı ilgili alanlar değiştiğinde günceller ve rol verildiyse ders bağlamında atar. `update_user_enrol()` kayıt durumu ve tarihlerini günceller. `unenrol_user()` seçilen örneği kaldırır ve diğer örneklerdeki kayıtları korur. Son kayıt kaldırıldığında kalan roller, grup üyelikleri, not ve son erişim verisi için ek temizlik yapılır. `enrol` eklenti örneğini ve ayarlarını, `user_enrolments` kullanıcı durumunu, tarihlerini ve değişiklik üst verisini, `role_assignments` bağlamdaki rolü ve uygun olduğunda atamanın yöntem kökenini taşır. Benzersizlik `(enrolid, userid)` düzeyindedir. [`enrollib.php:2113`][m-enrol] · [`enrollib.php:2215`][m-enrol-update] · [`enrollib.php:2295`][m-unenrol] · [`install.xml:255`][m-method] · [`install.xml:302`][m-ue] · [`install.xml:321`][m-ue-index] · [`install.xml:1304`][m-role]

### Yolu

**Son WBS-4–7 iş dağılımı belgesi**, ders başına tek örtük manuel kayıt yöntemine geçişi ekipçe onaylanan bilinçli bir sadeleştirme olarak belirler. Bu onayın dayanağı iş dağılımıdır. Git geçmişi uygulamanın birleşmesini, WBS-3 §1.3 ise WBS-2 tasarımından sapmayı ve teknik gerekçeyi belgeler. WBS-2'deki `EnrolmentMethods`, `enrolmentMethodId` ve `roleId` yeni CRS sözleşmesine alınmadı. AUTH, ASG, GRD ve FILE'ın kullandığı `IEnrolmentQuery.FindActiveRoleAsync` bir kullanıcı ve ders için tek aktif rol döndürür. #45, mevcut sözleşmeye kayıt başlangıç ve bitiş tarihlerini kısmi güncellemeyle değiştirme desteği ekledi. [WBS-2 §3.2](../WBS-2-tasarim.md) · [WBS-3 §1.3 ve §2.3](../WBS-3-gelistirme.md)

### Yenide

`CourseEnrolment`, `CrsService.EnrolAsync`, `UpdateEnrolmentAsync` ve `UnenrolAsync` ile yönetilir. `GET/POST /api/v1/courses/{courseId}/enrolments` listeleme ve oluşturma, aynı yolun `/{enrolmentId}` altındaki `GET/PATCH/DELETE` uçları ayrıntı, güncelleme ve çıkarma içindir. `crs_enrolments`, `CourseId`, `UserId`, `Role`, `Suspended`, `StartsAt`, `EndsAt`, `EnrolledBy` ve `EnrolledAt` alanlarını tek satırda tutar. `EnrolledBy` (kaydı yapan oturum kullanıcısı) ve `EnrolledAt` (oluşturma anı, UTC) ADV-BR-01 ekip kararıyla eklendi. Yalnız kayıt oluşturulurken sunucu tarafında yazılır, güncellemeler değiştirmez, eski kayıtlarda `null` kalır ([CRS veritabanı](../crs-veritabani.md)). `(CourseId, UserId)` benzersizdir. Aktiflik, askı durumu ve tarih penceresinden hesaplanır. Kısmi güncellemede gönderilmeyen tarihler korunur, açık `null` tarihi temizler. Rol yazımı için ayrıca rol atama yetkisi gerekir. [CRS uçları][api] · [CRS servisi][service] · [EF Core modeli][db]

Bu model yöntem örneğinin kimliğini, türünü, etkinlik durumunu ve eklentiye özgü ayarlarını, örnek başına farklı durum veya tarihleri, ayrı rol atamasının kaynak bilgisini ve Moodle kayıt satırındaki son değiştireni ile güncellenme zamanını doğrudan temsil etmez. Moodle `modifierid` alanını kayıt oluşturulurken yazar, `update_user_enrol()` her güncellemede üzerine yazar ([`enrollib.php:2145-2147`][m-enrol], [`enrollib.php:2261-2262`][m-enrol-update]). Yeni sistemdeki `EnrolledBy` ise yalnız ilk kaydı yapanı tutar. Bu yüzden ekip kararındaki `modifierid → EnrolledBy` aktarımı, sonradan güncellenmiş Moodle kayıtlarında ilk kaydı yapanı değil, son değiştireni taşır. `timecreated → EnrolledAt` eşlemesinde bu fark yoktur. Moodle'daki manuel ve kendi kendine kayıt gibi yöntemler aynı kullanıcı için birlikte bulunabilirken CRS, tekrar oluşturma isteğini çakışma olarak reddeder. Bir yöntemi kaldırıp diğerini koruma işlemi yoktur. CRS kaydının kaldırılması tek satırı ve o satırdaki ders rolünü kaldırır. Moodle'ın son kayıt sonrası rol, grup, not ve erişim verisi temizliğinin tamamının yeniden uygulandığına ilişkin kanıt yoktur. [CRS API kapsam sınırları](../crs-api.md) · [CRS-FR-06–09][trace]

### Kanıt

Eski sistemde T-CRS-05–07 temel kayıt, güncelleme ve çıkarma davranışlarını kaydeder. Yeni sistemde `CrsEndpointTests` kayıt yaşam döngüsü ve rol yetkilerini, `CrsMRequirementTests` benzersizlik ve kapsamı, `CrsFr07EnrolmentDatesTests` ile `CrsFr07EnrolmentDatesPostgresTests` tarih doğrulama ve kalıcılığını, `AuthCrsIntegrationTests` gerçek oturumda CRS rolünü kapsar. `CrsEnrolmentAuditTests` ve `CrsEnrolmentAuditPostgresTests` (ADV-BR-01) şunları sınar: kaydı yapanın ve kayıt zamanının oluşturmada yazılması, istemcinin bu alanları gönderememesi, güncellemelerin alanları korunması, eski kayıtların ve migration öncesi satırların `null` kalması. FR-07 testleri main [CI #390](https://github.com/fzzehra/moodle-modernization/actions/runs/48809039061) koşusunda (`9366450`, 11.12.2026) geçti. Blazor katılımcı ekranında tarih düzenleme bulunmuyor. [İzlenebilirlik][trace] · [API entegrasyon testleri][endpoint-tests] · [Tarih entegrasyon testleri](../../tests/Moodle.IntegrationTests/CrsFr07EnrolmentDatesPostgresTests.cs)

## YZ kullanımı ve doğrulanabilir insan katkısı

WBS-3, Codex ve Claude Code kullanımını kaynak ve gereksinim analizi, C# ve test üretimi, hata incelemesi ve belge güncellemeleri için kaydeder. #20 temel CRS'yi, #31 önbellek ve olay kararlarını, #43 silme korumasını, #44 arka plan silmeyi, #45 tarih güncellemeyi ve #47 gerçek AUTH ile olay dağıtımını izlemek için Git dayanağıdır.

Doğrulanabilir insan katkıları arasında #44 plan onayı ve ek kararlar ile WBS-3 oturum notlarında kullanıcıya atfedilen build, test, commit ve PR işlemleri bulunur. #44'te izinle YZ tarafından çalıştırılan build, aynı kayıtta ayrıca belirtilmiştir. CRS uygulama kodunda satır düzeyinde insan düzeltmesi doğrulanamadı. #43'ün 20 Kasım bölümünün oturum kaydı eksik olduğu için araç, düzeltme turları ve insan müdahalesi ayrıştırılamıyor. [WBS-3 §1.3, §2.3 ve efor kaydı](../WBS-3-gelistirme.md)

## WBS-5 karşılaştırma durumu

- **Eski sistem gözlemleri:** T-CRS-01–07, Moodle 5.3.1'deki temel ders ve kayıt senaryoları için geçmiş referans sonuçlarıdır. Aynı senaryolar 06.12.2026'da Seray tarafından iki sistemde yeniden koşuldu (aşağıda). [WBS-2 §3.2](../WBS-2-tasarim.md)
- **Yeni sistem kanıtı:** Yukarıdaki test kaynakları ve izlenebilirlikteki tarihsel koşular, yeni uygulamanın kendi kapsamındaki kanıtlardır. Test kaynağının varlığı güncel main'de başarılı koşu kanıtı sayılmaz. Gerçek yedekleme/geri yükleme yürütücüsüyle uçtan uca doğrulama eksik. [CRS izlenebilirliği][trace]
- **WBS-5 karşılaştırması tamamlandı (Seray, 06.12.2026):** T-CRS-01–07 aynı örnek veri ve rollerle iki sistemde koşuldu; 7/7 **Aynı** (Moodle `cfe123f2`, yeni sistem `565aa5a`). K sınıfı dört senaryo (01, 02, 03, 06) K1'e 4/4 girdi. D sınıfı 04, 05 ve 07 hata düzeltmesini ölçmediği için K2'ye sayılmadı. Kategori silme ve görünürlük farkları, modüller arası arka plan temizliği, çoklu kayıt yöntemi ve kayıt tarihi güncellemesi bu karşılaştırmanın kapsamında değildir. [WBS-5 §3](../WBS-5-karsilastirmali-test.md#3-crs-karşılaştırmalı-testleri-seray) · [Kanıt](../../ortam/testler/karsilastirma/evidence/t-crs-01-07/tablo.md)

**YZ çalışma kaydı (03.12.2026):** Codex ile önceki analiz derlendi, sabit PHP ve şema satırları ile mevcut C# ve test kanıtları kontrol edildi. Bu belge hazırlanırken build veya test çalıştırılmadı. Ayrıntılı süre ölçülmedi.

[m-create]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/course/lib.php#L1774
[m-update]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/course/lib.php#L1925
[m-course]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L70
[m-section]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L382
[m-context]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L1201
[m-cat-create]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/course/classes/category.php#L455
[m-cat-update]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/course/classes/category.php#L567
[m-cat-delete]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/course/classes/category.php#L2020
[m-cat-move]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/course/classes/category.php#L2186
[m-cat-hide]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/course/classes/category.php#L2463
[m-cat-show]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/course/classes/category.php#L2521
[m-cat]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L123
[m-delete]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/moodlelib.php#L4470
[m-clean]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/moodlelib.php#L4594
[m-enrol]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/enrollib.php#L2113
[m-enrol-update]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/enrollib.php#L2215
[m-unenrol]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/enrollib.php#L2295
[m-method]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L255
[m-ue]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L302
[m-ue-index]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L321
[m-role]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L1304
[api]: ../../src/Moodle.Api/Courses/CrsEndpoints.cs
[service]: ../../src/Moodle.Infrastructure/Courses/CrsService.cs
[db]: ../../src/Moodle.Infrastructure/Courses/CrsDbContext.cs
[trace]: ../izlenebilirlik.md
[endpoint-tests]: ../../tests/Moodle.IntegrationTests/CrsEndpointTests.cs
[m-tests]: ../../tests/Moodle.UnitTests/CrsMRequirementTests.cs
