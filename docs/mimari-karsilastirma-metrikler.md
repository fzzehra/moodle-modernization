# Eski ve yeni sistem: metrik tablosu ve ER şemaları (Seray)

Ölçüm tarihi: eski sistem 24.12.2026, yeni sistem 26.12.2026; aynı makinede k6, Lighthouse ve ekran görüntüleri 27.12.2026 (yeni sistem `main` `10ae253`). Eski: Moodle 5.3.1 `cfe123f26fc7071981fe949cb16cd5a08a8234f1`. Yeni: `main` `5054f4b8c72c0b5faabf15cf085b2481fc9c597f` (arayüz geçişi ve NTF bildirim modülü dahil; tablo ve ER değerleri `b54788c` ölçümündendir, sonrasında şema değişmedi). Komutlar ve ham çıktılar: [metrik-karsilastirma](../ortam/testler/metrik-karsilastirma/NOT.md).

## 1. Metrik tablosu

"Seçili modüller", [`legacy.scope`](../quality/scope/legacy.scope) ve [`modern.scope`](../quality/scope/modern.scope) kapsamıdır: AUTH, CRS, ASG, GRD, FILE; test, şema, üretilmiş ve üçüncü taraf kod hariç. Yeni sütun ayrıca Moodle'da karşılığı olmayan ADV, PLAN ve aktarım aracını içerir.

| Metrik | Eski Moodle | Yeni sistem | Araç |
| --- | ---: | ---: | --- |
| Kod satırı, seçili modüller | 87.526 (PHP 80.290, JS 7.236) | 16.999 (C# 12.119, Razor 3.782, JS 1.098) | cloc 1.98 |
| Kod satırı, ADV/PLAN/aktarım çıkarılınca | 87.526 | 12.169 (yaklaşık) | cloc 1.98 |
| Kod satırı, bütün depo | 4.973.863 (PHP 3.762.493) | `src` 25.128, `tests` 31.774 | cloc 1.98 |
| Dosya, seçili modüller | 514 | 318 | scope.py |
| Sınıf ve benzeri tür | 366 (353 class, 11 interface, 2 trait) | 505 (258 class, 184 record, 43 interface, 20 enum) ve 55 Razor bileşeni | PHP belirteç sayımı / C# desen sayımı |
| Fonksiyon sayısı (PHP / C#) | 3.571 | 801 | lizard 1.26.2 |
| Ortalama döngüsel karmaşıklık (PHP / C#) | 4,29 | 3,63 | lizard |
| En yüksek karmaşıklık | 223 (`file_pluginfile`) | 52 (`MapCrsEndpoints`) | lizard |
| Karmaşıklığı 15'i aşan fonksiyon | 163 (%4,6) | 23 (%2,9) | lizard |
| Ortalama fonksiyon uzunluğu (satır) | 19,3 | 10,8 | lizard |
| Veritabanı tablosu, bütün sistem | 499 | 37 | PostgreSQL 17 |
| Veritabanı tablosu, ER'de seçilen | 28 (423 sütun) | 37 (250 sütun) | SchemaSpy 7.0.2 |
| Veritabanındaki yabancı anahtar kısıtı | 0 | 19 | PostgreSQL 17 |
| Sonar bakım derecesi | A | A | SonarCloud, eski 05.12.2026, yeni [26.12.2026](../ortam/testler/metrik-karsilastirma/sonar/NOT.md) |
| Sonar güvenilirlik derecesi (hata sayısı) | D (58) | C (3) | aynı |
| Sonar kod tekrarı | %3,6 | %3,1 | aynı |
| Sonar güvenlik bulgusu / 1.000 satır, eşdeğer kapsam | 0,5045 (yüksek/kritik 32) | 0,0897 (yüksek/kritik 0) | aynı |
| **k6 p95, aynı makine, 50 oturum:** ders listesi (HTML) | 365,67 ms | 31,23 ms | k6, [27.12.2026](../ortam/testler/metrik-karsilastirma/ayni-makine/README.md) |
| — ders sayfası (HTML) | 453,50 ms | 34,51 ms | aynı |
| — ödev sayfası (HTML) | 540,93 ms | 123,07 ms | aynı |
| — not sayfası (HTML) | 524,45 ms | 27,86 ms | aynı |
| — dosya indirme, 1 MiB | 79,15 ms | 46,41 ms | aynı |
| Lighthouse performans, 5 sayfa | 91–100 | 99–100 | Lighthouse 13.9.1, [27.12.2026](../ortam/testler/metrik-karsilastirma/ayni-makine/README.md) |
| Lighthouse erişilebilirlik, 5 sayfa | 99–100 | 100 | aynı |
| Sayfa başına indirilen boyut, 5 sayfa | 1.778–2.926 KiB | 308–383 KiB | aynı |
| k6 p95, dosya indirme, 50 oturum, 1 MiB (05.12.2026) | 90,57 ms | 42,57 ms | k6, WBS-5 T-FILE-15 |
| k6 p95, HTML sayfaları, 50 kullanıcı | 2.065–2.706 ms | 8–71 ms | k6, WBS-6 K8 |
| k6 p95, NTF sonrası, yalnız yeni sistem, başka makine | Ölçülmedi | HTML 20–27 ms (ödev sayfası hariç), dosya 32,12 ms | [k6, 26.12.2026](../ortam/testler/metrik-karsilastirma/k6/README.md) |

05.12.2026 ve WBS-6 K8 k6 satırları [WBS-5](WBS-5-karsilastirmali-test.md) ve [WBS-6](WBS-6-kalite-olcumu.md) kayıtlarından alındı ve arayüz geçişinden önceki revizyonlara aittir. Yeni sistemin Sonar değerleri `main` `10ae253` analizindendir; WBS-6'daki değerler (07.12.2026: tekrar %3,3, güvenlik 0,1276) ve kararlar kendi revizyonlarında kalır. İki tarihte de aynı iki orta önemli güvenlik bulgusu açıktır; yoğunluk kod büyüdüğü için düştü. Aynı makinedeki 27.12.2026 k6 ölçümü WBS-6'nın K8 kararını değiştirmez. Son k6 satırı 26.12.2026'da bulutta yalnız yeni sistemde ölçüldü; makine farklı olduğu için Moodle sütunuyla oranlanmamalı.

## 2. Tabloyu okurken

- **Kod satırı farkı "aynı iş daha az kodla" demek değildir.** Moodle tarafı modüllerin bütün dosyalarını içerir, yeni sistem yalnız WBS-1'de seçilen gereksinimleri uygular.
- **Yeni sistem büyüdü.** 06.12.2026'daki K15 ölçümü 222 dosya ve 10.202 satırdı, 24.12.2026'da (`fb4260a`) 289 dosya ve 15.955 satır, 26.12.2026'da 318 dosya ve 16.999 satır. Son artışta ortak olay altyapısı ve bildirim modülü (NTF) 874 satırdır. Eski sayı (87.526) 24.12.2026 ölçümünde aynı çıktı, yani yöntem değişmedi.
- **20,4 sn ile 63–151 ms karşılaştırılmamalı.** İlk Moodle ölçümünde 50 kullanıcı tek oturumu paylaştı ve 1 MB dosya indirdi (WBS-1 §4.6.10). Yeni sistemin 63–151 ms'lik koşusunda dosya 229 KiB'dı. Önceki kayıt farkın büyük bölümünü paylaşılan oturum kilidine bağlar. Eşit koşuldaki sonuç 05.12.2026'da 90,57 / 42,57 ms, 27.12.2026'da 79,15 / 46,41 ms'dir (50 ayrı oturum, aynı 1 MiB dosya, aynı makine).
- **HTML p95'i sayfanın tamamı değildir.** Yeni sistemde ders listesi, ders ve not sayfalarının verisi HTML'den sonra gelir; Moodle'ın HTML'i veriyi içerir. Ödev sayfası iki sistemde de veriyi içerir, bu yüzden en doğrudan HTML karşılaştırması odur (540,93 / 123,07 ms). Tarayıcıda 50 kullanıcı ölçümü donanım sınırı nedeniyle "Ölçülemedi" olarak kapatıldı (WBS-6 §2.5).
- **Lighthouse'da hız farkı küçüktür.** Tek kullanıcıda iki sistem de hızlıdır; üç sayfada en büyük içeriğin görünmesi (LCP) yeni sistemde 49–58 ms daha geçtir. Belirgin fark indirilen boyuttadır.
- **Karmaşıklık yeni sistemde de sıfır sorun değil.** `DraftUploadService.AddAsync` 49, `CrsEnrolmentsStep.RunAsync` 45. `MapCrsEndpoints`'in 52'si, içindeki uç tanımlarının (lambda) toplamıdır.
- **Araç sınırları.** Döngüsel karmaşıklık (lizard) ile Sonar'ın bilişsel karmaşıklığı farklı ölçülerdir. Razor dosyaları karmaşıklığa katılmadı. C# tür sayısı yaklaşıktır. Bütün Moodle deposunun satır sayısı testleri ve üçüncü taraf kodu da içerir.

## 3. ER şemaları

### 3.1 Eski Moodle, seçili modüllerin 28 tablosu

![Eski Moodle ER şeması](er/er-eski-secili-moduller.svg)

Moodle veritabanında **hiç yabancı anahtar kısıtı oluşturmaz**; bağlar yalnız `install.xml`'de bildirilir. Şemadaki 38 bağın 37'si bu bildirimlerdendir. `course.category` bağı orada anahtar olarak bildirilmediği için WBS-1 §4.2.2'ye dayanarak eklendi. Bağsız görünen dört tablo (`course_modules`, `course_sections`, `course_completions`, `modules`) için de bildirim yoktur; ilişkileri yalnız kodda yaşar.

### 3.2 Yeni sistem, veritabanındaki gerçek kısıtlar

![Yeni sistem fiziksel ER şeması](er/er-yeni-fiziksel.svg)

19 yabancı anahtarın hepsi modül içindedir. Modüller birbirine kısıtla bağlanmaz, bu modüler monolit sınırının veritabanındaki karşılığıdır. `__EFMigrationsHistory` tablosu sayıya ve şemaya katılmadı.

### 3.3 Yeni sistem, modüller arası kimlik bağlarıyla

![Yeni sistem mantıksal ER şeması](er/er-yeni-mantiksal.svg)

Bu şemaya 31 kimlik bağı eklendi (ör. `crs_enrolments.UserId`, `Assignments.CourseId`, `ntf_notifications.RecipientUserId`). Bağlar **alan adlarından elle eşlendi**, veritabanında kısıt olarak yoktur. Eski şemayla karşılaştırmak için bu görünüm uygundur, çünkü ikisi de kısıtı olmayan bağları gösterir.

### 3.4 Ne değişti

| Konu | Eski | Yeni |
| --- | --- | --- |
| Bütünlüğün yeri | Uygulama kodu | Modül içinde veritabanı kısıtı, modüller arasında uygulama kodu ve olaylar |
| Dosya içeriği | `files` kaydında özet, ayrı içerik tablosu yok | `file_blob` ve `file_entry` ayrıldı |
| Ödev teslimi | `assign_submission` ve eklenti tabloları | Tek `Submissions` tablosu |
| Danışman onayı | Karşılığı yok | `adv_*` tabloları |
| Ders olayları | Bu 28 tabloda yok | `crs_events`, `crs_event_receipts` |
| Bildirim | Bu 28 tabloda yok | `ntf_notifications`; ortak olaylar `domain_events`, `domain_event_deliveries` |

## 4. Aynı ekranlar yan yana

Solda Moodle 5.3.1, sağda yeni sistem (`10ae253`); aynı hesap ve aynı örnek veri, 27.12.2026.

**Giriş**

![Giriş: eski ve yeni](ekran-karsilastirma/giris.jpg)

**Dersler**

![Dersler: eski ve yeni](ekran-karsilastirma/dersler.jpg)

**Ders sayfası**

![Ders sayfası: eski ve yeni](ekran-karsilastirma/ders.jpg)

**Ödev**

![Ödev: eski ve yeni](ekran-karsilastirma/odev.jpg)

**Notlarım**

![Notlarım: eski ve yeni](ekran-karsilastirma/notlarim.jpg)
