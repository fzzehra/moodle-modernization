# WBS-6 Kalite Ölçümü ve Değerlendirme

Bu iş paketi yeni sistemi [WBS-1 §6](WBS-1-analiz.md) bölümündeki K1–K18 ölçütleriyle eski sistemle karşılaştırarak ölçer. Her bulgu ilgili mimari kararla ([WBS-2](WBS-2-tasarim.md)) ilişkilendirilir; iyileşmelerin yanında olumsuz etkiler ve sınırlılıklar da yazılır. Kapsam ve sahipler WBS-4–7 iş bölümüne (01.12.2026) göredir.

Herkes yalnızca kendi bölümünü düzenler. Ölçülmemiş bir sonuç ölçülmüş gibi yazılmaz; tahminler "tahmin" diye belirtilir. Eşikler WBS-1 §6'dan aynen alınmıştır.

Her ölçüt satırı şu alanları taşır:

- **Revizyon ve kapsam:** ölçülen yeni sistem commit'i (40 karakter), eski sistem revizyonu, ölçüme giren modüller ve sayfalar.
- **Tarihsel referans (eski):** eski sistemde ölçülen değer ve tarihi.
- **Yeni koşu:** yeni sistemde ölçülen değer ve tarihi.
- **Kanıt:** rapor, günlük veya çıktı dosyasının bağlantısı.
- **Fark ve karar:** eşik karşılandı mı; karşılanmadıysa neden ve ne yapıldı.
- **İlgili mimari karar:** bulguyu açıklayan WBS-2 kararı.

## 1. Güvenlik: K4, K6, K7 (Sinem)

Ayrıntılı yöntem, matris ve ham sonuçlar: [WBS-6 güvenlik ölçümü hazırlığı](wbs6-guvenlik-hazirlik.md). Aşağıdaki değerler o belgedeki 03.12.2026 ölçümlerinden aktarılmıştır. Bu aktarım için tarama yeniden çalıştırılmadı.

| Ölçüt | Eşik | Revizyon ve kapsam | Tarihsel referans (eski) | Yeni koşu | Kanıt | Fark ve karar | İlgili mimari karar |
| --- | --- | --- | --- | --- | --- | --- | --- |
| K4 Yetkisiz erişimin engellenmesi | %100 reddedilir; matris eski sistemle aynı (bilinçli değişiklikler **D** olarak kayıtlı) | Yeni: `47a410518a3ad13285d489cd0bd299a6d05d85ab`. Eski: Moodle 5.3.1 `cfe123f26fc7071981fe949cb16cd5a08a8234f1`. Ortak matris K4-01–K4-07: AUTH/CRS ders ayarı, ders kapsamı, kayıt ve rol, silme, ASG teslim, GRD notlar, FILE indirme. | **13/13 (%100), 03.12.2026.** 10 ret izole Moodle kopyasında yeni koşuyla alındı (`localhost:8186`, debug kapalı, yedekli). 3 ret WBS-1 tarihsel kaydıdır (T-ASG-05, T-GRD-05, T-FILE-04). | **13/13 (%100), 03.12.2026.** Gerçek AUTH oturumu, CSRF belirteci ve geçici PostgreSQL ile çalıştırıldı. Korunan içerik sızıntısı ve yetkisiz yazma yan etkisi yok. Pozitif kontroller paydaya girmedi. | [Yeni sistem sonucu](wbs6-guvenlik-hazirlik.md#k4-ölçüm-sonucu--03122026) · [Eski Moodle karşılaştırması](wbs6-guvenlik-hazirlik.md#k4-eski-moodle-karşılaştırması--03122026) · [Moodle koşu kaydı](../ortam/testler/legacy-comparison/evidence/k4-moodle-missing.json) · [AUTH/CRS/ASG TRX](../TestResults/wbs6-k4-real-auth-retry.trx) · [FILE TRX](../TestResults/wbs6-k4-real-file.trx) | **Karşılandı (ölçülen kapsamda).** Oranlar eşit, matrisin yedi satırı iki sistemde uyumlu. Fark HTTP sözleşmesindedir: Moodle `404`, `303` ve `200` uyarı sayfası; yeni sistem `401`, `403`, `404` ve `400` döndürür. Tam Moodle yetenek kümesi karşılaştırılmadı. ADV ve PLAN matrise girmedi. | Ortak AUTH ve kaynak bağlamlı yetki değerlendirmesi (WBS-2 modüler monolit kararı) |
| K6 Statik güvenlik | Yüksek/kritik 0; bulgu / 1.000 satır ≤ eski | Yeni: `15a4da0d38ddfe123b3dd4c0b4e0c77bea7d0ccf` ve `47a410518a3ad13285d489cd0bd299a6d05d85ab`, `main` push analizleri. Kapsam CodeQL 2.27.6 varsayılan C# kural kümesi (52 kural). Razor, JavaScript ve PHP taranmadı. | **Yok.** CodeQL PHP'yi desteklemez. Eski PHP için statik bulgu yoğunluğu ve satır sayısı ölçülmedi. | **CodeQL: 0 bulgu, yüksek/kritik 0 (03.12.2026).** CWE-117 `cs/log-forging` uyarısı #66 ile `fixed` oldu. Main'de açık CodeQL uyarısı yok. 05.12.2026'daki salt okunur kontrolde güncel `main` (`3ee0f13`) CI analizi de 52 kural ve 0 bulgu gösterdi. | [CodeQL doğrulaması](wbs6-guvenlik-hazirlik.md#k6-codeql-doğrulaması--03122026) · [CodeQL iş akışı](../.github/workflows/codeql.yml) | **Kısmi.** Yüksek/kritik 0 koşulu CodeQL kapsamında sağlanıyor. Bulgu/KLOC karşılaştırması **bekliyor**. SonarCloud iş akışı PR #68'de açık. Proje anahtarları ve yetkilendirme yapılmadığından analiz henüz çalışmadı ve K6 karşılaştırmalı kararı verilmedi. | API hata işleme ara katmanı (CWE-117 düzeltmesi); ASP.NET Core/EF Core parametreli sorgular |
| K7 Dinamik güvenlik | Yüksek risk 0; orta risk ≤ eski | Yeni: `15a4da0d38ddfe123b3dd4c0b4e0c77bea7d0ccf`, ayrı Compose projesi, Development, gerçek AUTH, örnek veri yok. ZAP 2.17.0 aynı imaj digest'i, oturumsuz pasif baseline, `-m 1`. | **Moodle 5.3.1 `localhost:8000`:** 47 URL. Yüksek 1 benzersiz kural (`20020`), orta 2 (`10038` CSP yok, `10202` CSRF belirteci). | **16 URL, 03.12.2026:** yüksek **0**, orta **1** (`10055` CSP eksik yapılandırma). Eski `20020` ve `10202` oluşmadı. | [Yeni ZAP JSON](../ortam/testler/wbs6-k7/evidence/zap/baseline.json) · [Koşu bilgisi](../ortam/testler/wbs6-k7/evidence/zap/run-info.txt) · [Eski ZAP JSON](../ortam/testler/asg-grd/evidence/zap/baseline.json) · [Ayrıntı](wbs6-guvenlik-hazirlik.md#k7-ölçüm-sonucu--03122026) | **Karşılandı (oturumsuz pasif kapsamda).** Yeni sistemin taranan yüzeyi daha dar (16'ya karşı 47 URL). Oturumlu ekranlar, Blazor etkileşimi, `/api/v1` uçları, aktif tarama ve üretim TLS/HSTS ölçülmedi. Kural sayısındaki azalma kısmen bu dar yüzeyden kaynaklanır. | ASP.NET Core/Kestrel ve Blazor sunucu tarafı oluşturma; uygulama tanımlı güvenlik başlığı ara katmanı yok |

### 1.1 Bulgular ve değerlendirme

**Ara değerlendirme.** Nihai değil. K6 SonarCloud karşılaştırması ve oturumlu dinamik tarama tamamlanınca güncellenecek.

- **K4:** Ölçülen yedi matris satırında iki sistem de tüm geçerli yetkisiz denemeleri reddetti. Ret sonrası veri değişmedi. Yeni sistem izin reddini JSON hata koduyla ayırıyor. Moodle hata ayıklama ayarına göre `500` veya `404` sayfası döndürüyor. Bu fark K3 açısından iyileşmedir. WBS-5 ortak çatısındaki 05.12.2026 T-GRD-05 koşusu da GRD satırıyla tutarlı. Moodle DEBUG_DEVELOPER ile yığın izli `500` döndürdü, yeni sistem `400`/`403` döndürdü ve not verisi vermedi ([WBS-5 §5](WBS-5-karsilastirmali-test.md#5-grd-karşılaştırmalı-testleri-sinem)).
- **K6:** CodeQL'in ilk ve tek gerçek bulgusu (CWE-117 günlük sahteciliği) düzeltildi ve kapandı. Bulgu sayısının sıfır olması yalnızca CodeQL'in C# kural kümesini kapsar. Eski sistemle yoğunluk karşılaştırması yapılmadan K6 eşiğinin ikinci koşulu değerlendirilemez.
- **K7:** Eski sistemin yüksek riskli uyarısı ve CSRF belirteci uyarısı yeni sistemde oluşmadı. Yeni sistemde CSP yalnız `frame-ancestors 'self'` içeriyor (`10055`). X-Content-Type-Options, Permissions-Policy ve COOP/COEP/CORP başlıkları iki sistemde de eksik. Bunlar doğrulanmış açık değil, eksik sertleştirmedir.

**Mimari kararlarla ilişki (mevcut bulgular).**

| Karar (WBS-2) | Olumlu etki | Olumsuz etki ve sınırlama |
| --- | --- | --- |
| Modüler monolit ve ortak AUTH | Ortak kimlik ve yetenek değerlendirmesi rol ve kaynak bağlamını modüller arasında tutarlı uyguluyor (K4 7/7 satır uyumlu). | Modüller aynı süreçte çalışır. Bir modüldeki yetki veya veri erişimi hatası diğer modülleri etkileyebilir. |
| EF Core bağlamları ve kapsamlı sorgular | Modül sahipliği, parametreli sorgular ve veritabanı kısıtları yanlış nesne erişimi ve tutarsız yazma riskini azaltıyor. CodeQL'de enjeksiyon bulgusu yok. | Ortak PostgreSQL bağlantısı modül bazında fiziksel yetki yalıtımı sağlamaz. Ham SQL ve modüller arası işlemler statik incelemeye bağlıdır. |
| Oturum ve HTTP sınırı | HttpOnly ve SameSite çerezler, güvenlik damgası, zorunlu parola değiştirme ve ortak API hata işleme var. CWE-117 bu ortak noktada düzeltildi. | Güvenlik damgası diğer oturumları doğrulama aralığı sonunda denetler. Uç gruplarının antiforgery kapsamı ayrıca doğrulanmalı. Yerel HTTP taraması üretim TLS, Secure çerez ve ters vekil başlıklarını ölçmez. |
| ASP.NET Core/Kestrel ve Blazor sunucu tarafı oluşturma | Antiforgery alanı, `SameSite=Strict` çerez, çerçeveleme koruması ve sürümsüz `Server` başlığı gözlendi. Oturumsuz sayfalar korunan veri göndermiyor. | Uygulama tanımlı güvenlik başlığı ara katmanı yok (`10055` ve ortak düşük uyarılar). Etkileşimli Blazor ve oturumlu yüzey pasif baseline taramasında görünmüyor. |

**Bilinen sınırlamalar.** K4 eski oranının 3 reti tarihsel kayıttır. Tam Moodle yetenek kümesi karşılaştırılmadı. K6'da eski PHP temel değeri ve SonarCloud sonucu yok. K7 yalnızca oturumsuz pasif taramadır ve örnek verisiz yeni sistemde çalıştırıldı. ADV ve PLAN bu ölçümlere girmedi; tamamlandıklarında kapsam yeniden değerlendirilecek.

## 2. Performans: K8, K9, K10 (Aslı Ceren)

**Ölçülen uygulama:** `9b99f11a91f2d48601e374cb73ac44d7f6a6e108`; Moodle `cfe123f26fc7071981fe949cb16cd5a08a8234f1`. Koşular 02–03.12.2026 tarihlidir. Bu bölümün güncel `main` (`10d1b1994bf9e39a8ff3ce59ac5036d062e3afee`) ile birleştirilmesi yeni sürümde ölçüm yapıldığı anlamına gelmez.

[Ayrıntılı rapor](WBS-6-performans-asli-ceren.md), [tüm CPU/RAM ve gecikme tabloları](../ortam/testler/wbs6/evidence/TABLES.md), [ham veri denetimi](../ortam/testler/wbs6/evidence/verification.json), [yeniden üretim](../ortam/testler/wbs6/README.md), [envanter](../ortam/testler/wbs6/INVENTORY.md).

**Koşullar:** aynı hostta WSL2/Docker, 8 mantıksal CPU ve yaklaşık 7,66 GiB RAM; uygulama 4 CPU/2 GiB, PostgreSQL 2 CPU/1 GiB, yük üreticisi 2 CPU/3 GiB. Karşı sistem durdurulur. Dört okuma hedefi, 5/50 bağımsız oturum, 10 sn ısınma ve beşer 15 sn tekrar; giriş/setup ölçüm dışıdır. 15 sentetik kullanıcı, 3 ders, 4 ödev, 10 içerikli teslim, 5 sayısal not. Tarihsel WBS-1 mutlak değerleri farklı kota/ortam nedeniyle bu çiftin yerine kullanılmaz. HTML ile içerik-hazır Chromium ölçümü ayrı tutulur.

| Ölçüt | Eşik | Eski–yeni sonuç (02–03.12.2026) | Karar ve sınır | Mimari ilişki |
| --- | --- | --- | --- | --- |
| K8 | p95 ≤ eski; 50 VU p95 ≤ 1.000 ms | HTML 8/8 geçti; yeni 50 VU p95 9,58–61,68 ms. Tarayıcı 5 VU dört hedefte daha düşük p95; 50 VU ders/ödev/not 8.666,38 / 4.418,29 / 9.976,10 ms | HTML protokolünde karşılandı. Tarayıcı 50 VU üç hedef 1 sn sınırını aşar; katalog hatalı/sansürlü, gerçek içerik-hazır p95 kararı yok | Blazor CRS/GRD HTML kabuğu veri-hazır yanıt değildir; ASG SSR, cache ve daha dar işlev kapsamı etkileri profiling ile ayrıştırılmadı |
| K9 | Hata < %1 | HTML eski 0/6.826, yeni 0/16.500. Tarayıcı eski 996/1.507, yeni 11/3.972; yeni katalog 50 VU 11/441 (%2,49) | HTML 8/8 geçti. Tarayıcı katalog 50 VU geçmedi; toplam %0,28 bu senaryodaki başarısızlığı kapatmaz | Aynı hostta 50 context ve 2 CPU üretici kotası sınırlılığı; timeout tek başına backend kusuru diye yorumlanmaz |
| K10 | Ortalama/tepe CPU ve RAM ≤ eski | HTML 5/8; tarayıcı 1/8 tüm kaynak boyutlarında koşulu sağladı. CPU boyutları aşılmadı, RAM artışları var | Genel kabul sağlanmadı. Uygulama ve DB ayrı; örneklenen tepe gerçek sürekli tepe garantisi değildir | DB cache/bellek ve sabit senaryo sırası etkisi olası; bellek sızıntısı veya nedensellik kanıtı yok |

### 2.1 HTML ve tarayıcı p95 karşılaştırması

| Hedef | VU | HTML eski/yeni p95 ms | Tarayıcı eski/yeni p95 ms | Tarayıcı eski/yeni hata % |
| --- | ---: | ---: | --- | ---: |
| Katalog | 5 | 201,29 / 3,72 | 3.160,04 / 1.099,63 | 0 / 0 |
| Katalog | 50 | 3.894,40 / 10,22 | Sansürlü / Sansürlü | 98,01 / 2,49 |
| SENG101 | 5 | 199,87 / 5,60 | 3.695,89 / 586,61 | 0 / 0 |
| SENG101 | 50 | 3.286,82 / 10,44 | Sansürlü / 8.666,38 | 100 / 0 |
| Ödev 1 | 5 | 211,84 / 18,09 | 3.783,00 / 378,07 | 0 / 0 |
| Ödev 1 | 50 | 3.207,08 / 61,68 | Sansürlü / 4.418,29 | 100 / 0 |
| Kişisel not | 5 | 182,43 / 3,54 | 3.402,19 / 691,61 | 0 / 0 |
| Kişisel not | 50 | 2.791,40 / 9,58 | Sansürlü / 9.976,10 | 100 / 0 |

### 2.2 CPU ve RAM karşılaştırması

CPU yüzde (100 = bir mantıksal CPU), RAM MiB. Aşağıdaki örnekler dahil bütün 128 kaynak boyutu karşılaştırması [tam tablolarda](../ortam/testler/wbs6/evidence/TABLES.md) bulunur; olumsuz RAM boyutlarının tamamı ayrıntılı raporda listelenir.

| Katman/hedef/VU | Bileşen | CPU ort. eski/yeni | CPU tepe eski/yeni | RAM ort. eski/yeni | RAM tepe eski/yeni |
| --- | --- | ---: | ---: | ---: | ---: |
| HTML Katalog/5 | app | 52,35 / 3,35 | 81,34 / 23,52 | 138,72 / 142,97 | 140,40 / 149,50 |
| HTML Katalog/5 | db | 10,19 / 0,08 | 13,06 / 0,22 | 29,02 / 25,59 | 42,56 / 26,46 |
| HTML Katalog/50 | app | 394,95 / 4,11 | 408,00 / 5,36 | 462,00 / 148,56 | 506,00 / 161,10 |
| HTML Katalog/50 | db | 69,27 / 0,09 | 99,46 / 0,85 | 59,39 / 26,53 | 81,25 / 27,04 |

### 2.3 Güncel sürüm ve açık doğrulama

160 koşu 05.12.2026 tarihinde ham points/summary/execution kayıtlarıyla yeniden denetlendi; sayılar eşleşti. Bu veri denetimi yeni yük koşusu değildir. Güncel sürüm etkisi ve gerekli tekrarlar [ayrıntılı raporun güncellik bölümünde](WBS-6-performans-asli-ceren.md#güncel-main-ile-uyum-ve-tekrar-ölçüm-kararı--05122026) açıklanır. Güncel main için K8/K9/K10 kararı bekliyor. Ölçüm teslimi, tüm ürün performans kriterlerinin sağlandığı anlamına gelmez.

## 3. Kullanım kolaylığı ve erişilebilirlik: K11, K12 (İrem)

Herkesin arayüz düzeninden sonra ölçülür.

| Ölçüt | Eşik | Revizyon ve kapsam | Tarihsel referans (eski) | Yeni koşu | Kanıt | Fark ve karar | İlgili mimari karar |
| --- | --- | --- | --- | --- | --- | --- | --- |
| K11 Kullanım kolaylığı | Tamamlama ≥ %90; süre ve tıklama ≤ eski; SUS ≥ 68 | | | | | | |
| K12 Erişilebilirlik | Kritik ihlal 0; toplam ≤ eski | | | | | | |

_Bulgular ve değerlendirme: doldurulacak._

## 4. Bakım yapılabilirlik: K5, K13, K14, K15 (Seray)

| Ölçüt | Eşik | Revizyon ve kapsam | Tarihsel referans (eski) | Yeni koşu | Kanıt | Fark ve karar | İlgili mimari karar |
| --- | --- | --- | --- | --- | --- | --- | --- |
| K5 Test kapsamı | Satır ≥ %80, dal ≥ %60 | | | | | | |
| K13 Sürdürülebilirlik | Derece A; tekrar ≤ %3; karmaşıklık ≤ 15 | | | | | | |
| K14 Standartlara uyum | 0 | | | | | | |
| K15 Kod büyüklüğü | ≤ eski (raporlanır) | | | | | | |

_Bulgular ve değerlendirme: doldurulacak._

## 5. Dağıtılabilirlik, efor ve davranış: K16, K18, K1–K3 (Fatma Zehra)

K1–K3 oranları [WBS-5 §9](WBS-5-karsilastirmali-test.md#9-özet-k1k3-fatma-zehra) özetinden alınır. K17 [WBS-3 §3](WBS-3-gelistirme.md#3-yapay-zekâ-destekli-geliştirme-ve-cocomo-elle-tahmini-karşılaştırması) bölümünde hesaplanır.

| Ölçüt | Eşik | Revizyon ve kapsam | Tarihsel referans (eski) | Yeni koşu | Kanıt | Fark ve karar | İlgili mimari karar |
| --- | --- | --- | --- | --- | --- | --- | --- |
| K1 Davranışın korunması | %100 | | | | | | |
| K2 Hataların düzeltilmesi | %100 | | | | | | |
| K3 Hatalı girdiye dayanıklılık | 0 | | | | | | |
| K16 Efor | Gerçek efor < baştan yazma tahmini | | | | | | |
| K17 YZ eforu ve COCOMO elle tahmini karşılaştırması | Raporlanır; eşik yok, karşılaştırma amaçlı | | | | | | |
| K18 Dağıtılabilirlik | `docker compose up` ile çalışır | | | | | | |

_Bulgular ve değerlendirme: doldurulacak._

## 6. Genel değerlendirme (Fatma Zehra)

Diğer ölçümler bitince tamamlanır.

### 6.1 K1–K18 özet tablosu

| Ölçüt | Eşik | Sonuç | Eşik karşılandı mı | İlgili mimari karar | Bölüm |
| --- | --- | --- | --- | --- | --- |

### 6.2 İyileşmeler

_Doldurulacak._

### 6.3 Olumsuz etkiler

_Doldurulacak._

### 6.4 Sınırlılıklar

_Doldurulacak._
