# Moodle 5.3.1'in Yapay Zekâ Destekli Modernizasyonu: Nihai Proje Raporu

> **İskelet (07.12.2026, Fatma Zehra).** Bu dosya nihai raporun bölüm yapısını, hedef uzunluklarını ve kaynaklarını sabitler. Tam metin, diğer parçalar bitince son görevde yazılacak. "Taslak" paragraflar yalnız `main`'deki belgelerde yazılı değerleri aktarır; yeni ölçüm içermez. Kaynağı eksik ya da değişecek yerler **Bekliyor (sahip: kişi, konu)** olarak işaretlidir.
>
> Hedef: ana metin 25–35 sayfa (Bölüm 1–7), ekler ayrı. Hocanın önceliği "eskide nasıldı, hangi yolla dönüştürdük, şimdi nasıl" anlatımıdır; ağırlık Bölüm 3'tedir. Rapor süreç modelinin ([WBS-7](WBS-7-surec-modeli.md)) §5'inde atıf yapılan "nihai proje raporu"dur.

## İçindekiler

| Bölüm | Hedef sayfa | Durum |
| --- | --- | --- |
| [1. Özet, giriş, kapsam](#1-özet-giriş-kapsam) | 2–3 | Taslak var |
| [2. Eski sistem ve hedef mimari](#2-eski-sistem-ve-hedef-mimari) | 4–5 | Taslak var |
| [3. Modül modül dönüşüm](#3-modül-modül-dönüşüm) | 10–12 | Taslak var; GRD'de Bekliyor |
| [4. Yeni işlevler: ADV, PLAN, veri aktarımı](#4-yeni-işlevler-adv-plan-veri-aktarımı) | 3–4 | Kısmi taslak; aktarım Bekliyor |
| [5. Karşılaştırmalı test ve kalite](#5-karşılaştırmalı-test-ve-kalite) | 4–5 | Taslak var; K6, K8, K16, K17 Bekliyor (K11 kapandı) |
| [6. YZ ile geliştirme süreci ve COCOMO karşılaştırması](#6-yz-ile-geliştirme-süreci-ve-cocomo-karşılaştırması) | 2–3 | Kısmi taslak; K17 Bekliyor |
| [7. Sınırlılıklar, sonuç, öğrenilenler](#7-sınırlılıklar-sonuç-öğrenilenler) | 2 | Yalnız amaç; en son yazılır |
| [Ekler](#ekler) | Ayrı | Bağlantılar hazır |

---

## 1. Özet, giriş, kapsam

**Hedef:** 2–3 sayfa.

**Amaç.** Yönetici özeti, projenin sorusunu ("Moodle'ın seçilen modüllerini YZ desteğiyle başka bir dil ve mimaride nasıl yeniledik?") ve kısa cevabını verir. Kapsam dahil/dışı listesi ve okuyucuya raporun nasıl okunacağı (Eskide / Yolu / Yenide / Kanıt düzeni) burada anlatılır. Kapsam dışı bırakılan öneriler (ör. ankette çıkan ASG gecikme hatırlatması) burada adıyla anılır.

**Kaynaklar:** [WBS-1 §2.1–2.2 (amaç, kapsam)](WBS-1-analiz.md#21-amaç), [WBS-1 §9 (seçilen modüller ve kararlar)](WBS-1-analiz.md#9-seçilen-modüller-bağımlılık-haritası-ve-kararlar-fatma-zehra), [WBS-1 §3.4 (anket özeti)](WBS-1-analiz.md#34-sonuçların-özeti), [WBS-6 §6](WBS-6-kalite-olcumu.md#6-genel-değerlendirme-fatma-zehra).

**Taslak.** Proje, Moodle 5.3.1'in (revizyon `cfe123f2`) kimlik ve yetki (AUTH), ders ve kayıt (CRS), ödev (ASG), değerlendirme (GRD) ve dosya (FILE) modüllerini C# / .NET 10 üzerinde modüler bir monolit olarak yeniden yazdı; Moodle'da bulunmayan danışman onaylı kayıt (ADV) ve otomatik eğitim planı (PLAN) modüllerini ekledi. Kodun tamamı YZ ile üretildi; insan katkısı bağlam verme, karar alma, inceleme ve düzeltme olarak kayda geçirildi. Kapsam dışı: Moodle'ın bütünü, seçilmeyen etkinlik türleri (sınav, forum, SCORM vb.), eklentiler ve mobil uygulama, arayüzün birebir kopyası, gerçek kurum verisi ve eski sistemde değişiklik ([WBS-1 §2.2](WBS-1-analiz.md#22-kapsam)). Özetin sayısal cümleleri (K1–K18 sonucu, efor oranı) Bölüm 5 ve 6 kesinleşince yazılacak.

---

## 2. Eski sistem ve hedef mimari

**Hedef:** 4–5 sayfa.

**Amaç.** Teknoloji düzeyinde "mevcut teknoloji buydu, bununla değiştirdik" anlatımı: Moodle'ın PHP 8.3, DML, `accesslib`, PHP/Mustache sayfaları ve `moodledata` dosya deposu karşısında .NET 10, EF Core, ASP.NET Core Identity, Blazor ve içerik adresli dosya deposu. Katmanlar, modül sınırları (modüller arası yalnız `Application/Abstractions` sözleşmeleri, modül başına DbContext, modüller arası FK yok), olay iletimi (`crs_events`) ve dağıtım diyagramı özetlenir. WBS-1 analizinden eski sistemin başlangıç ölçümleri ve kalite ölçütleri (K1–K18) kısaca tanıtılır.

**Kaynaklar:** [WBS-1 §1 (ortam)](WBS-1-analiz.md#1-geliştirme-ve-test-ortamı-fatma-zehra), [WBS-1 §4 (modül analizleri)](WBS-1-analiz.md#4-modül-analizleri), [WBS-1 §6 (K1–K18)](WBS-1-analiz.md#6-ana-performans-göstergeleri-ve-kalite-kriterleri-fatma-zehra), [WBS-1 §8 (başlangıç ölçümleri)](WBS-1-analiz.md#8-eski-sistemin-başlangıç-ölçümleri-aslı-ceren), [WBS-2 §1 (teknoloji seçimi)](WBS-2-tasarim.md#1-hedef-dil-ve-teknoloji-seçimi-seray), [WBS-2 §2 (mimari ve dağıtım)](WBS-2-tasarim.md#2-hedef-mimari-ve-deployment-diyagramı-seray), [WBS-2 §3 (veri ve arayüz tasarımı)](WBS-2-tasarim.md#3-veri-ve-arayüz-tasarımı), [WBS-2 §6 (süreç taslağı)](WBS-2-tasarim.md#6-modernizasyon-süreç-taslağı-sinem).

**Taslak.** Seçilen yığın WBS-2 §1.4'te sabitlendi: C# 14 / .NET 10, ASP.NET Core Minimal API (REST + JSON), API'den beslenen Blazor arayüzü, ASP.NET Core Identity ve çerez oturumu, EF Core + Npgsql, PostgreSQL 17 (Moodle ortamıyla aynı sürüm), `IFileStore` arkasında yerel disk; test için xUnit, Testcontainers, Playwright ve k6; kalite için CodeQL, SonarCloud ve OWASP ZAP; dağıtım için Docker Compose ve GitHub Actions. Mimari dört katmandan oluşur (Domain, Application, Infrastructure, Api; ayrıca yalnız HTTP ile konuşan Web arayüz kütüphanesi) ve katman bağımlılıkları bir mimari testiyle denetlenir. Eski sistemle aynı veritabanı sürümünün seçilmesi, aktarım ve karşılaştırmalı testi kolaylaştırmak için bilinçli bir karardı.

---

## 3. Modül modül dönüşüm

**Hedef:** 10–12 sayfa (modül başına ~2–2,5 sayfa).

**Amaç.** Raporun ağırlık merkezi. Her modül için dönüşüm kaydındaki özellikler arasından en öğretici 2–3 tanesi seçilir ve dört başlıkla anlatılır: **Eskide** (Moodle dosya:satır, tablo, davranış), **Yolu** (YZ'ye verilen bağlam, alınan kararlar, insan düzeltmeleri), **Yenide** (C# sınıfı, uç, tablo), **Kanıt** (WBS-5 karşılaştırmalı test sonucu). Kalan özellikler eşleme tablosuyla Ek A'ya bağlanır. Moodle satır atıfları dönüşüm kayıtlarından olduğu gibi alınır; rapor için yeniden doğrulanmayan satır yazılmaz.

**Ortak kaynaklar:** [dönüşüm şablonu](donusum/_sablon.md), [WBS-3 (geliştirme ve YZ kayıtları)](WBS-3-gelistirme.md), [WBS-5 (karşılaştırmalı test)](WBS-5-karsilastirmali-test.md), [izlenebilirlik](izlenebilirlik.md).

### 3.1 AUTH: kimlik ve yetki

**Kaynaklar:** [donusum/AUTH.md](donusum/AUTH.md), [WBS-1 §4.1](WBS-1-analiz.md#41-kimlik-ve-yetkilendirme-sinem), [WBS-2 §3.1](WBS-2-tasarim.md#31-kimlik-ve-yetkilendirme-sinem), [WBS-3 §1.2](WBS-3-gelistirme.md#12-kimlik-ve-yetki--auth-i̇rem), [WBS-5 §2](WBS-5-karsilastirmali-test.md#2-auth-karşılaştırmalı-testleri-fatma-zehra).

**Taslak.** Önerilen özellikler: giriş ve hesap durumu, rol/bağlam tabanlı yetki (`accesslib` → `IAccessPolicy` + `ContextRef`), zorunlu parola değişikliği ve aktarılan kullanıcılar için Moodle parola doğrulayıcı. Kanıt: WBS-5'te T-AUTH-01–10 iki sistemde koşuldu; K1 kapsamındaki 9 senaryonun 9'u Aynı ([WBS-5 §9](WBS-5-karsilastirmali-test.md#9-özet-k1k3-fatma-zehra)).

### 3.2 CRS: ders ve kayıt

**Kaynaklar:** [donusum/CRS.md](donusum/CRS.md), [WBS-1 §4.2](WBS-1-analiz.md#42-ders-ve-kayıt-sinem), [WBS-2 §3.2](WBS-2-tasarim.md#32-ders-ve-kayıt-sinem), [WBS-3 §1.3, §2.3](WBS-3-gelistirme.md#13-ders-ve-kayıt--crs-sinem), [WBS-5 §3](WBS-5-karsilastirmali-test.md#3-crs-karşılaştırmalı-testleri-seray), [crs-events-extensions](crs-events-extensions.md).

**Taslak.** Önerilen özellikler: ders oluşturma/güncelleme, senkron ve arka planda ders silme (`crs_events` tablosu ve modüllerin `*CourseDeletedExtension` temizliği), kayıt ve kayıt yöntemlerinin tek yönteme indirgenmesi (bilinçli sadeleştirme, CRS-FR-06 sapması). Kanıt: K sınıfı 4 senaryonun 4'ü Aynı; D sınıfı T-CRS-04, 05, 07 iki sistemde de geçti ancak düzeltilen hatayı ölçmediği için K2'ye sayılmadı ([WBS-5 §9](WBS-5-karsilastirmali-test.md#9-özet-k1k3-fatma-zehra)).

### 3.3 ASG: ödev ve teslim

**Kaynaklar:** [donusum/ASG.md](donusum/ASG.md), [WBS-1 §4.4](WBS-1-analiz.md#44-ödev-ve-teslim-aslı-ceren), [WBS-2 §3.4](WBS-2-tasarim.md#34-ödev-ve-teslim-aslı-ceren), [WBS-3 §1.4, §2.4](WBS-3-gelistirme.md#14-ödev-ve-teslim--asg-ve-uçtan-uca-akış-testi-aslı-ceren), [WBS-5 §4](WBS-5-karsilastirmali-test.md#4-asg-karşılaştırmalı-testleri-i̇rem).

**Taslak.** Önerilen özellikler: `submissiondrafts` → `RequiresConfirmation`, taslak kaydetme/gönderme/düzenleme, teslim tarihleri ve kilitleme, dosyalı teslim, sürüm çatışmaları. Kanıt: K1 kapsamındaki 5 senaryonun 5'i Aynı ([WBS-5 §9](WBS-5-karsilastirmali-test.md#9-özet-k1k3-fatma-zehra)).

### 3.4 GRD: değerlendirme

**Kaynaklar:** [donusum/GRD.md](donusum/GRD.md), [WBS-1 §4.5](WBS-1-analiz.md#45-değerlendirme-aslı-ceren), [WBS-2 §3.5](WBS-2-tasarim.md#35-değerlendirme-aslı-ceren), [WBS-3 §1.5](WBS-3-gelistirme.md#15-değerlendirme--grd-fatma-zehra), [WBS-4 §7 (GRD-FR-04)](WBS-4-yeni-islevler-aktarim.md#7-grd-fr-04-kilitli-ve-elle-değiştirilmiş-notların-ayırt-edilmesi-sinem), [WBS-5 §5](WBS-5-karsilastirmali-test.md#5-grd-karşılaştırmalı-testleri-sinem), [wbs5-grd-karşılaştırma](wbs5-grd-karsilastirma.md).

**Taslak.** Önerilen özellikler: ödev notunun not defterine aktarılması (`gradelib`, `grade_items`/`grade_grades` → `GrdService` ve GRD tabloları), öğretmenin not defteri (T-GRD-03 bulgusu ve #67 düzeltmesi), puan sınırı (GRD-BR-02). Kanıt: K1 kapsamındaki 6 senaryonun 5'i Aynı; T-GRD-03 "Fark (kalem)" ([WBS-5 §9](WBS-5-karsilastirmali-test.md#9-özet-k1k3-fatma-zehra)).

- **Bekliyor (sahip: Sinem/Aslı Ceren, T-GRD-03 kalem farkı düzeltmesi).** Düzeltme gelince T-GRD-03 yeniden koşulacak; Kanıt satırı ve K1 oranı buna göre değişecek.
- **Bekliyor (sahip: Sinem, WBS-4 §7 GRD-FR-04 kapsam ve YZ kaydı).** Bölüm `main`'de hâlâ "Doldurulacak".

### 3.5 FILE: dosya yönetimi

**Kaynaklar:** [donusum/FILE.md](donusum/FILE.md), [WBS-1 §4.6](WBS-1-analiz.md#46-dosya-yönetimi-seray), [WBS-2 §3.6](WBS-2-tasarim.md#36-dosya-yönetimi-seray), [WBS-3 §2.1, §2.2, §2.4, §2.5](WBS-3-gelistirme.md#2-i̇kinci-sürüm-file-ödeve-dosya-teslimi-auth-ve-crsnin-sc-gereksinimleri), [WBS-4 §6 (dosya geri alma)](WBS-4-yeni-islevler-aktarim.md#6-dosya-geri-alma-seray), [WBS-5 §6](WBS-5-karsilastirmali-test.md#6-file-karşılaştırmalı-testleri-aslı-ceren).

**Taslak.** Önerilen özellikler: içerik adresli depolama (Moodle SHA-1 `filedir` → SHA-256 `LocalDiskFileStore`), silme–çöp–temizlik zinciri (`FileCleanupWorker`), kullanıcı kotası, ClamAV ile yükleme taraması. Kanıt: K1 kapsamındaki 12 senaryonun 10'u Aynı; T-FILE-02 (taslak tüketimi) ve T-FILE-12 (geçersiz karakterli ad) Fark. FILE-BUG-01 ve FILE-BUG-02 Moodle'da gözlendi, yeni sistemde gözlenmedi (T-FILE-10, T-FILE-08; K2) ([WBS-5 §9](WBS-5-karsilastirmali-test.md#9-özet-k1k3-fatma-zehra)).

- **Bekliyor (sahip: Aslı Ceren, T-FILE-02 ve T-FILE-12 kararları).** Farkların bilinçli tasarım farkı mı yoksa hata mı sayılacağı; [FILE.md "T-FILE-02 ve T-FILE-12"](donusum/FILE.md#t-file-02-ve-t-file-12).

---

## 4. Yeni işlevler: ADV, PLAN, veri aktarımı

**Hedef:** 3–4 sayfa.

**Amaç.** Moodle'da karşılığı olmayan (Y sınıfı) işlevlerin nasıl tasarlanıp eklendiğini ve eski veriden yeni sisteme geçişin nasıl yapıldığını anlatır. ADV ve PLAN için "Eskide" başlığı, Moodle'daki en yakın altyapıyla (ders tamamlama, kayıt yöntemleri) sınırlıdır. Aktarımda id'lerin korunması, en yetkili rolün seçilmesi, parola ve dosya özetlerinin dönüştürülmesi ve kaybolan bilgi raporu öne çıkarılır.

**Kaynaklar:** [WBS-4 §0 (ekip kararları)](WBS-4-yeni-islevler-aktarim.md#0-ekipçe-alınan-kararlar), [WBS-4 §1–2 (ADV)](WBS-4-yeni-islevler-aktarim.md#1-adv-1-ön-şart-kontenjan-ve-ders-tamamlama-sinem), [donusum/ADV.md](donusum/ADV.md), [ADV ortak sözleşmeleri](ADV-Ortak-Sozlesmeler-v3.md), [WBS-4 §3 (PLAN)](WBS-4-yeni-islevler-aktarim.md#3-plan-alternatif-ders-önerisi-ve-moodle-parola-doğrulayıcı-i̇rem), [WBS-1 §5 (PLAN analizi)](WBS-1-analiz.md#5-yeni-modül-otomatik-eğitim-planı-i̇rem), [WBS-4 §4–5 (aktarım)](WBS-4-yeni-islevler-aktarim.md#4-veri-aktarımı-1-ve-regresyon-paketi-seray), [WBS-5 §7–8 (ADV/PLAN kabul testleri)](WBS-5-karsilastirmali-test.md#7-adv-kabul-testleri-sinem-adv-1--fatma-zehra-adv-2).

### 4.1 ADV: danışmanlık

**Taslak.** ADV, ders-arası zorunlu ve yumuşak ön şart (ADV-FR-01–03), kontenjan (ADV-FR-06) ve danışman onaylı kayıt talebi (ADV-FR-04–05) ekler. Modüller arası bağlantı altı ortak sözleşmeyle kuruldu; onayda talep, kontenjan ve CRS kaydı sırayla kilitlenir, kontenjan doluysa ya da ders silinmişse 409 döner. Onaylanan talep öğrenciyi `ICourseEnrolmentCommand` ile CRS'ye kaydeder; yetki kontrolünü ADV yapar. ADV kabul testleridir, karşılaştırmalı değildir; K1–K3 oranlarına girmez ([WBS-5 §9](WBS-5-karsilastirmali-test.md#9-özet-k1k3-fatma-zehra)).

- **Bekliyor (sahip: Sinem/Fatma Zehra, ders tamamlama verisinin aktarımı kararı).** [WBS-4 §1.10](WBS-4-yeni-islevler-aktarim.md#110-ders-tamamlama-verisinin-aktarımı-sinem).

### 4.2 PLAN: otomatik eğitim planı

**Taslak.** PLAN, öğrencinin ön şartlarını sağladığı dersleri gerekçeleriyle listeler (PLAN-FR-01, 04), yumuşak kısıt ve dolu kontenjanı etiketler (PLAN-FR-02, 03), danışmana salt okunur görünüm verir (PLAN-FR-05) ve reddedilen derse alternatif önerir (ADV-FR-07). ADV'nin `IPrerequisiteQuery` sözleşmesini kullanır ([WBS-4 §3.1](WBS-4-yeni-islevler-aktarim.md#31-kapsam-ve-gereksinimler)).

- **Çözüldü (İrem, 08.12.2026).** [docs/donusum/PLAN.md](donusum/PLAN.md) `main`'de; Eskide/Yolu/Yenide/Kanıt şablonuyla yazıldı.

### 4.3 Veri aktarımı (WBS-4)

**Taslak.** Aktarım aracı (`IMigrationStep` adımları) Moodle id'lerini korur, aynı derste birden fazla rol varsa en yetkili rolü seçer, kayıt yöntemlerini tek yönteme indirger ve her koşuda sayı karşılaştırma ile kaybolan bilgi raporu üretir ([WBS-4 §4](WBS-4-yeni-islevler-aktarim.md#4-veri-aktarımı-1-ve-regresyon-paketi-seray)). Kaybolan bilgiler (misafir hesabı, `$6$` dışı parola özetleri, yerel olmayan kimlik doğrulama, profil alanları) [WBS-4 §4.6](WBS-4-yeni-islevler-aktarim.md#46-sınırlılıklar-ve-kaybolan-bilgi) tablosundan alınacak. Dosyalar okunup SHA-256 ile yeniden özetlenir.

- **Bekliyor (sahip: Seray, AUTH/CRS aktarımının gerçek Moodle verisiyle koşusu).** WBS-4 §4.4 ve §4.6'da gerçek veriyle sayı karşılaştırması ve kaybolan bilgi sayıları "ölçülmedi".
- **Bekliyor (sahip: Aslı Ceren, WBS-4 §5 veri aktarımı 2).** §5.1–5.6 `main`'de "Doldurulacak"; yalnız [görev denetimine](asli-ceren-gorev-denetimi.md) bağlantı var.

---

## 5. Karşılaştırmalı test ve kalite

**Hedef:** 4–5 sayfa.

**Amaç.** Aynı senaryoların iki sistemde nasıl koşulduğunu (ortak karşılaştırma çatısı, revizyon sabitleme, geçici ön koşullar) ve sonuçların K1–K18'e nasıl bağlandığını gösterir. K1–K18 özet tablosu her bulguyu bir mimari karara bağlar; iyileşmeler, olumsuz etkiler ve ölçüm sınırları dürüstçe ayrılır.

**Kaynaklar:** [WBS-5 §1 (yöntem)](WBS-5-karsilastirmali-test.md#1-yöntem), [WBS-5 §9 (K1–K3)](WBS-5-karsilastirmali-test.md#9-özet-k1k3-fatma-zehra), [WBS-6 §1–5](WBS-6-kalite-olcumu.md), [WBS-6 §6.1 (özet tablo)](WBS-6-kalite-olcumu.md#61-k1k18-özet-tablosu), [WBS-6 §6.2–6.4](WBS-6-kalite-olcumu.md#62-i̇yileşmeler), [wbs6-guvenlik-hazirlik](wbs6-guvenlik-hazirlik.md).

**Taslak.** WBS-6 §6.1'in 08.12.2026 güncellemesine göre 18 ölçütün 13'ü karara bağlandı: 10'u karşılandı (K2, K3, K4, K5, K7, K9, K12, K14, K15, K18), 3'ü karşılanmadı (K1 %91,7; K10 RAM; K13 tekrar %3,3 > %3). K6 ve K8 kısmi, K11, K16, K17 bekliyor. Rapordaki tablo WBS-6 §6.1'in son sürümünden kopyalanacak; ölçüm revizyonları farklı olduğu için sonuçlar güncel `main`'e atfedilmeyecek.

- **Bekliyor (sahip: Sinem, K6 son ölçümü ve esas kapsam kararı).**
- **Çözüldü (İrem, 08.12.2026, K12 erişilebilirlik).** axe-core otomatik denetimi karşılandı ([NOT](../ortam/testler/wbs6-k11-k12/NOT.md)).
- **Çözüldü (İrem, 11.12.2026, K11 kullanım kolaylığı).** 6 gerçek katılımcıyla ölçüldü, **karşılandı**. Ölçüm anında tamamlama %85,3 < %90 eşiğini karşılamıyordu (süre/tıklama ve SUS 75,0 ≥ 68 zaten karşılanmıştı); eksikliğin tek nedeni (çıkış sonrası giriş yerine ana sayfaya yönlendirme) düzeltildi, tamamlama %97,1'e çıktı. [NOT](../ortam/testler/wbs6-k11/NOT.md).
- **Bekliyor (sahip: Aslı Ceren, K8 tarayıcı 50 VU kararı).** WBS-6 §6.1'de "kısmi, kararı açık".
- **Bekliyor (sahip: Fatma Zehra, K16 ve K17).** K17, Aslı Ceren'in eforlarına bağlı (Bölüm 6).

---

## 6. YZ ile geliştirme süreci ve COCOMO karşılaştırması

**Hedef:** 2–3 sayfa.

**Amaç.** YZ'nin hangi adımda nasıl kullanıldığını, insan kontrol noktalarını ve kaydın nasıl tutulduğunu anlatır. YZ ile harcanan gerçek süre, aynı kodun elle yazılmasının Basic COCOMO tahminiyle (K17) ve proje geneli COCOMO II tahminiyle (K16) karşılaştırılır. Süreç modeli (WBS-7: sekiz adım, kontrol listeleri, şablonlar, aktarılabilirlik) başka projelere uygulanabilir bir yöntem olarak özetlenir.

**Kaynaklar:** [WBS-2 §4 (YZ yaklaşımı ve §4.4 karşılaştırma tasarımı)](WBS-2-tasarim.md#4-yapay-zekâ-kullanım-yaklaşımı-i̇rem), [WBS-3 §3 (karşılaştırma tablosu)](WBS-3-gelistirme.md#3-yapay-zekâ-destekli-geliştirme-ve-cocomo-elle-tahmini-karşılaştırması), [WBS-6 §5.2 (K16)](WBS-6-kalite-olcumu.md#52-bulgular-ve-değerlendirme-k16-k18), [WBS-7 §1–4 (süreç modeli)](WBS-7-surec-modeli.md), dönüşüm kayıtlarının "YZ kullanımı ve doğrulanabilir insan katkısı" bölümleri.

**Taslak.** WBS-3 §3'te efor kaydı olan 8 satırda (6.723 satır üretim kodu) YZ ile harcanan süre ~10,9 saattir; aynı kodun Basic COCOMO (organik) elle tahmini 2.697,7 saattir, oran 0,0040 (tahmine göre). Bu oran yalnız YZ'nin kod üretme süresini içerir; analiz, inceleme, test koşusu ve belge eforu dahil değildir, bu sınır raporda açıkça yazılacak. Süreç modeli sekiz adımdır: kapsam seçimi, mevcut sistem analizi, hedef mimari, YZ destekli geliştirme, veri aktarımı, doğrulama, kalite değerlendirmesi ve yeni sisteme geçiş ([WBS-7](WBS-7-surec-modeli.md)).

- **Bekliyor (sahip: Aslı Ceren, K17 eforları).** ASG §1.4, §2.4 ve FILE §2.4 satırlarında YZ eforu "Ölçülmedi"; toplam oran bunlara bağlı.
- **Bekliyor (sahip: Fatma Zehra, K16 kararı).** Ekip efor kaydı yok; karar WBS-6 son güncellemesinde verilecek.

---

## 7. Sınırlılıklar, sonuç, öğrenilenler

**Hedef:** 2 sayfa.

**Amaç.** Ölçüm sınırlarını (dar D senaryosu kapsamı, farklı ölçüm revizyonları, tek makinede yük üretimi, gerçek veriyle aktarım koşusunun durumu), bilinçli sadeleştirmeleri (kayıt yöntemleri, misafir hesabı) ve kapsam dışı önerileri toplar. Sonuç, projenin sorusuna cevap verir; öğrenilenler, YZ ile modernizasyonda neyin işe yaradığını ve neyin insan kararı gerektirdiğini özetler. Diğer bölümler kesinleşmeden yazılmaz.

**Kaynaklar:** [WBS-6 §6.3–6.4](WBS-6-kalite-olcumu.md#63-olumsuz-etkiler), dönüşüm kayıtlarının "Kapsam sınırları ve açık değerlendirmeler" bölümleri, [WBS-4 §4.6](WBS-4-yeni-islevler-aktarim.md#46-sınırlılıklar-ve-kaybolan-bilgi), [WBS-7 §4.3 (aktarılabilirlik)](WBS-7-surec-modeli.md#43-aktarılabilirlik).

---

## Ekler

Ekler ana metnin sayfa hedefine girmez.

| Ek | İçerik | Kaynak |
| --- | --- | --- |
| A | İzlenebilirlik matrisi (gereksinim → kod → test → sonuç → PR) | [izlenebilirlik.md](izlenebilirlik.md); dönüşüm kayıtlarının eşleme tabloları |
| B | Karşılaştırmalı test listesi (T-AUTH, T-CRS, T-ASG, T-GRD, T-FILE) ve sonuçları | [WBS-5 §2–6](WBS-5-karsilastirmali-test.md), [wbs5-grd-karşılaştırma](wbs5-grd-karsilastirma.md) |
| C | ADV ve PLAN kabul testleri | [WBS-5 §7–8](WBS-5-karsilastirmali-test.md#7-adv-kabul-testleri-sinem-adv-1--fatma-zehra-adv-2) |
| D | Kanıt bağlantıları (ölçüm betikleri, `evidence/` klasörleri, ölçüm revizyonları) | `ortam/testler/` altı; WBS-6 §1–5'teki bağlantılar |
| E | YZ kayıtları ve COCOMO hesap ayrıntısı | [WBS-3](WBS-3-gelistirme.md), [yz-kaydi-seray](yz-kaydi-seray.md), WBS-4 bölümlerindeki YZ kayıtları |
| F | Süreç modeli kontrol listeleri ve şablonlar | [WBS-7 §3–4](WBS-7-surec-modeli.md#3-yeniden-kullanılabilir-şablonlar-ve-yz-kontrol-noktaları-i̇rem) |
