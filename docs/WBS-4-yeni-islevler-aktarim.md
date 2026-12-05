# WBS-4 Yeni İşlevlerin Geliştirilmesi ve Moodle Verisinin Aktarımı

Bu iş paketi Moodle'da bulunmayan işlevleri (ADV danışmanlık, PLAN eğitim planı, dosya geri alma) ve GRD-FR-04'ü geliştirir, Moodle verisini yeni sisteme aktarır ve regresyon testlerini CI'a bağlar. Kapsam ve sahipler WBS-4–7 iş bölümüne (01.12.2026) göredir. Önceki karar: Moodle'da var olan işlevler WBS-3'te, yeni işlevler ve veri aktarımı WBS-4'te geliştirilir ([WBS-1 §9](WBS-1-analiz.md)).

Herkes yalnızca kendi bölümünü düzenler. Her bölümde [WBS-2 §4.3](WBS-2-tasarim.md) şablonuyla yapay zekâ kaydı bulunur; yalnızca YZ ile harcanan gerçek süre yazılır. Gereksinim ve test bağlantıları [izlenebilirlik.md](izlenebilirlik.md) dosyasında tutulur, özellik bazında dönüşüm kayıtları [donusum/](donusum/_sablon.md) altındadır.

## 0. Ekipçe alınan kararlar

Kaynak: WBS-4–7 iş bölümü, "Ekipçe alınan kararlar". ADV arayüz imzaları: [ADV ortak sözleşmeleri](ADV-Ortak-Sozlesmeler-v3.md).

| Konu | Karar |
| --- | --- |
| Parolalar | Moodle özetleri Identity biçimine uymaz. Eski özeti tanıyan özel `IPasswordHasher`; ilk girişte `SuccessRehashNeeded` ile yeni biçime geçilir. Özet biçimi önce eski veritabanından kontrol edilir. |
| Kimlikler | Aktarım, örnek veri yüklemesi kapalı boş bir veritabanına yapılır; Moodle id'leri korunur. |
| Roller ve kayıt yöntemleri | Aynı derste birden fazla rolde en yetkili rol seçilir. Self ve manuel kayıt tek yönteme düşer (CRS-FR-06 sapması onaylandı). Kaybolan bilgi "bilinçli sadeleştirme" olarak raporlanır. |
| Kontenjan | ADV'de ders başına ayrı tablo. Sayım: etkin öğrenci kayıtlarının tamamı; bekleyen talepler sayılmaz. Onayda kontenjan satırı `FOR UPDATE` ile kilitlenip yeniden kontrol edilir; doluysa `409`. |
| Ön şart tamamlama | ADV'de "tamamlanan dersler" tablosu (öğrenci, ders, tarih, kaynak); öğretmen veya yönetici işaretler. Moodle `course_completions` aktarımla taşınır. |
| ADV-BR-01 | Karar bilgileri ADV kayıt talebinde. CRS kayıt tablosuna `EnrolledBy`, `EnrolledAt`; aktarımda `user_enrolments.modifierid` ve `timecreated` ile doldurulur (eski kayıtlarda boş olabilir). |
| ADV ortak arayüzleri | `IPrerequisiteQuery` (PLAN da kullanır), `ICapacityQuery`, `IEnrolmentRequestService`, `IAdvisorDecisionService`, `ICourseEnrolmentCommand`. |
| Onayda yetki | Onaylanmış talepte yetkiyi ADV kontrol eder; `ICourseEnrolmentCommand` ile kayıtta CRS `course.role.assign` yetkisini tekrar kontrol etmez. |
| Dosya özetleri | Moodle SHA-1, yeni sistem SHA-256; aktarımda her dosya okunup yeniden özetlenir. |
| K6 statik analiz | İki sistem SonarCloud ile ölçülür. Kapsam: iki sistemde karşılığı olan üretim kodu; testler, migration'lar, üretilmiş kod ve üçüncü taraf kütüphaneler hariç. Moodle'da yalnızca proje kapsamındaki modüller taranır, taranan dosya listesi rapora yazılır. |

**Kapsam dışı:** ASG gecikme hatırlatması (ankette öneri olarak çıktı, ekip kararıyla alınmadı; nihai raporda belirtilir).

Her bölüm aşağıdaki alt başlıkları kullanır:

- **Kapsam ve gereksinimler:** gereksinim kimlikleri, sınıf (K/D/Y) ve öncelik (M/S/C).
- **Tasarım:** veri modeli, API, yetki, bağlı arayüzler (hazır değilse sahte gerçekleme).
- **Uygulama:** sınıflar, uçlar, tablolar, migration'lar, PR'lar.
- **Testler:** birim, entegrasyon, kabul testleri ve sonuçları (yalnızca çalıştırılmış koşular).
- **YZ kaydı:** WBS-2 §4.3 şablonu.
- **Sınırlılıklar.**

## 1. ADV 1: Ön şart, kontenjan ve ders tamamlama (Sinem)

ADV veri modeli, beş ortak arayüz ve sahte gerçeklemeleri; ADV-FR-01, 02, 03, 06; ADV-BR-01–04; "tamamlanan dersler" tablosu ve `course_completions` aktarım adımı; CRS `EnrolledBy`/`EnrolledAt` ve `ICourseEnrolmentCommand`; ön şart tanımlama ve öğrenci kayıt talebi sayfaları.

### 1.1 Kapsam ve gereksinimler

_Doldurulacak._

### 1.2 Tasarım

_Doldurulacak._

### 1.3 Uygulama

_Doldurulacak._

### 1.4 Testler

_Doldurulacak._

### 1.5 YZ kaydı

_Doldurulacak._

### 1.6 Sınırlılıklar

_Doldurulacak._

## 2. ADV 2: Danışman onay akışı (Fatma Zehra)

ADV-FR-04, 05, ADV-NFR-01: danışman rolü, onay/red, karar kaydı (karar veren, zaman, gerekçe), yetkisiz kişinin karar verememesi; onayda kontenjanın `FOR UPDATE` ile yeniden kontrolü; onaylanan talebin `ICourseEnrolmentCommand` ile CRS'ye kaydı; danışmanın bekleyen talepler ve onay/red sayfası. ADV 1 iskeletine bağlıdır.

### 2.1 Kapsam ve gereksinimler

_Doldurulacak._

### 2.2 Tasarım

_Doldurulacak._

### 2.3 Uygulama

_Doldurulacak._

### 2.4 Testler

_Doldurulacak._

### 2.5 YZ kaydı

_Doldurulacak._

### 2.6 Sınırlılıklar

_Doldurulacak._

## 3. PLAN, alternatif ders önerisi ve Moodle parola doğrulayıcı (İrem)

PLAN-FR-01–05, PLAN-NFR-01; ADV-FR-07 (PLAN ile ortak kısıt sözlüğü); öğrencinin plan sayfası ve danışmanın salt okunur görünümü; Moodle parola doğrulayıcı (`IPasswordHasher`, `SuccessRehashNeeded`). ADV'ye sahte gerçeklemeyle bağlanır.

### 3.1 Kapsam ve gereksinimler

_Doldurulacak._

### 3.2 Tasarım

_Doldurulacak._

### 3.3 Uygulama

_Doldurulacak._

### 3.4 Testler

_Doldurulacak._

### 3.5 YZ kaydı

_Doldurulacak._

### 3.6 Sınırlılıklar

_Doldurulacak._

## 4. Veri aktarımı 1 ve regresyon paketi (Seray)

Aktarım aracının iskeleti ve `IMigrationStep` arayüzü; kullanıcılar, roller, kategoriler, dersler, kayıtlar (id'ler korunur, en yetkili rol, `EnrolledBy`/`EnrolledAt`); tekrar çalıştırılabilirlik, sayı karşılaştırma raporu ve kaybolan bilgi raporu. Regresyon paketi: Playwright ve JS testlerinin CI'a eklenmesi.

### 4.1 Kapsam ve gereksinimler

_Doldurulacak._

### 4.2 Tasarım

_Doldurulacak._

### 4.3 Uygulama

_Doldurulacak._

### 4.4 Testler ve aktarım raporları

_Doldurulacak._

### 4.5 YZ kaydı

_Doldurulacak._

### 4.6 Sınırlılıklar ve kaybolan bilgi

_Doldurulacak._

## 5. Veri aktarımı 2 (Aslı Ceren)

Ödevler, teslimler, notlar; dosyalar `moodledata/filedir`'den okunup SHA-256 ile yeniden özetlenir; sayı ve özet karşılaştırması. Aktarım aracı iskeletine bağlıdır.

### 5.1 Kapsam ve gereksinimler

_Doldurulacak._

### 5.2 Tasarım

_Doldurulacak._

### 5.3 Uygulama

_Doldurulacak._

### 5.4 Testler ve aktarım raporları

_Doldurulacak._

### 5.5 YZ kaydı

_Doldurulacak._

### 5.6 Sınırlılıklar ve kaybolan bilgi

_Doldurulacak._

## 6. Dosya geri alma (Seray)

`POST /files/{id}/restore` (Y/C), çöp kutusu listeleme ucu, aynı adda dosya varsa `409`, `OrphanedAt` temizliği, kota kontrolü ve testler. Veri aktarımı 1'den sonra yapılır.

### 6.1 Kapsam ve gereksinimler

_Doldurulacak._

### 6.2 Tasarım

_Doldurulacak._

### 6.3 Uygulama

_Doldurulacak._

### 6.4 Testler

_Doldurulacak._

### 6.5 YZ kaydı

_Doldurulacak._

### 6.6 Sınırlılıklar

_Doldurulacak._

## 7. GRD-FR-04: Kilitli ve elle değiştirilmiş notların ayırt edilmesi (Sinem)

Kabul ölçütleri [WBS-1 §4.5.9](WBS-1-analiz.md) bölümündedir. T-GRD-06 karşılaştırması: [WBS-5 GRD](wbs5-grd-karsilastirma.md).

### 7.1 Kapsam ve kabul

_Doldurulacak._

### 7.2 YZ kaydı

_Doldurulacak._
