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

### 5.1 Özet

_Doldurulacak._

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
