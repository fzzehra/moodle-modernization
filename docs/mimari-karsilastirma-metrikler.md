# Eski ve yeni sistem: metrik tablosu ve ER şemaları (Seray)

Ölçüm tarihi 24.12.2026. Eski: Moodle 5.3.1 `cfe123f26fc7071981fe949cb16cd5a08a8234f1`. Yeni: `main` `fb4260abfa6f356fb2cd1e44e2495ec6f09c3c67` (arayüz geçişi dahil, NTF bildirim modülü yok). Komutlar ve ham çıktılar: [metrik-karsilastirma](../ortam/testler/metrik-karsilastirma/NOT.md).

## 1. Metrik tablosu

"Seçili modüller", [`legacy.scope`](../quality/scope/legacy.scope) ve [`modern.scope`](../quality/scope/modern.scope) kapsamıdır: AUTH, CRS, ASG, GRD, FILE; test, şema, üretilmiş ve üçüncü taraf kod hariç. Yeni sütun ayrıca Moodle'da karşılığı olmayan ADV, PLAN ve aktarım aracını içerir.

| Metrik | Eski Moodle | Yeni sistem | Araç |
| --- | ---: | ---: | --- |
| Kod satırı, seçili modüller | 87.526 (PHP 80.290, JS 7.236) | 15.955 (C# 11.282, Razor 3.725, JS 948) | cloc 1.98 |
| Kod satırı, ADV/PLAN/aktarım çıkarılınca | 87.526 | 11.135 (yaklaşık) | cloc 1.98 |
| Kod satırı, bütün depo | 4.973.863 (PHP 3.762.493) | `src` 23.657, `tests` 28.229 | cloc 1.98 |
| Dosya, seçili modüller | 514 | 289 | scope.py |
| Sınıf ve benzeri tür | 366 (353 class, 11 interface, 2 trait) | 464 (233 class, 173 record, 39 interface, 19 enum) ve 54 Razor bileşeni | PHP belirteç sayımı / C# desen sayımı |
| Fonksiyon sayısı (PHP / C#) | 3.571 | 751 | lizard 1.26.2 |
| Ortalama döngüsel karmaşıklık (PHP / C#) | 4,29 | 3,66 | lizard |
| En yüksek karmaşıklık | 223 (`file_pluginfile`) | 52 (`MapCrsEndpoints`) | lizard |
| Karmaşıklığı 15'i aşan fonksiyon | 163 (%4,6) | 23 (%3,1) | lizard |
| Ortalama fonksiyon uzunluğu (satır) | 19,3 | 10,9 | lizard |
| Veritabanı tablosu, bütün sistem | 499 | 34 | PostgreSQL 17 |
| Veritabanı tablosu, ER'de seçilen | 28 (423 sütun) | 34 (229 sütun) | SchemaSpy 7.0.2 |
| Veritabanındaki yabancı anahtar kısıtı | 0 | 18 | PostgreSQL 17 |
| Sonar bakım derecesi | A | A | SonarCloud, 05–07.12.2026 |
| Sonar kod tekrarı | %3,6 | %3,3 | SonarCloud, 05–07.12.2026 |
| Sonar güvenlik bulgusu / 1.000 satır | 0,5045 (yüksek/kritik 32) | 0,1276 (yüksek/kritik 0) | SonarCloud, WBS-6 K6 |
| k6 p95, dosya indirme, 50 oturum, 1 MiB | 90,57 ms | 42,57 ms | k6, WBS-5 T-FILE-15 |
| k6 p95, HTML sayfaları, 50 kullanıcı | 2.065–2.706 ms | 8–71 ms | k6, WBS-6 K8 |

Sonar ve k6 değerleri bu çalışmada yeniden ölçülmedi, [WBS-5](WBS-5-karsilastirmali-test.md) ve [WBS-6](WBS-6-kalite-olcumu.md) kayıtlarından alındı. İkisi de arayüz geçişinden önceki revizyonlara aittir; güncel `main` için Sonar ve k6 değeri **ölçülmedi**.

## 2. Tabloyu okurken

- **Kod satırı farkı "aynı iş daha az kodla" demek değildir.** Moodle tarafı modüllerin bütün dosyalarını içerir, yeni sistem yalnız WBS-1'de seçilen gereksinimleri uygular.
- **Yeni sistem büyüdü.** 06.12.2026'daki K15 ölçümü 222 dosya ve 10.202 satırdı, şimdi 289 dosya ve 15.955 satır. Eski sayı (87.526) aynı çıktı, yani yöntem değişmedi.
- **20,4 sn ile 63–151 ms karşılaştırılmamalı.** İlk Moodle ölçümünde 50 kullanıcı tek oturumu paylaştı ve 1 MB dosya indirdi (WBS-1 §4.6.10). Yeni sistemin 63–151 ms'lik koşusunda dosya 229 KiB'dı. Önceki kayıt farkın büyük bölümünü paylaşılan oturum kilidine bağlar. Eşit koşuldaki sonuç 90,57 / 42,57 ms'dir (50 ayrı oturum, aynı 1 MiB dosya).
- **HTML p95'i sayfanın tamamı değildir.** Blazor sayfasında veri HTML'den sonra gelir. Tarayıcıda 50 kullanıcı ölçümü donanım sınırı nedeniyle "Ölçülemedi" olarak kapatıldı (WBS-6 §2.5).
- **Karmaşıklık yeni sistemde de sıfır sorun değil.** `DraftUploadService.AddAsync` 49, `CrsEnrolmentsStep.RunAsync` 45. `MapCrsEndpoints`'in 52'si, içindeki uç tanımlarının (lambda) toplamıdır.
- **Araç sınırları.** Döngüsel karmaşıklık (lizard) ile Sonar'ın bilişsel karmaşıklığı farklı ölçülerdir. Razor dosyaları karmaşıklığa katılmadı. C# tür sayısı yaklaşıktır. Bütün Moodle deposunun satır sayısı testleri ve üçüncü taraf kodu da içerir.

## 3. ER şemaları

### 3.1 Eski Moodle, seçili modüllerin 28 tablosu

![Eski Moodle ER şeması](er/er-eski-secili-moduller.svg)

Moodle veritabanında **hiç yabancı anahtar kısıtı oluşturmaz**; bağlar yalnız `install.xml`'de bildirilir. Şemadaki 38 bağın 37'si bu bildirimlerdendir. `course.category` bağı orada anahtar olarak bildirilmediği için WBS-1 §4.2.2'ye dayanarak eklendi. Bağsız görünen dört tablo (`course_modules`, `course_sections`, `course_completions`, `modules`) için de bildirim yoktur; ilişkileri yalnız kodda yaşar.

### 3.2 Yeni sistem, veritabanındaki gerçek kısıtlar

![Yeni sistem fiziksel ER şeması](er/er-yeni-fiziksel.svg)

18 yabancı anahtarın hepsi modül içindedir. Modüller birbirine kısıtla bağlanmaz, bu modüler monolit sınırının veritabanındaki karşılığıdır. `__EFMigrationsHistory` tablosu sayıya ve şemaya katılmadı.

### 3.3 Yeni sistem, modüller arası kimlik bağlarıyla

![Yeni sistem mantıksal ER şeması](er/er-yeni-mantiksal.svg)

Bu şemaya 26 kimlik bağı eklendi (ör. `crs_enrolments.UserId`, `Assignments.CourseId`). Bağlar **alan adlarından elle eşlendi**, veritabanında kısıt olarak yoktur. Eski şemayla karşılaştırmak için bu görünüm uygundur, çünkü ikisi de kısıtı olmayan bağları gösterir.

### 3.4 Ne değişti

| Konu | Eski | Yeni |
| --- | --- | --- |
| Bütünlüğün yeri | Uygulama kodu | Modül içinde veritabanı kısıtı, modüller arasında uygulama kodu ve olaylar |
| Dosya içeriği | `files` kaydında özet, ayrı içerik tablosu yok | `file_blob` ve `file_entry` ayrıldı |
| Ödev teslimi | `assign_submission` ve eklenti tabloları | Tek `Submissions` tablosu |
| Danışman onayı | Karşılığı yok | `adv_*` tabloları |
| Ders olayları | Bu 28 tabloda yok | `crs_events`, `crs_event_receipts` |
