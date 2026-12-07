# WBS-5 GRD eski–yeni karşılaştırması

**03.12.2026 · Ayrıntılı çalışma kaydı.** Bu kayıt ortak WBS-5 şablonundan önce hazırlandı. Özet ve 05.12.2026 ortak çatı koşusu: [WBS-5 §5](WBS-5-karsilastirmali-test.md#5-grd-karşılaştırmalı-testleri-sinem).

## Revizyon ve ortam

- **Moodle:** `cfe123f26fc7071981fe949cb16cd5a08a8234f1` (5.3.1). Docker kaynak bağında Git ile doğrulandı. Mevcut Moodle girişi `http://localhost:8000/login/index.php` HTTP 200 döndürdü.
- **Yeni sistem:** Kaynak ve otomatik test revizyonu `cf1a66ab1b8c05b572822f83cdadefbd37d93640`. Mevcut ve izole .NET HTTP koşuları, Docker imaj kimliği `sha256:689979cdae822ac42768e090c03caed37fc451cfecc9aa7c5dc884a2fd54bb4f` ile yapıldı. Bu yerel imajın kaynak commit'i ayrıca doğrulanmadı. Mevcut `http://localhost:8080/api/v1/health` ve izole `http://localhost:8185/api/v1/health` HTTP 200 döndürdü.
- **Mevcut kayıtlar:** İki uygulamada SENG101 ve ortak roller görüldü. Moodle'da Ödev 1 ve altı gönderilmiş teslim vardı. Mevcut .NET veritabanında SENG101 altında Vize, Final ve Proje vardı. Ödev 1 karşılaştırması bu kayıtlarda yürütülmedi.
- **İzolasyon:** `wbs5-grd-postgres` için ayrı geçici veri alanı kullanıldı. `grd_lab` sentetik seed ile hazırlandı. `grd_moodle` eski veritabanının bağımsız kopyasıdır. Geçici Moodle kaynak bağı salt okunur kullanıldı. Karşılaştırma yazmaları yalnızca bu iki veritabanına yapıldı. Mevcut veri birimleri silinmedi veya sıfırlanmadı.
- **Ortak başlangıç verisi:** SENG101, SENG101 Ödev 1, 0–100 not kalemi, `ogretmen1` düzenleyici öğretmen, `ogrenci1`–`ogrenci4` öğrenci. Ödev ve kullanıcılar adlarıyla eşleştirildi. T-GRD-01/04 için izole .NET verisinde `ogrenci5`, deneme 0 kullanıldı. Moodle tarihsel Behat sınır testi ayrı sayısal ödev kullanır.

## Sonuçlar

Aşağıdaki satırlarda eski ve yeni revizyonlar yukarıdaki ortam kaydına göre değerlendirilir. Moodle geçmiş koşuları yeni birer koşu olarak sayılmadı. .NET kaynak testleri ve Docker HTTP gözlemleri ayrı kanıt türleridir.

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-GRD-01**. Deneme 0 için 100. Kilitli 85, elle değiştirilmiş 72 ve normal 90 için 88 denemesi. | 100 doğru denemede kaydolur ve rapora aktarılır. Korunan değerler kalır, normal değer 88 olur. | **Tarihsel:** Form ve raporda 100, deneme 0 eşleşmesi, 85/72 koruması ve 90→88 aktarımı. [Deneme kaydı][attempt] · [Koruma kaydı][protection] | İzole Docker'da 100 aynı denemede kaydoldu ve öğrenci raporuna aktarıldı. Geçici veritabanında 85, 72, 88 ve 100 doğrulandı. Kaynak entegrasyon testleri korunan yazmada 409 doğruladı. [HTTP/fixture kaydı][live] · [Entegrasyon TRX][integration] | Nihai değer uyumlu. Yeni API, korunan yazmayı çatışma olarak reddeder. Canlı birleştirilmiş kontrolün ilk çalıştırıcısı sayıları ondalık metin olarak kıyasladığı için durdu. Kalıcı değerler ardından sayısal olarak doğrulandı. |
| **T-GRD-02**. Öğrenci 1, görünür 85, ardından gizli puan ve gizli kalem. | Kendi görünür puanı okunur. Gizli değer açıklanmaz. | **Tarihsel:** Kendi 85 puanı, gizli not ve kalem için 4/4 Behat senaryosu. [İzin günlüğü][permissions] · [Gizli notlar][hidden] | İzole HTTP kontrolünde 85 görünür. Gizli puan boş döndü. Gizli kalem listeden çıkarıldı. [HTTP/fixture kaydı][live] | Moodle'da satır görünümü rapor ayarına bağlı. Yeni sistem gizli kalemi çıkarıyor. |
| **T-GRD-03**. Öğretmen not defteri, Ödev 1 ve öğrenci kapsamı. | İzinli öğrenciler ve ders kalemi görünür. Öğretmen ve asistan öğrenci satırı olarak listelenmez. | **Tarihsel:** Ödev kalemi ve izinli öğrenci satırı görüldü. Tarihsel HTTP kontrolü öğretmen/asistan satırı yokluğunu ayrıca kanıtlamıyor. [İzin günlüğü][permissions] | Ödev 1 ve on öğrenci dönüyor. JSON ayrıca `ogretmen1` ve `asistan1` satırlarını döndürdü (12 satır, kimlikler 2, 4 ve 6–15). [Canlı kalan kontroller][remaining] · [Not defteri sorgusu][grd] · [CRS kayıt sorgusu][crs] | **Öğrenci kapsamı farkı.** Yeni sorgu aktif ders kayıtlarını rol filtresi olmadan alıyor. Öğrenciye özel kabul ölçütü sağlanmadı. Moodle rol filtresinin sonucu tarihsel kayıttan çıkarılamaz. |
| **T-GRD-04**. Korumasız ayrı notta sırayla 0, −1, 100, 101. | 0 ve 100 kaydedilir. Geçersiz puandan sonra son değer korunur. | **Tarihsel:** 1/1 senaryo, 33/33 adım. Formda 0.00 ve 100.00 korundu. [Puan sınırı günlüğü][grading] | İzole HTTP kontrolü: 0 ve 100 için 200, −1 ve 101 için 422. Ardından okunan değerler 0 ve 100. [Canlı kalan kontroller][remaining] | Sonuç uyumlu. Moodle form hatası gösterir, yeni API 422 döndürür. |
| **T-GRD-05**. Öğrenci 1 oturumuyla öğrenci 2'nin raporu. | Başka öğrenciye ait not verisi dönmez. | **Tarihsel:** Hata ayıklama kapalıyken 404 ve not tablosu yok. [İzin günlüğü][permissions] | İzole API'de `my-grades?learnerId=7` 400. Entegrasyon koşusu ret yanıtının not içermediğini de denetledi. [Canlı kalan kontroller][remaining] · [Entegrasyon TRX][integration] | Koruma sonucu uyumlu. HTTP kodu ürün sözleşmesine göre farklı. |
| **T-GRD-06**. Aynı kalemde normal 90, yalnız kilitli 85, yalnız elle değiştirilmiş 72 ve birleşik 55. Öğrenci defter erişimini dener. | Uygun simgeler ayrı ve birlikte anlaşılır. Renk dışında anlam ve erişilebilir metin bulunur. Öğrenciye not defteri verilmez. | **Moodle tarayıcı kontrolü başarılı.** İzole kopyada normal hücrede simge yok, kilitlide kilit, elle değiştirilmişte kalem simgesi, birleşik hücrede ikisi birden var. Gri tonlamada da ayrım korunuyor. Öğrenci not defterinde izin hatası aldı. [Tarayıcı kaydı][mdl06] · [Ekran görüntüsü][mdl06png] · [Kilit][locking] · [Elle değiştirme][override] | **.NET manuel kabulü başarılı.** Chrome'da dört durum, renk dışı şekil ayrımı, birleşik hücrenin erişilebilirlik adı ve öğrenci erişim reddi doğrulandı. Otomatik API ve bileşen kanıtları da mevcut. [Canlı kalan kontroller][remaining] · [Bileşen TRX][unit] | **Eski–yeni kabulü başarılı.** Görsel ayrım ve öğrenci reddi iki sistemde uyumlu. Moodle'da elle değiştirilmiş hücrenin erişilebilir adı yalnız “Overridden”; puan ve kilit bilgisi hücre adında yok, kilit alt görselde okunuyor. Yeni sistemde birleşik hücre adı iki durumu birlikte içeriyor. |

**Yeni otomatik koşular:** `GrdBlazorTests | GrdValidationTests` 52/52, `GrdGradeEndpointTests | GrdReportEndpointTests` 69/69. İki koşuda da başarısız ve atlanan test yok. Entegrasyon koşusu kendi geçici PostgreSQL container'ını kullandı. [Bileşen TRX][unit] · [Entegrasyon TRX][integration]

## T-GRD-03 kök neden ve düzeltme kaydı

Düzeltme öncesinde `GrdService.GetGradebookAsync`, `IEnrolmentQuery.ListEnrolledUserIdsAsync` sonucunu doğrudan sayfalıyordu. `CrsService.ListEnrolledUserIdsAsync` ders, askı durumu ve tarih aralığına göre filtreler. Rol koşulu bulunmadığından `EditingTeacher` ve `Teacher` kayıtları da not defterine geliyordu. İstek sahibinin `grade.viewall` denetimi not defterine giriş yetkisini kontrol eder. [Not defteri sorgusu][grd] · [CRS kayıt sorgusu][crs] · [GRD API](../src/Moodle.Api/Grading/GrdEndpoints.cs)

`GrdApiFixture` gerçek `IEnrolmentQuery` kaydını bir test ikiziyle değiştiriyor. T-GRD-03 testi `SetEnrolledLearners(courseId, 5, 3, 4)` ile öğrenci kimliklerini baştan veriyor. Derse kayıtlı olmayan 99 numaralı kullanıcı dışlanıyor, ancak aynı derse etkin kayıtlı öğretmen ve asistan fikstüre eklenmiyor. Sayfalama testi de önceden belirlenmiş kimlik listesiyle çalışıyor. Blazor testi hazır API yanıtını gösterdiği için üretim CRS sorgusunu yürütmüyor. [GRD API fikstürü](../tests/Moodle.IntegrationTests/GrdApiFixture.cs) · [GRD rapor testleri](../tests/Moodle.IntegrationTests/GrdReportEndpointTests.cs)

`GetGradebookAsync` artık `IAssignmentLearnerQuery.ListRequiredLearnerIdsAsync` sorgusunu kullanıyor. `CrsService` bu sorguda tarih ve askı kurallarına ek olarak `Role == "Student"` koşulunu sayfalama öncesi uygular. Genel kayıt sorgusu ve öğretmenin not defteri erişim kuralı mevcut sözleşmesini korur. [Gerçek CRS regresyon testi](../tests/Moodle.IntegrationTests/GrdRealCrsGradebookTests.cs) aynı dersteki etkin öğrenci, öğretmen ve asistan kayıtlarına askıdaki ve gelecekte başlayacak öğrenci kayıtlarını ekler. Öğretmen oturumunda birer satırlık iki sayfa ve doğru imleçleri doğrular.

**İlk başarısızlık:** Yukarıdaki tarihsel canlı koşu 12 satırda öğretmen ve asistanı gösterdi. Yeni regresyon testi de düzeltme öncesi ikinci öğrenci sayfasından sonra beklenmedik bir imleç dönmesi nedeniyle başarısız oldu. [Düzeltme öncesi TRX](../TestResults/t-grd-03-before.trx)

**Düzeltme sonrası, 03.12.2026:** `cf1a66a` tabanı üzerindeki çalışma ağacıyla yeni regresyon testi geçti. İlgili entegrasyon koşusu 80/80, birim ve bileşen koşusu 79/79 başarılı oldu. İki koşuda da başarısız ve atlanan test yok. [Entegrasyon TRX](../TestResults/t-grd-03-after-integration.trx) · [Birim TRX](../TestResults/t-grd-03-after-unit.trx)

Aynı sentetik SENG101 verisinin ayrı veritabanı kopyasıyla çalışan güncellenmiş .NET uygulamasında öğretmen Ödev 1'i ve yalnızca 10 öğrenci satırını gördü. `limit=4` ile sayfalar `6–9`, `10–13` ve `14–15`, sonraki sayfa imleçleri sırasıyla `9`, `13` ve `null` döndü. Öğretmen (2) ve asistan (4) listelenmedi. Yeni sistemde T-GRD-03 öğrenci kapsamı ve sayfalama düzeltmesi doğrulandı. Moodle karşılığı bu turda yeniden çalıştırılmadı. [İzole .NET doğrulaması](../TestResults/t-grd-03-after-live.log)

## 05.12.2026 ortak çatı koşusu

T-GRD-03 ve T-GRD-05 [ortak karşılaştırma çatısına](../ortam/testler/karsilastirma/README.md) eklendi ve iki sistemde yeniden çalıştırıldı. Moodle `localhost:8000` üzerinde çalıştı ve yalnızca GET yapıldı. Yeni sistem `0651a2a` HEAD'inden derlendi ve ayrı Compose projesinde temiz örnek veriyle (`localhost:8187`) çalıştı. Ortam ayrıntıları: [WBS-5 §5.1](WBS-5-karsilastirmali-test.md#51-revizyon-ve-ortam).

- **T-GRD-03, Fark (kalem):** Öğrenci kapsamı uyumlu: yeni sistem yalnızca 10 etkin öğrenciyi döndürdü, öğretmen ve asistan yoktu. Ancak yeni sistemin not defterinde hiç kalem yoktu, Moodle ise Ödev 1'i gösterdi. Kök neden: yeni sistemde not kalemi ödevin ilk puan kaydında oluşturuluyor. [Kanıt](../ortam/testler/karsilastirma/evidence/t-grd-03/tablo.md)
- **T-GRD-05, Aynı:** Moodle “Cannot view grades.” ve “View grader report” izin hatası verdi (HTTP 500, DEBUG_DEVELOPER). Yeni sistem `learner_selection_not_allowed` (400) ve `forbidden` (403) döndürdü. İki sistemde de başka öğrencinin not verisi dönmedi. [Kanıt](../ortam/testler/karsilastirma/evidence/t-grd-05/tablo.md)
- **T-GRD-01, T-GRD-02, T-GRD-04, Aynı (ikinci koşu):** Bu üç senaryo Moodle'a yazdığı için izole Moodle kopyasında (`localhost:8188`) çalıştırıldı. Yeni sistem `8f25023` HEAD'inden derlendi ve ayrı bir Compose projesinde (`localhost:8189`) çalıştı. Puanlar, sınırlar, kilit ve elle değiştirme koruması ve gizleme iki sistemde de beklenene uydu. Ret biçimleri farklı. Değişiklikler iki sistemde de geri alındı. Bu koşu 03.12'deki tarihsel Moodle kanıtlarının yerine yeni koşu kanıtı sağlar. Ayrıntı: [WBS-5 §5](WBS-5-karsilastirmali-test.md#52-sonuçlar) · [T-GRD-01](../ortam/testler/karsilastirma/evidence/t-grd-01/tablo.md) · [T-GRD-02](../ortam/testler/karsilastirma/evidence/t-grd-02/tablo.md) · [T-GRD-04](../ortam/testler/karsilastirma/evidence/t-grd-04/tablo.md)

## T-GRD-03 kalem bulgusu: kök neden ve önerilen düzeltme

**Durum (07.12.2026): teknik düzeltme hazır, kabul açık.** Teknik düzeltme `sinem/grd-item-provisioner` dalında. Ayrıntılar aşağıdaki "Uygulanan teknik düzeltme" alt bölümündedir. Düzeltme henüz main'e alınmadı. T-GRD-03 karşılaştırma çatısında yeniden koşulmadı; bu yüzden bulgu kapatılmış sayılmaz. Karşılaştırmayı ve GRD kabul güncellemesini Zehra yapacak. Aşağıdaki ilk maddeler 05.12'deki analiz ve öneridir.

- **Gereksinim:** GRD-FR-03, "İzinli öğrenciler ve dersin not kalemleri görüntülenir" ([WBS-1 §4.5](WBS-1-analiz.md)). [WBS-2 §3.5.1](WBS-2-tasarim.md) kişisel rapor için de aynı kuralı koyar: politika satıra izin veriyorsa kalem adı ve boş puan gösterilir. Bu nedenle bulgu GRD-FR-02'yi de etkiler. Puanlanmamış ödevin satırı öğrencinin `my-grades` yanıtında da yoktur. T-GRD-02 bunu göstermez, çünkü senaryo önce 85 puanı yazar. GRD-BR-01, puanın kaleme aktarılmasını tanımlar; kalemin ne zaman oluşacağını tanımlamaz.
- **ASG–GRD ilişkisi:** Ödev ASG'ye aittir (`asg_*`). GRD, ödevi yalnızca `IAssignmentQuery.FindAsync` ile tek ödev olarak okur. Dersin ödevlerini listeleyen bir arayüz de, ödev oluşturulduğunda GRD'ye haber veren bir arayüz de yoktur. `AssignmentService.CreateAsync` yalnızca ödevi kaydeder. Ödevde puan aralığı alanı bulunmaz; GRD varsayılan 0–100'ü kullanır.
- **Kök neden:** `GrdService.SaveAssignmentGradeAsync`, `grd_items` satırını ödevin ilk puan kaydında oluşturur. `GetGradebookAsync` ve `GetMyGradesAsync`, sütunları yalnızca var olan `grd_items` satırlarından okur (`ReportableItemsAsync`). Puanlanmamış ödevin kalemi bu yüzden hiç oluşmaz. Moodle ise kalemi ödev oluşturulurken açar: `assign::add_instance` → `update_gradebook(false, …)` (`mod/assign/locallib.php:904`) → `assign_grade_item_update` (`mod/assign/lib.php:1011`).
- **Önerilen asgari düzeltme:** Moodle'daki gibi kalemi ödev oluşturulduğunda açmak. Bu düzeltmenin sahipliği GRD'de kalır.
  1. Application'a GRD'nin uyguladığı bir arayüz eklenir, örneğin `IGradeItemProvisioner.EnsureAssignmentItemAsync(assignmentId, courseId, title)`. İşlem idempotenttir; ödev başına tek kalem kuralını mevcut benzersiz indeks korur.
  2. `GrdService`, kalem oluşturmayı bu yönteme taşır. `SaveAssignmentGradeAsync` aynı yöntemi kullanmaya devam eder; böylece kalemi olmayan eski veride de çalışır.
  3. ASG'nin `AssignmentService.CreateAsync` yöntemi, ödev kaydından sonra bu arayüzü çağırır. ASG ile GRD ayrı `DbContext` kullandığı için iki kayıt tek işlemde değildir. Puan kaydındaki idempotent yedek, yarım kalan bir oluşturmayı ilk puanda tamamlar.
  4. Var olan ödevler için bir geri doldurma gerekir: ASG örnek verisinden sonra çalışan bir GRD tohum katkısı (`Order` > 40) ya da tek seferlik bir başlangıç adımı.
- **Alternatif:** Okuma anında birleştirmek, yani `IAssignmentQuery`'ye ders ödevlerini listeleyen bir yöntem eklemek ve kalemi olmayan ödevleri not defterinde sanal sütun olarak göstermek. Bu yol ASG'nin yazma akışına dokunmaz. Ancak sanal sütunun `ItemId` değeri yoktur, `GradebookItem` ve `MyGradeRow` sözleşmesi buna göre değişmek zorunda kalır. Bu nedenle önerilmez.
- **Etkilenecek dosyalar (öneri):** `src/Moodle.Application/Abstractions/` altında yeni arayüz; `src/Moodle.Infrastructure/Grading/GrdService.cs`; `src/Moodle.Application/Assignments/AssignmentService.cs` (ASG modülü; modül sahibiyle koordinasyon gerekir); `src/Moodle.Infrastructure/DependencyInjection.cs`; geri doldurma için yeni bir GRD tohum katkısı. Testler: ödevi API ile oluşturduktan sonra not defterinde boş hücreli sütunun ve `my-grades` satırının (puan `null`) göründüğünü doğrulayan entegrasyon testi; `GrdApiFixture` ve ASG testlerinde arayüzün sahte uygulaması; düzeltmeden sonra T-GRD-03'ün çatıda yeniden koşusu.

### Uygulanan teknik düzeltme (07.12.2026)

Ekip kararları:
- İrem ve Zehra ASG–GRD ortak transaction'ını onayladı.
- Aslı Ceren listeleme sözleşmesini ve idempotent backfill'i onayladı.

Bu kararlarla yukarıdaki önerinin 3. adımı değişti: kalem artık ödevle **aynı transaction'da** açılıyor. Kalem açılamazsa ödev de oluşmuyor. İlk puan kaydındaki yedek oluşturma (`GrdService.SaveAssignmentGradeAsync`) korunuyor.

- **Ortak transaction sözleşmesi:**
  - Yeni aşırı yükleme `IGradeItemProvisioner.EnsureAssignmentItemAsync(assignmentId, courseId, title, DbTransaction)`. GRD bağlamı çağıranın bağlantısı üzerinde kurulur ve `UseTransactionAsync` ile bu transaction'a katılır. Commit ya da rollback çağıranındır.
  - `AssignmentStore.AddAsync` önce ödevi yazar (commit etmez), sonra bu yöntemi çağırır. Hata olursa ödev de geri alınır.
  - ASG yazma çiti ile GRD ders kilidi aynı danışma kilididir (`'ASGC'`, ders). Kilit aynı oturumda yeniden alınır; ayrı bağlantıda beklenmez, kilit sırası değişmez.
  - Var olan kalem, not, puan sınırı ve kalem bilgilerine (metadata) yazılmaz.
  - Kalem açılamazsa hata kodları ve durumları şöyledir:

    | Durum | HTTP | Kod |
    | --- | --- | --- |
    | Bilinmeyen ya da silinmiş ders | 404 | `not_found` |
    | Kalem başka derse bağlı | 409 | `grade_item_course_mismatch` |
    | Geçersiz girdi | 422 | `invalid_assignment`, `invalid_course`, `validation_failed` |
    | ASG ve GRD aynı veritabanında değil | 503 | `grade_item_transaction_unavailable` |

  - Ödev güncelleme ve silme bu düzeltmenin kapsamı dışındadır.
- **Bağlantı yapılandırması eşitliği:**
  - ASG ile GRD'nin bağlantı dizelerinde host, port, veritabanı ve kullanıcı adı aynı olmalıdır. Eşit değilse hiçbir şey yazılmaz ve ödev oluşturma 503 döner. İleti bağlantı dizesini, sunucu adını ya da parolayı içermez.
  - Bağlantıların kaynağı: ASG bağlantısı `ConnectionStrings:Default` değerinden gelir. GRD bağlantısı önce `GRD_CONNECTION_STRING`, yoksa `ConnectionStrings__Default` değerinden gelir.
  - Docker Compose iki modüle de aynı `ConnectionStrings__Default` değerini verir. `GRD_CONNECTION_STRING` ayrı bir veritabanına ayarlanırsa ödev oluşturulamaz.
  - Host karşılaştırması büyük/küçük harfe duyarsızdır, ama ad çözümlemesi yapılmaz: `localhost` ile `127.0.0.1` farklı sayılır.
  - GRD bağlantısı yapılandırılmamışsa da (S2068 düzeltmesi #146 ile `GrdDatabaseConfiguration.Configure` bağlantı dizesiz kayıt yapar) aynı 503 verilir; ödev yazılmaz. Bunu `AsgGrdCreateTransactionTests.Unconfigured_grd_connection_is_rejected_with_503_and_writes_nothing` sınar.
- **Seed kayıtları backfill ister:** ASG örnek verisi ödevleri doğrudan `MoodleDbContext` ile yazar, `AssignmentStore.AddAsync` kullanmaz. Bu yollar `AsgSampleSeedContributor` ve `AsgSeed.ApplyAsync`'tir. Bu ödevlerin kalemi ilk puan kaydında ya da `GrdItemBackfill` ile açılır.
  - Uygulamada backfill'i kendiliğinden çalıştıran bir başlangıç adımı yoktur.
  - Aktarılan veride backfill, `grd.item_backfill` aktarım adımıdır.
- **Backfill (`GrdItemBackfill`, aktarım adımı `grd.item_backfill`):**
  - İdempotenttir ve kalemi olan ödeve yazmaz. Kimliğe göre artan sayfalarla ilerler (`IAssignmentQuery.ListAsync`).
  - Sonuç alanlarının anlamı:
    - `Created`: bu çalışmanın açtığı kalemler.
    - `CreatedConcurrently`: eşzamanlı bir not girişinin açtığı kalemler. Bunlar adım raporunda `Skipped` olarak sayılır.
  - Dry-run gerçek çalıştırmayla aynı ön kontrolleri yapar ve aynı sayıları verir. Hata alan ödevler raporlanır, adım `Failed` olur. Açılan kalemler geri alınmaz; yeniden çalıştırma eksikleri tamamlar.
  - Bağlı aktarım adımı başarısız olursa backfill atlanır (`SkippedDependency`).
- **#105 entegrasyon noktası:** Adım henüz aktarım aracına kaydedilmedi. Kayıt, Aslı Ceren'in açık PR #105'inin değiştirdiği `src/Moodle.Migration/Program.cs` dosyasına yapılacak:
  - `if (withAsg)` bloğunda `AddAsgGrdFileMigration(...)` çağrısından sonra `services.AddGrdItemBackfillMigration(target, "asg.grd_file")` eklenmeli. Böylece adım ASG/GRD aktarımından sonra çalışır, o başarısızsa atlanır.
  - `--only` ile adım seçiliyorsa listeye `grd.item_backfill` da yazılmalıdır.
- **Bilinen sınır:** `IAssignmentStore.ListPageAsync` varsayılan gövdeli bir arayüz yöntemi olarak kaldı (ekip kararı: abstract yapılmadı). Gerçeklemeyen bir depo derlemede yakalanmaz. Çalışırken `NotSupportedException` verir ve adım `Failed` olur; boş sonuçla sessizce başarılı olmaz. Bunu birim testleri sınar.
- **Testler:**
  - `AsgGrdCreateTransactionTests` (gerçek PostgreSQL) şunları sınar:
    - atomik oluşturma ve rollback;
    - bağlantı uyuşmazlığı;
    - eşzamanlı oluşturma, not girişi ve backfill'de kilitlenme ve mükerrer kalem olmaması;
    - ders silmeyle yarış;
    - var olan notların korunması.
  - Backfill ve provisioner'ı ayrıca `GrdItemBackfillTests`, `GrdItemProvisionerTests` ve `GrdItemBackfillUnitTests` sınar. API yolunu `AssignmentApiTests.T_GRD_03_*` sınar.

## T-GRD-06 tarayıcı kontrolü

**.NET manuel kabulü başarılı (03.12.2026).** Sinem'in ekran görüntüleriyle doğruladığını bildirdiği kontrol, izole `localhost:8185` ortamındaki SENG101 Ödev 1 not defterinde yapıldı.

| Satır | Puan | Gözlenen durum |
| --- | --- | --- |
| Öğrenci #6 | 85 | Yalnız kilitli göstergesi |
| Öğrenci #7 | 72 | Yalnız elle değiştirilmiş göstergesi |
| Öğrenci #8 | 90 | Normal, koruma göstergesi yok |
| Öğrenci #9 | 55 | İki gösterge aynı hücrede |

Göstergeler renk dışında şekilleriyle de ayırt edildi. Chrome Accessibility panelinde Öğrenci #9 hücresinin erişilebilirlik adı hem “Kilitli” hem “Elle değiştirilmiş” açıklamasını içeriyordu. `ogrenci1` ile öğretmen not defterine erişim engellendi ve “Bu notları görüntüleme veya düzenleme yetkiniz yok.” mesajı gösterildi. Başka öğrencilerin notları görüntülenmedi. Ekran görüntüleri repo dosyası olarak eklenmedi.

**Moodle tarayıcı kontrolü başarılı (03.12.2026).** İzole Moodle kopyası `http://localhost:8186` (`grd_moodle`, hata ayıklama kapalı) headless Chrome ile, `ogretmen1` ve `ogrenci1` için ayrı çerez kaplarında açıldı. Notlandırıcı raporunu kapatan kullanıcı turu atlandı. Kontrol, sayfanın yorumlanmış DOM'u, erişilebilirlik ağacı ve ekran görüntüleriyle yapıldı. İnsan gözüyle yapılan bir manuel kontrol değildir.

| Öğrenci | Puan | Görünen gösterge | Hücrenin erişilebilir adı | Alt görsel adları |
| --- | --- | --- | --- | --- |
| `ogrenci3` | 90.00 | Yok | “90.00 Cell actions” | — |
| `ogrenci1` | 85.00 | Kilit simgesi | “85.00 Cell actions Locked” | Locked |
| `ogrenci2` | 72.00 | Kalem simgesi | “Overridden” | Overridden |
| `ogrenci4` | 55.00 | Kilit ve kalem simgesi | “Overridden” | Locked, Overridden |

Dört hücrenin arka plan rengi aynı. Ayrım yalnızca simge şekliyle yapılıyor ve gri tonlamalı görüntüde de korunuyor. Elle değiştirilmiş hücrelerde `<td aria-label="Overridden">` hücre içeriğinin yerini alıyor. Bu yüzden hücre düzeyinde puan ve birleşik hücredeki kilit bilgisi okunmuyor; kilit yalnızca alt görselin adında var. `ogrenci1`, öğretmen not defterini doğrudan açınca “Sorry, but you do not currently have permissions to do that (View grader report).” mesajını aldı. Not tablosu ve diğer öğrencilerin puanları sunulmadı. HTTP isteği `404` döndü. [Tarayıcı kaydı][mdl06] · [Öğretmen görünümü][mdl06png] · [Gri tonlama][mdl06gray] · [Öğrenci reddi][mdl06student]

**Karşılaştırma.** İki sistem dört durumu renk dışı simgelerle ayırıyor ve öğrenciye not defterini vermiyor. Birleşik durumun erişilebilir adında yeni sistem eski sistemden daha eksiksiz. T-GRD-06 eski–yeni kabulü başarılı.

**Önceki erişim sorunu.** Kopyanın ilk çalıştırmalarında giriş yönlendirme döngüsüne girmiş, Apache ile tekrarda zaman aşımına uğramıştı. Bu denemelerin hiçbiri kopyanın günlüğüne giriş olayı bırakmadı. Şu anda kopya ayrı `wwwroot`, ayrı oturum çerezi (`MoodleSessionWBS5GRD`) ve ayrı veri diziniyle çalışıyor; curl ve tarayıcı girişleri başarılı. En olası neden, `8000` ve `8186` portlarının aynı `MoodleSession` çerezini paylaşmasıdır. İlk yapılandırma ve Apache günlükleri saklanmadığından bu neden kesin doğrulanamadı. Zaman aşımı yeniden üretilemedi. Asıl `8000` ortamı bu kontrolde kullanılmadı. Kopyanın geçici PostgreSQL veri alanı container yaşam döngüsüne bağlıdır.

[attempt]: ../ortam/testler/asg-grd/evidence/final-check/grade-attempt.log
[protection]: ../ortam/testler/asg-grd/evidence/final-check/grade-protection.log
[permissions]: ../ortam/testler/asg-grd/evidence/final-check/production-permissions.log
[hidden]: ../ortam/testler/asg-grd/evidence/final-check/hidden_grades.log
[grading]: ../ortam/testler/asg-grd/evidence/final-check/grading.log
[locking]: ../ortam/testler/asg-grd/evidence/final-check/locking.log
[override]: ../ortam/testler/asg-grd/evidence/final-check/grade_override.log
[grd]: ../src/Moodle.Infrastructure/Grading/GrdService.cs
[crs]: ../src/Moodle.Infrastructure/Courses/CrsService.cs
[live]: ../TestResults/wbs5-grd-modern-fixture.log
[remaining]: ../TestResults/wbs5-grd-modern-remaining.log
[integration]: ../TestResults/wbs5-grd-integration.trx
[unit]: ../TestResults/wbs5-grd-unit.trx
[mdl06]: ../ortam/testler/legacy-comparison/evidence/t-grd-06-moodle.json
[mdl06png]: ../ortam/testler/legacy-comparison/evidence/t-grd-06-moodle-ogretmen.png
[mdl06gray]: ../ortam/testler/legacy-comparison/evidence/t-grd-06-moodle-ogretmen-gri.png
[mdl06student]: ../ortam/testler/legacy-comparison/evidence/t-grd-06-moodle-ogrenci.png
