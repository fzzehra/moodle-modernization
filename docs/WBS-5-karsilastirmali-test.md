# WBS-5 Eski ve Yeni Sistemin Karşılaştırmalı Testi

Bu iş paketi eski Moodle'a (5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1`) ve yeni sisteme aynı girdileri verir: normal kullanım, sınır değer, hatalı girdi ve yetkisiz işlem. Çıktı, veri değişikliği ve erişim kararı karşılaştırılır. Yeni işlevler (ADV, PLAN) kabul kriterleriyle test edilir. Kapsam ve sahipler WBS-4–7 iş bölümüne (01.12.2026) göredir. Bağımsız doğrulama için herkes başkasının yazdığı modülü test eder.

Herkes yalnızca kendi bölümünü düzenler. Test kimlikleri (T-AUTH-01 gibi) [WBS-1](WBS-1-analiz.md) test senaryolarından gelir ve değiştirilmez. Sonuçlar [izlenebilirlik.md](izlenebilirlik.md) içinde ilgili satırın "Yeni sonuç" sütununa da işlenir; K1–K3 oranları bu belgedeki sonuçlardan hesaplanır ([WBS-1 §6](WBS-1-analiz.md)).

## 1. Yöntem

Yöntem, [WBS-5 GRD karşılaştırmasında](wbs5-grd-karsilastirma.md) kullanılan yapıyı izler.

- **Revizyon ve ortam:** Her bölüm Moodle revizyonunu, yeni sistemin 40 karakterlik commit'ini, ortamı (izole veritabanı, Docker imajı vb.) ve ortak başlangıç verisini yazar. Eski Moodle veritabanına yalnızca okumak için bağlanılır; yazma gerektiren senaryolar izole kopyada çalıştırılır.
- **Senaryo türleri:** normal kullanım, sınır değer, hatalı girdi, yetkisiz işlem.
- **Karşılaştırılanlar:** çıktı (sayfa/yanıt içeriği), veri değişikliği (tablo durumu), erişim kararı (izin veya ret). HTTP kodlarının ve tablo yapılarının birebir aynı olması beklenmez; kullanıcı açısından sonuç karşılaştırılır.
- **Kanıt türleri:**
  - **Tarihsel:** daha önce kaydedilmiş koşu; yeni koşu sayılmaz.
  - **Yeni koşu:** bu karşılaştırma için çalıştırılan koşu; tarih ve revizyonla yazılır.
  - **Kaynak testi:** testin depoda bulunması; başarılı koşu kanıtı sayılmaz.
- **Durum:** Aynı (K sınıfında beklenen), Düzeldi (D sınıfında beklenen: eskide kalır, yenide geçer), Fark (bilinçli sadeleştirme ya da hata; açıklanır), Bekliyor.
- **Ortak çatı:** [Karşılaştırmalı test çatısı](../ortam/testler/karsilastirma/README.md) aynı senaryoyu iki sistemde çalıştırır, her denemeyi aynı alanlarla kaydeder ve aşağıdaki tablo satırını üretir. Örnek: [T-AUTH-02 kanıtı](../ortam/testler/karsilastirma/evidence/t-auth-02/tablo.md).

Her modül bölümündeki sonuç tablosu:

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

## 2. AUTH karşılaştırmalı testleri (Fatma Zehra)

T-AUTH-\*.

### 2.1 Revizyon ve ortam

_Doldurulacak._

### 2.2 Sonuçlar

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

### 2.3 Bulgular

_Doldurulacak._

## 3. CRS karşılaştırmalı testleri (Seray)

T-CRS-\*. Tek kayıt yöntemi sadeleştirmesinden doğan farklar bulgu olarak yazılır.

### 3.1 Revizyon ve ortam

_Doldurulacak._

### 3.2 Sonuçlar

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

### 3.3 Bulgular

_Doldurulacak._

## 4. ASG karşılaştırmalı testleri (İrem)

T-ASG-\*.

### 4.1 Revizyon ve ortam

_Doldurulacak._

### 4.2 Sonuçlar

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

### 4.3 Bulgular

_Doldurulacak._

## 5. GRD karşılaştırmalı testleri (Sinem)

T-GRD-\* ve GRD-FR-04. Ayrıntılı kayıt: [WBS-5 GRD eski–yeni karşılaştırması](wbs5-grd-karsilastirma.md).

### 5.1 Revizyon ve ortam

- **Ortak çatı koşusu (05.12.2026):** Moodle `cfe123f26fc7071981fe949cb16cd5a08a8234f1`, `http://localhost:8000`, ortak örnek veri. Geçerli debug ayarı `config.php`'deki DEBUG_DEVELOPER'dır (`$CFG->debug = E_ALL`, `debugdisplay = 1`); `m_config`'teki `debug=0` değeri geçersizdir. Bu yüzden Moodle izin hataları HTTP 500 ve yığın iziyle döner.
- **Yeni sistem:** depo `0651a2aaa3d7bbb1c9fec8a339db2c369d0e6e44`, imaj `sha256:2083d75c8795c9252112591be345cb1c9d841dfb7d15082f45a6216fcc7f09fc` bu koşuda HEAD'den derlendi. Çalışma ağacında yalnızca karşılaştırma çatısı dosyaları değişmişti. Paylaşılan yerel ortamı değiştirmemek için ayrı Compose projesi kullanıldı: `localhost:8187`, kendi veri birimleri, `SEED_SAMPLE_DATA=true` ve `ASG_SEED_SAMPLE=true`. Windows'ta `55432` çakışmasına karşı veritabanı portu depo dışındaki bir ek dosyayla yayımlanmadı. Örnek veri tohumlaması ClamAV gerektirdiğinden ClamAV de aynı projede başlatıldı.
- **Önceki koşular (03.12.2026):** izole Moodle kopyası (`grd_moodle`, debug kapalı, `localhost:8186`) ve izole .NET (`grd_lab`, `localhost:8185`). Revizyonlar ve ortam ayrıntıları: [WBS-5 GRD](wbs5-grd-karsilastirma.md#revizyon-ve-ortam).
- **Çatı kapsamı:** T-GRD-03 ve T-GRD-05 eski sistemde yalnızca GET gerektirdiği için ortak çatıya eklendi ([T-GRD-03](../ortam/testler/karsilastirma/senaryolar/t_grd_03.py), [T-GRD-05](../ortam/testler/karsilastirma/senaryolar/t_grd_05.py)). T-GRD-01 ve T-GRD-04 Moodle'a puan yazar. T-GRD-02 gizli not ve kalem durumu, T-GRD-06 kilitli ve elle değiştirilmiş notlar gerektirir. Bu dört senaryo çatının "eski sisteme yalnızca GET" kuralına uymaz ve izole kopyadaki önceki kanıtlarıyla kalır. Çatının kendi testleri 29/29 başarılı oldu (15 mevcut, 14 GRD).

### 5.2 Sonuçlar

Kanıt türleri §1'e göredir. K1 için yalnızca iki sistemin de yeni koşuyla çalıştırıldığı satırlar sayılır.

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-GRD-01** (GRD-FR-01, GRD-BR-01, K). Deneme 0 için 100; kilitli 85, elle değiştirilmiş 72, normal 90 için 88. | 100 doğru denemede kaydolur ve rapora aktarılır. Korunan değerler kalır, normal değer 88 olur. | **Tarihsel:** form ve raporda 100, deneme 0, 85/72 koruması, 90→88. [Kayıt](wbs5-grd-karsilastirma.md#sonuçlar) | **Yeni koşu (03.12.2026, izole .NET):** 100 aynı denemede kaydoldu ve rapora aktarıldı. 85, 72, 88 doğrulandı. Korunan yazma 409 ile reddedildi. [Kayıt](wbs5-grd-karsilastirma.md#sonuçlar) | **Aynı (nihai değer).** Moodle tarafı tarihsel olduğu için K1'e sayılmaz. |
| **T-GRD-02** (GRD-FR-02, K). `ogrenci1`, görünür 85, ardından gizli puan ve gizli kalem. | Kendi görünür puanı okunur. Gizli değer açıklanmaz. | **Tarihsel:** 85 görünür. Gizli not ve kalem Behat 4/4. [Kayıt](wbs5-grd-karsilastirma.md#sonuçlar) | **Yeni koşu (03.12.2026, izole .NET):** 85 görünür, gizli puan boş, gizli kalem listede yok. [Kayıt](wbs5-grd-karsilastirma.md#sonuçlar) | **Aynı (koruma sonucu).** Moodle'da satır görünümü rapor ayarına bağlı. K1'e sayılmaz. |
| **T-GRD-03** (GRD-FR-03, K). SENG101'de `ogretmen1` düzenleyici öğretmen, `asistan1` öğretmen, `ogrenci1`–`ogrenci10` öğrenci. `ogretmen1` not defterini açar. | Dersin not kalemleri ve izinli öğrenci satırları görünür. Öğretmen ve asistan öğrenci satırı olarak listelenmez. | **Yeni koşu (05.12.2026):** HTTP 200. 10 öğrenci satırı var, öğrenci dışı satır yok, SENG101 Ödev 1 kalemi görünüyor. [Kanıt](../ortam/testler/karsilastirma/evidence/t-grd-03/tablo.md) | **Yeni koşu (05.12.2026):** HTTP 200, `limit=4` ile 3 sayfa. 10 satır 10 etkin öğrenci kaydıyla eşleşti, öğretmen ve asistan yok. **Not kalemi yok.** [Kanıt](../ortam/testler/karsilastirma/evidence/t-grd-03/tablo.md) | **Fark (kalem).** Öğrenci kapsamı uyumlu: 03.12'deki öğretmen ve asistan satırı bulgusu (#67) bu koşuda yinelenmedi. Ancak yeni sistem, puanlanmamış ödevin kalemini not defterinde göstermiyor (§5.3). |
| **T-GRD-04** (GRD-BR-02, K). Korumasız notta sırayla 0, −1, 100, 101. | 0 ve 100 kaydedilir. Geçersiz puandan sonra son değer korunur. | **Tarihsel:** Behat 1/1, 33/33 adım. 0.00 ve 100.00 korundu. [Kayıt](wbs5-grd-karsilastirma.md#sonuçlar) | **Yeni koşu (03.12.2026, izole .NET):** 0 ve 100 için 200, −1 ve 101 için 422. Ardından okunan değerler 0 ve 100. [Kayıt](wbs5-grd-karsilastirma.md#sonuçlar) | **Aynı.** Moodle form hatası, yeni API 422 verir. K1'e sayılmaz. |
| **T-GRD-05** (GRD-NFR-01, K). `ogrenci1` oturumuyla `ogrenci2`'nin raporu ve öğretmen not defteri istenir. | Başka öğrenciye ait not verisi dönmez. | **Yeni koşu (05.12.2026):** kullanıcı raporu HTTP 500, “Cannot view grades.”. Not defteri HTTP 500, “… (View grader report).”. Not verisi dönmedi. İki yanıtta da yığın izi var (DEBUG_DEVELOPER). [Kanıt](../ortam/testler/karsilastirma/evidence/t-grd-05/tablo.md) | **Yeni koşu (05.12.2026):** SENG101'deki 10 öğrenci kimliğinin her biri için `my-grades?learnerId=` HTTP 400 `learner_selection_not_allowed` döndü. Not defteri HTTP 403 `forbidden` döndü. Not verisi ve yığın izi yok. [Kanıt](../ortam/testler/karsilastirma/evidence/t-grd-05/tablo.md) | **Aynı.** HTTP kodu ürün sözleşmesine göre farklı. |
| **T-GRD-06** (GRD-FR-04, K). Aynı kalemde normal 90, yalnız kilitli 85, yalnız elle değiştirilmiş 72 ve birleşik 55. Öğrenci not defterini dener. | Durumlar ayrı ve birlikte anlaşılır. Renk dışı ve erişilebilir gösterge vardır. Öğrenciye not defteri verilmez. | **Yeni koşu (03.12.2026, izole kopya, headless Chrome):** dört durum simgeyle ayrılıyor ve gri tonlamada korunuyor. Öğrenci izin hatası aldı. [Kayıt](wbs5-grd-karsilastirma.md#t-grd-06-tarayıcı-kontrolü) | **Yeni koşu (03.12.2026, manuel Chrome):** dört durum, renk dışı şekil ayrımı ve birleşik hücre adı doğrulandı. Öğrenci reddedildi. [Kayıt](wbs5-grd-karsilastirma.md#t-grd-06-tarayıcı-kontrolü) | **Aynı.** Birleşik hücrenin erişilebilir adı yeni sistemde daha eksiksiz. |

### 5.3 Bulgular

- **T-GRD-03, kalem farkı (açık):** Yeni sistemde not kalemi yalnızca ödevin ilk puan kaydında oluşturuluyor (`GrdService.SaveAssignmentGradeAsync`). Not defteri yalnızca var olan kalemleri okuyor (`ReportableItemsAsync`). ASG ödev oluşturduğunda kalem açılmıyor. Bu yüzden izole veride SENG101'in dört ödevi bulunduğu halde not defterinde hiç sütun yoktu. Moodle ise kalemi ödev oluşturulunca gösteriyor. 03.12 koşusunda puanlar yazılmış olduğu için bu fark görünmemişti. Düzeltme bu iş paketinde yapılmadı. [GRD servisi](../src/Moodle.Infrastructure/Grading/GrdService.cs)
- **T-GRD-03, öğrenci kapsamı:** #67 düzeltmesi HEAD imajında doğrulandı. Not defteri yalnızca etkin öğrenci kayıtlarını döndürdü, sayfalama tekrar ve eksik üretmedi.
- **T-GRD-05:** Koruma sonucu iki sistemde aynı. Moodle'ın iki reddi yerel DEBUG_DEVELOPER ayarında HTTP 500 ve yığın izi gösterdi. Bu, ürün davranışı değil yerel yapılandırmadır (03.12'de debug kapalı kopyada 404). K3 için ayrı değerlendirilmelidir. Yeni sistemde yığın izi yok.
- **Çatı:** Moodle kullanıcı raporu başka öğrenci için ortak izin hatası yerine `grades/nopermissiontoviewgrades` (“Cannot view grades.”) dizgisini basıyor. Ortak `moodle_reddetti` bu dizgiyi tanımadığı için T-GRD-05 ilk koşuda yanlışlıkla "Düzeldi" verdi. Senaryo kendi karar fonksiyonunda bu dizgiyi ret sayıyor ve birim testiyle korunuyor. İzinli okuma kayıtları (`tür: "okuma"`) tablo hücresinde görünsün diye çatıda küçük bir değişiklik yapıldı.

## 6. FILE karşılaştırmalı testleri (Aslı Ceren)

T-FILE-\*.

### 6.1 Revizyon ve ortam

_Doldurulacak._

### 6.2 Sonuçlar

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |

### 6.3 Bulgular

_Doldurulacak._

## 7. ADV kabul testleri (Sinem: ADV 1 · Fatma Zehra: ADV 2)

Yeni işlev; kabul kriterleri [WBS-1 §4.3](WBS-1-analiz.md) bölümündedir. ADV'nin K sınıfı gereksinimleri için Moodle self-enrolment ile karşılaştırmalı testler de bu bölümde yer alır.

| Gereksinim | Kabul kriteri | Senaryo | Sonuç ve kanıt | Durum |
| --- | --- | --- | --- | --- |

## 8. PLAN kabul testleri (İrem)

Yeni işlev; kabul kriterleri [WBS-1 §5](WBS-1-analiz.md) bölümündedir. Girdi verisi ADV henüz yazılmadığından sahte gerçeklemeden gelir (`FakePrerequisiteQuery`/`FakeCapacityQuery`, bkz. [WBS-4 §3.2](WBS-4-yeni-islevler-aktarim.md)); sahte veri örnek veri setindeki gerçek kimliklerle tutarlıdır (SENG101=1→SENG201=2→CENG301=3, `ogrenci1`=6 SENG101'i tamamlamış).

| Gereksinim | Kabul kriteri | Senaryo | Sonuç ve kanıt | Durum |
| --- | --- | --- | --- | --- |
| PLAN-FR-01 | Ön şartı sağlanmayan ders listede yer almaz. | `ogrenci1` (SENG101 tamamlanmış) için plan isteği | **Yeni koşu:** birim testi `PlanRecommendationServiceTests.Student_with_completed_prerequisite_gets_the_next_course_recommended_and_the_rest_blocked`; canlı doğrulama (`curl`, `localhost:8080`): SENG201 önerildi, CENG301 (SENG201 tamamlanmadığından) engellendi | Geçti (yeni işlev) |
| PLAN-FR-02 | Yumuşak kısıtı sağlanmayan ders "önerilir, dikkat" etiketiyle listede kalır. | Hard sağlanmış, soft sağlanmamış öğrenci (test senaryosu) | **Yeni koşu:** `PlanRecommendationServiceTests.Unmet_soft_constraint_keeps_the_course_listed_but_flags_it_as_a_warning` | Geçti (yeni işlev) |
| PLAN-FR-03 | Kontenjanı dolu ders "dolu" etiketiyle işaretlenir. | `AlwaysFullCapacity` sahte kontenjan | **Yeni koşu:** `PlanRecommendationServiceTests.Full_course_is_flagged_full_instead_of_recommended` | Geçti (yeni işlev) |
| PLAN-FR-04 | Her ders satırında en az bir gerekçe metni vardır. | Tüm yukarıdaki senaryolar | **Yeni koşu:** yukarıdaki dört testin tamamı `Reasons`'ın boş olmadığını ayrıca denetler | Geçti (yeni işlev) |
| PLAN-FR-05 | Danışman giriş yaptığında kendi öğrencisinin planını görebilir. | `danisman1` (5) → `ogrenci1`'in (6) planı | **Yeni koşu:** birim testi `PlanAuthorizationTests.Assigned_advisor_can_view_their_students_plan`; canlı doğrulama: 200 döndü, atanmadığı öğrenci (#8) için 403 | Geçti (yeni işlev) |
| PLAN-NFR-01 | Yetkisiz istek reddedilir. | `ogrenci2` → `ogrenci1`'in planı; anonim istek | **Yeni koşu:** `PlanAuthorizationTests.Unrelated_user_is_rejected_with_403`, `Anonymous_caller_is_rejected_with_401`; canlı doğrulama: 403 | Geçti (yeni işlev) |
| ADV-FR-07 | Reddedilen ders için en az bir alternatif ders önerisi listelenir. | `ogrenci1` için CENG301 reddi senaryosu | **Yeni koşu:** `PlanRecommendationServiceTests.SuggestAlternatives_returns_recommended_courses_other_than_the_rejected_one`; canlı doğrulama: `alternatives/3` → SENG201 döndü | Geçti (yeni işlev) |

## 9. Özet: K1–K3 (Fatma Zehra)

Oranlar yalnızca "Yeni koşu" sonuçlarından hesaplanır; tarihsel ve kaynak testi kanıtları ayrı gösterilir.

| Ölçüt | Kapsam | Geçen / toplam | Oran | Eşik (WBS-1 §6) | Not |
| --- | --- | --- | --- | --- | --- |
| K1 Davranışın korunması | K sınıfı gereksinimler | | | %100 | |
| K2 Hataların düzeltilmesi | D sınıfı gereksinimler | | | %100 | |
| K3 Hatalı girdiye dayanıklılık | 5xx yanıt ve yığın izi gösteren sayfa sayısı | | | 0 | |
