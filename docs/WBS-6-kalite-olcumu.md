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

**Tarihsel 160 koşunun uygulaması:** `9b99f11a91f2d48601e374cb73ac44d7f6a6e108`; Moodle `cfe123f26fc7071981fe949cb16cd5a08a8234f1`. Koşular 02–03.12.2026 tarihlidir. Bu bölümün güncel `main` (`10d1b1994bf9e39a8ff3ce59ac5036d062e3afee`) ile birleştirilmesi yeni sürümde ölçüm yapıldığı anlamına gelmez.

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

### 2.3 Önceki revizyon doğrulaması — 06.12.2026

[Son ayrıntılı rapor](WBS-6-performans-guncel-asli-ceren.md): ölçülen uygulama `faea29755b3b3abe007ba6a7543e6838c9a6131a`, merge edilmemiş ASG arayüz PR #109; taban main `011f1f60e28df7fd1b4abbd984d68996565d4c24`. Sonraki main f790d60 yalnız kullanılmayan migration adımıdır. Önceki160 koşu ve yukarıdaki tablolar9b99f11 tarihsel verisidir. İlk c33aadd80 koşu da ayrı korunur; son revizyon için taze eski/yeni80 resmi50VU koşusu alındı.

Ölçülen sekiz 50 VU katman/hedef eşleşmesinde K8 4/8, K9 8/8, K10 2/8 geçti. Başarısız/sansürlü satırlar aşağıdadır; genel performans kabulü açık kalır.

| Katman/hedef (50 VU) | Eski/yeni p95 ms | Eski/yeni hata % | K8 | K9 | K10 |
| --- | ---: | ---: | --- | --- | --- |
| html / Katalog | 2065.06 / 8.06 | 0.00 / 0.00 | Geçti | Geçti | Geçti |
| html / SENG101 | 2493.44 / 8.22 | 0.00 / 0.00 | Geçti | Geçti | Geçti |
| html / Ödev 1 | 2705.82 / 70.71 | 0.00 / 0.00 | Geçti | Geçti | Geçmedi |
| html / Kişisel not | 2401.44 / 9.46 | 0.00 / 0.00 | Geçti | Geçti | Geçmedi |
| browser / Katalog | Sansürlü / 4001.57 | 98.80 / 0.00 | Geçmedi | Geçti | Geçmedi |
| browser / SENG101 | Sansürlü / 3512.37 | 100.00 / 0.00 | Geçmedi | Geçti | Geçmedi |
| browser / Ödev 1 | Sansürlü / 2212.46 | 100.00 / 0.00 | Geçmedi | Geçti | Geçmedi |
| browser / Kişisel not | Sansürlü / 4271.44 | 100.00 / 0.00 | Geçmedi | Geçti | Geçmedi |

App4CPU/2GiB,DB2CPU/1GiB,üretici4CPU/3GiB. Tarihsel üretici2CPU olduğundan eski160 ile doğrudan hız oranı kurulmaz. 15 kullanıcı/3ders/4ödev/10içerikli teslim/5not ve dosya hashleri doğrulandı; dosya alanları tam eşit değildir. Gerçek ClamAV doğrulaması yükten önce, tarayıcı durdurularak ölçüm yapıldı.5VU yalnız işlevsel pilot, yeni formal5VU performans kabulü yoktur. K11/K12 ölçülmedi.

[CPU/RAM eski–yeni tam tablo](WBS-6-performans-guncel-asli-ceren.md#son-revizyonun-gerçek-sonuçları), [ham denetim](../ortam/testler/wbs6-current-latest/evidence/raw-verification.json), [kapasite sınırlılıkları](../ortam/testler/wbs6-current-latest/evidence/capacity.json), [protokol ve yeniden üretim](../ortam/testler/wbs6-current-latest/README.md). Aynı host, sabit sıra ve sansürlü browser kontrolü sınırlılıktır. Genel kabul açık; başarısız satırlar ve özgün tarihsel başarısızlıklar korunur. Aktif YZ/insan eforu ölçülmedi. Bu önceki teslimin insan incelemesi yapılmış sayılmadı; güncel takip aşağıdadır.

**Kapasite engeli:** yeni browser gruplarında üretici örnek CPU tepeleri %409,55–418,00, kota %400; yeterli üretici kapasitesi doğrulanamadı. Tarayıcı K8 aşımı gözlendi fakat bağımsız sunucu kapasite kabulü sonuçlandırılamaz. Dört tarayıcı hedefi ayrı/kalibre edilmiş üreticiyle eski–yeni yeniden ölçülmelidir. Aynı8CPU hostta kota artırımı yeterli çözüm sayılmadı.

### 2.4 Main 1209694 takip doğrulaması — 06.12.2026

[Gerçek takip raporu](WBS-6-performans-takip-asli-ceren.md): ölçülen uygulama **12096949a23b07edc14f6a33c6c7f69a28ad816c**, #109 dahil altı PR main'e birleşmiştir. Tarihsel9b99f11/160 ve c33aadd/80, faea297/80 kanıtları değiştirilmedi. Raporun merge edilmesi performans kabulü değildir.

Ayrı80 resmi5 VU koşu (HTML/browser × eski/yeni × dört hedef × beş15 sn tekrar),16 işlevsel pilot ve16 ısınma yapıldı. App4 CPU2 GiB,DB2 CPU1 GiB;üretici4 CPU3 GiB. Sayısalfixture/blob SHA256 ve gerçek ClamAV önkontrolü doğrulandı; scanner/test/profiler yük penceresinde durdu. Ham aritmetik1817/1817 geçti. HTML40/40 kapasite kapısı ve dört karşılaştırmada K8/K9/K10 eşikleri geçti. Browser gözlemsel K8/K9 dört hedefte geçti fakat K10 dört hedefte geçmedi;28/40 koşuda throttle nedeniyle browser kapasitesi sonuçlandırılamadı.5 VU'da50 VU'ya ait1 sn mutlak sınır uygulanmadı.

Ayrı6 CPU/50 VU sekiz browser kalibrasyon pilotunda eski4/4, yeni0/4 kapasite kapısı geçti. Yeni üretici tepe %442,35–581,97 ve59throttled period; bu hostta yeterli50 VU kapasitesi doğrulanmadı, yeni resmi50 VU serisi başlatılmadı. Ayrı/kalibre üreticiyle dört hedefin taze eski/yeni beşli tekrarı zorunlu kalır. Pilotlar kabul tekrarı veya önceki4 CPU serisiyle doğrudan hız oranı değildir.

K10 ayrı profil tamamlandı: gerçek System.Runtime CSV, cgroup ve read-only PostgreSQL durum örnekleri; collector exit0, sampler hata0, seçili iş tabloları hashleri aynı. İlk60 sn yeni DB yaklaşık130 MiB/50idle bağlantı tuttu; uzatılmış360 sn gözlemde1bağlantı/30,54 MiB'ye indi. Bu havuz tutulmasıyla ilişkiyi destekler; tek neden veya sızıntı yokluğu kanıtı değildir. Exception sayaçları sıfır değildir, HTTP hata oranıyla karıştırılmaz. Üretim/havuz ayarı değiştirilmedi, varsayılan uygulama geri yüklendi. K10 başarısızlıkları korunur.

[5 VU tam tablolar](../ortam/testler/wbs6-current5/evidence/TABLES.md), [5 VU kapasite](../ortam/testler/wbs6-current5/evidence/capacity.json), [kalibrasyon](../ortam/testler/wbs6-profile/evidence/calibration6cpu/capacity.json), [K10 faz analizi](../ortam/testler/wbs6-profile/evidence/profile-summary.json), [protokol/yeniden üretim](../ortam/testler/wbs6-current5/README.md). Genel performans kabulü açık; K11/K12 ölçülmedi. Aktif YZ/insan süresi ölçülmedi; ek insan onayı beklenmiyor, teknik kapılar otomatik kapanmadı.

**Hedefli5 VU browser tekrarı:** korunmuş varsayılan1209694 uygulamasında yalnız bu katman6 CPU üreticiyle taze eski/yeni40 resmi koşuyla tekrarlandı.40/40 kapasite ve929/929 ham kontrol geçti;0throttle/OOM. Eski/yeni p95 katalog4389,67/268,30;ders4644,30/246,71;ödev4553,26/154,08;not4778,22/292,79ms; tüm hata oranları0. K8 göreli veK9 dört hedefte geçti. **K10 dört hedefte de DB ortalama/tepe RAM nedeniyle geçmedi.** İlk4 CPU serisi silinmedi; HTML kendi4 CPU40 koşusuyla, browser kendi6 CPU40 koşusuyla ayrı değerlendirilir.50 VU engeli sürer. [Tam tablolar](../ortam/testler/wbs6-current5-browser6/evidence/TABLES.md), [kapasite](../ortam/testler/wbs6-current5-browser6/evidence/capacity.json), [ham doğrulama](../ortam/testler/wbs6-current5-browser6/evidence/raw-verification.json). Holm12 duyarlılığı p=0,095238; anlamlılık/üretim kapasitesi kabulü çıkarılmaz.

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
| K1 Davranışın korunması | %100 | Yeni: AUTH `f54e2fedbe35c92fff08a7f7669a288651e6d785` (imaj `sha256:85b6c69df8e8…`; T-AUTH-06 ve 10 aynı imajla, depo HEAD `10d1b1994bf9e39a8ff3ce59ac5036d062e3afee` iken), GRD `0651a2aaa3d7bbb1c9fec8a339db2c369d0e6e44`. Eski: Moodle 5.3.1 `cfe123f26fc7071981fe949cb16cd5a08a8234f1`, yerel moodle-docker. Kapsam: WBS-5'te iki sistemin de yeni koşuyla çalıştırıldığı K sınıfı senaryolar (T-AUTH-01–09, T-GRD-03, T-GRD-05). CRS, ASG, FILE yok. | Moodle her senaryoda referanstır (beklenen davranış); ayrı oran yoktur. | **10/11 (%90,9), 05.12.2026.** AUTH 9/9 Aynı; GRD 1/2 (T-GRD-03 Fark). | [WBS-5 §9](WBS-5-karsilastirmali-test.md#9-özet-k1k3-fatma-zehra) · [AUTH ve GRD kayıtları](../ortam/testler/karsilastirma/evidence/) · [T-GRD-03](../ortam/testler/karsilastirma/evidence/t-grd-03/tablo.md) | **Karşılanmadı (ölçülen kapsamda).** T-GRD-03'te öğrenci kapsamı aynı, ancak yeni not defteri ödeve puan girilmeden kalem göstermiyor (WBS-5 §5.3). Karar bekliyor: bilinçli fark olarak kayda geçmek ya da GRD-BUG ile düzeltmek. Moodle tarafı tarihsel olan 4 GRD senaryosu (dördü Aynı) sayılmadı. | Modüler monolit ve modül sınırları: ASG–GRD bağı yalnız `IAssignmentQuery` (tek ödev sorgusu); ödev oluşturma GRD'ye iletilmiyor. Ortak AUTH (ASP.NET Core Identity) AUTH davranışını korudu. |
| K2 Hataların düzeltilmesi | %100 | Kapsam: WBS-5 yeni koşulu D sınıfı senaryolar. Şu an yok; D testleri CRS (Seray) ve FILE (T-FILE-08, T-FILE-10; Aslı Ceren) bölümlerinde. | — | **Ölçülmedi (0 senaryo).** | [WBS-5 §9](WBS-5-karsilastirmali-test.md#9-özet-k1k3-fatma-zehra) | **Bekliyor.** CRS ve FILE karşılaştırmalı testleri gelince hesaplanacak. | — |
| K3 Hatalı girdiye dayanıklılık | 0 | Yeni: AUTH `f54e2fedbe35c92fff08a7f7669a288651e6d785` (imaj `sha256:85b6c69df8e8…`; T-AUTH-06 ve 10 aynı imajla, depo HEAD `10d1b1994bf9e39a8ff3ce59ac5036d062e3afee` iken), GRD `0651a2aaa3d7bbb1c9fec8a339db2c369d0e6e44`. Eski: Moodle 5.3.1 `cfe123f26fc7071981fe949cb16cd5a08a8234f1`, yerel moodle-docker. Kapsam: K1 satırındaki 11 senaryo ve T-AUTH-10; ret, kabul ve okuma yanıtları (geçersiz kimlik bilgisi, kilitli ve askıdaki hesap, yetkisiz istek, başka öğrencinin kimliği). Sınır değer ve hatalı form verisi çatıda yok. | **Moodle, yerel ayar (`config.php`: DEBUG_DEVELOPER, `debugdisplay=1`), 05.12.2026:** 3 sayfa (4 yanıt) HTTP 500 ve yığın izi: `course/edit.php`, `grade/report/user`, `grade/report/grader`. **Moodle, WBS-1 ön koşulu (debug=0, debugdisplay=0; `config.php` geçici değiştirildi), 05.12.2026:** `course/edit.php` 404, yığın izi yok (0/1). İki GRD sayfası debug kapalı izole kopyada 03.12'de 404 (tarihsel). | **0 / 29 yanıt, 05.12.2026.** 5xx yok, yığın izi yok. Ret yanıtları 400, 401 ve 403 ile JSON hata gövdesidir. | [T-AUTH-10, debug=0](../ortam/testler/karsilastirma/evidence/t-auth-10/tablo.md) · [T-AUTH-10, DEBUG_DEVELOPER](../ortam/testler/karsilastirma/evidence/t-auth-10/debug-gelistirici/kayit.json) · [ayar kaydı](../ortam/testler/karsilastirma/evidence/t-auth-10/gecici_ayar.json) · [T-GRD-05](../ortam/testler/karsilastirma/evidence/t-grd-05/tablo.md) | **Yeni sistem karşılandı (ölçülen kapsamda).** Moodle'daki 500 ve yığın izleri yerel geliştirici ayarından gelir: Moodle'ın davranışı yapılandırmaya bağlıdır, yeni sistemin değildir. Üretim benzeri ayarda ölçülen tek Moodle sayfası da 0 verdi. | Ortak API hata ara katmanı (`ApiErrorMiddleware`): hata gövdesi `{"error":{"code","message"}}`, yığın izi dönmez. |
| K16 Efor | Gerçek efor < baştan yazma tahmini | Yeni: `558a2ff0b6f8bcd0d652b36177fa0bc4fd9edb35` (proje geneli). Kapsam: `src/` üretim kodu, WBS-3 §3 satır kuralları (boş ve yorum hariç; Migrations, `*.Designer.cs` hariç); 47a4105'te WBS-3 §3 sayımıyla birebir aynı (294 dosya, 8.121 satır). Model: COCOMO II Post-Architecture, baştan yazma; beş ölçek faktörü ve bütün efor çarpanları Nominal (varsayım, §5.2). Eski: uygulanmaz. | **Yok.** Moodle için geliştirme eforu verisi yok; K16 yalnız yeni sistemin eforunu tahminle karşılaştırır. | **Baştan yazma tahmini (tahmin), 05.12.2026:** 8.789 SLOC → 32,09 kişi-ay, **4.878,0 saat**. **Gerçek efor:** ekip saat kaydı yok. Yalnız WBS-3 §3'te YZ efor kaydı olan 8 satır var: ~10,9 saat / 3.633,0 saat (6.723 SLOC, aynı model) = **0,0030** (kısmi). | [Betik](../ortam/testler/wbs6-k16/sloc_cocomo.py) · [main ölçümü](../ortam/testler/wbs6-k16/evidence/sloc-558a2ff.json) · [47a4105 ölçümü](../ortam/testler/wbs6-k16/evidence/sloc-47a4105.json) | **Bekliyor.** Gerçek efor yalnız YZ kayıtlı kodlama süresidir. Analiz, tasarım, karşılaştırmalı test ve belge eforu (WBS-1, 2, 5, 6) ve 3 satırın YZ eforu (ASG §1.4/§2.4, FILE §2.4) yok. Tahmin ise tam geliştirme eforudur. Oranın çok küçük olması büyük ölçüde bu kapsam farkından gelir. | YZ destekli dönüşüm süreci (WBS-2 §4.4): bütün kod YZ ile yazılır; modüler monolit modülleri ayrı satırlarda ölçülebilir kıldı. |
| K17 YZ eforu ve COCOMO elle tahmini karşılaştırması | Raporlanır; eşik yok, karşılaştırma amaçlı | | | | | | |
| K18 Dağıtılabilirlik | `docker compose up` ile çalışır | Yeni: depo HEAD `558a2ff0b6f8bcd0d652b36177fa0bc4fd9edb35`, `docker compose -f docker/docker-compose.yml up --build` (yalıtım için `-p wbs6k18`, süre için `-d`), boş birimler, örnek veri kapalı. Eski: Moodle 5.3.1 `cfe123f26fc7071981fe949cb16cd5a08a8234f1`, moodle-docker (WSL). Aynı makine, Docker 29.6.2, Compose 5.3.1. Temel imajlar yerelde; çekme süresi dahil değil. | **05.12.2026:** Tek komutla kurulmaz: ortam değişkenleri, Moodle kaynağı, `up -d`, `install_database.php`, composer ve örnek veri ayrı adımlardır (ortam/README.md). Sıcak açılış (`stop` + `start` → giriş sayfası 200): **3,5 / 1,9 / 2,0 sn**. İmajlar (sıkıştırılmış / diskte): moodle-php-apache 401,7 MB / 1,64 GB + postgres 167,4 MB / 671 MB = **569,0 MB / ~2,31 GB**. Kaynak ağacı ayrıca 653,0 MB (bağlı klasör). Varsayılan test yardımcıları (selenium, exttests, mailpit) 1.134,4 MB / ~3,77 GB. Soğuk kurulum ölçülmedi (`down` veritabanını siler). | **05.12.2026: Tek komutla çalıştı** (çıkış 0). Boş veritabanında migration'lar kendiliğinden uygulandı. Soğuk (boş birimler, derleme önbellekte) → health 200: **25,3 sn**, `/login` 200: 26,4 sn. Önbelleksiz derleme ayrıca 75,8 sn. Sıcak (`stop` + `start` → health 200): **11,6 / 11,7 / 11,6 sn**. Var olmayan kullanıcıyla giriş: 401 `invalid_credentials`. ClamAV'ı uygulama beklemez; 3. sıcak başlangıçtan 15,4 sn sonra sağlıklı. İmajlar (sıkıştırılmış / diskte): uygulama 104,0 MB / ~365 MB + postgres 167,4 MB / 671 MB + ClamAV 160,1 MB / 406 MB = **431,4 MB / ~1,44 GB**. | [Yeni sistem kaydı](../ortam/testler/wbs6-k18/evidence/yeni/NOT.md) · [sonuçlar](../ortam/testler/wbs6-k18/evidence/yeni/sonuclar.txt) · [Moodle kaydı](../ortam/testler/wbs6-k18/evidence/moodle/NOT.md) · [sonuçlar](../ortam/testler/wbs6-k18/evidence/moodle/sonuclar.txt) · [Betikler](../ortam/testler/wbs6-k18/) · [Başarısız ilk deneme](../ortam/testler/wbs6-k18/evidence/deneme-1-port-hatasi/NOT.md) | **Karşılandı.** Yeni sistem tek komutla, ek ortam değişkeni ve elle kurulum adımı olmadan çalışıyor. Çalışma için gereken imajlar eskiden küçük (431,4 MB'a karşı 569,0 MB sıkıştırılmış; kaynak ağacı yeni sistemde imajın içinde). Sıcak açılış eskiden yavaş (~11,6 sn'ye karşı ~2 sn). Nedeni ayrıca ölçülmedi; .NET başlangıcı ve başlangıçtaki migration denetimi olası etkenlerdir (tahmin). Ölçümler yerel ve tek tekrarlıdır (soğuk 1, sıcak 3). | Modüler monolit, tek dağıtım birimi (WBS-2 §2, §2.6); Docker Compose ile uygulama + PostgreSQL 17 + ClamAV; başlangıçta migration (`Database:Initialize`). |

### 5.1 Bulgular ve değerlendirme: K1–K3

- **Ölçüm ayarı (K3).** Yerel Moodle `config.php`'de geliştirici hata ayıklama modunda çalışıyor (`$CFG->debug = (E_ALL); // DEBUG_DEVELOPER`, `$CFG->debugdisplay = 1;`). `m_config`'teki `debug=0` bu yüzden geçersiz. Bu ayarda Moodle yetki hatalarını HTTP 500 ve yığın izli hata ayıklama sayfasıyla gösterir; yığın izi sunucu dosya yollarını ve satırlarını açıklar (ör. `public/lib/accesslib.php:875`). WBS-1 ön koşulu `debug=0`, `debugdisplay=0`'dır. T-AUTH-10 bu ön koşulla da koşuldu: `config.php` geçici olarak değiştirildi, koşudan sonra geri yüklendi ve bayt bayt özgünle aynı olduğu doğrulandı (WBS-5 §2.1). Bu ayarda aynı istek HTTP 404 ve yığın izsiz hata sayfası verdi. Bu nedenle Moodle'ın K3 sayısı ayara göre ayrı yazıldı. Diğer Moodle sayfaları yalnızca geliştirici ayarıyla ölçüldü.
- **K1.** Ölçülen 11 K sınıfı senaryonun 10'u Aynı. AUTH'un 9 senaryosunun tamamı korundu. T-AUTH-06'da kilitleme davranışı aynı; eşik (Moodle 3 site ayarı, yeni sistem sabit 5) ve kilit açma yolu yapılandırma farkıdır. Tek sapma T-GRD-03'teki not kalemidir. Kapsam dar: CRS, ASG ve FILE karşılaştırmalı testleri gelmeden K1 nihai değildir.
- **K2.** WBS-5'te yeni koşulu D sınıfı senaryo olmadığından ölçülmedi.
- **K3.** Yeni sistemde 29 yanıtın hiçbiri 5xx veya yığın izi içermedi. Bu sonuç §1.1'deki K4 değerlendirmesiyle tutarlıdır: Moodle izin reddini ayara göre 500 veya 404 ile verir, yeni sistem JSON hata koduyla verir.
- **Ölçüm notu.** Çatının yığın izi deseni Moodle'ın her sayfasındaki JS dil dizgilerine (`"stacktrace":"Stack trace"`) takılıyordu. T-AUTH-10'un debug=0 koşusunda yanlış pozitif verdi; desen düzeltildi. Önceki "yığın izi var" kayıtlarının hepsi HTTP 500 hata ayıklama sayfasıdır, sonuç değişmedi (WBS-5 §2.3).

### 5.2 Bulgular ve değerlendirme: K16, K18

- **K16 yöntemi.** WBS-1 §6 tanımına göre COCOMO II Post-Architecture baştan yazma modeli kullanıldı: PM = 2,94 × KSLOC^E × EAF, E = 0,91 + 0,01 × ΣSF. Varsayımlar: beş ölçek faktörü (PREC, FLEX, RESL, TEAM, PMAT) ve bütün efor çarpanları Nominal kabul edildi, yani ΣSF = 18,97, E = 1,0997 ve EAF = 1,0; 1 kişi-ay = 152 saat. Projeye özgü faktör derecelendirmesi yapılmadı. Uyarlama modeli uygulanmaz, çünkü Moodle kodu yeniden kullanılmadı ve bütün kod C# ile yeniden yazıldı. Satırlar betikle git revizyonundan sayıldı; 47a4105'te WBS-3 §3'teki dosya sayısını (294), üretim (8.121) ve test (12.644) satırlarını birebir verdi. Main'de (558a2ff) WBS-4 kodu (PLAN, ADV, parola doğrulayıcı) eklendiği için üretim kodu 8.789 satırdır. YZ eforunun Basic COCOMO ile karşılaştırması K17'dedir ([WBS-3 §3](WBS-3-gelistirme.md#3-yapay-zekâ-destekli-geliştirme-ve-cocomo-elle-tahmini-karşılaştırması)).
- **K16 sonucu.** Baştan yazma tahmini 4.878,0 saattir (32,09 kişi-ay; tahmin). Gerçek ekip eforu kaydı olmadığından eşik değerlendirilemedi; karar bekliyor. Kayıtlı tek gerçek efor WBS-3'teki 8 satırın YZ süresidir (~10,9 saat). Bunun aynı kodun COCOMO II tahminine oranı 0,0030'dir. Bu oran gerçek eforun tamamını değil yalnız YZ ile kodlama süresini içerir; analiz, tasarım, test ve belge eforu ile 3 satırın eforu eksiktir. COCOMO modelleri bu büyüklükte kodda yüksek tahmin verir (WBS-3 §3 sınırlılıkları). Bu yüzden oran gösterge olarak okunmalıdır, eşiğin karşılandığına kanıt değildir.
- **K18.** Yeni sistem tek komutla, boş veritabanından çalışır hâle geldi (soğuk 25,3 sn). Moodle'ın ilk kurulumu birden çok elle adım ve ortam değişkeni gerektirir. Çalışma için gereken imajlar yeni sistemde daha küçüktür. Sıcak açılışta Moodle daha hızlıdır (~2 sn'ye karşı ~11,6 sn). Bu, K18 eşiğini etkilemez ama yeniden başlatmada kısa bir kesinti süresi demektir.
- **Ölçümde görülen sorunlar.** (1) İlk denemede `modern-db` 55432 portunu bağlayamadı: port Windows'un dışlanmış port aralığına düşmüştü, WinNAT yeniden başlatılarak çözüldü. Bu, Windows + Docker Desktop'a özgü bir ortam sorunudur; sabit host portu yayımlamak yeni sistemi bu tür çakışmalara açık tutar. (2) Örnek veri açıkken (`SEED_SAMPLE_DATA=true`) uygulama ClamAV hazır olmadan başlarsa çöker (bilinen başlangıç hatası, Seray'a bildirildi). `depends_on` ClamAV'ın sağlığını beklemez. Ölçüm örnek veri kapalıyken yapıldığı için sonuçlar bundan etkilenmedi. Ölçülen revizyondan sonra PR #96 (`dff5292`) örnek veri yükleyicisine ClamAV bekleme süresi ekledi (`Seed__ScannerWaitSeconds`, varsayılan 180 sn; dolarsa dosya tohumlaması atlanır, uygulama açılır). Bu düzeltmeyle K18 yeniden ölçülmedi.
- **Sınırlılıklar.** Tek makine, yerel imaj önbelleği (çekme süresi yok), soğuk açılış 1 kez, sıcak 3 kez. Moodle'ın soğuk kurulumu ölçülmedi. Sağlık ucu yalnız uygulamanın ayakta olduğunu söyler; veritabanı hazırlığı migration sırası ve giriş denemesiyle (401) dolaylı doğrulandı.

_K17 bulguları: doldurulacak._

## 6. Genel değerlendirme (Fatma Zehra)

**Ara değerlendirme (05.12.2026).** Bu bölüm yalnızca bu belgede ve `main`'deki kanıtlarda ölçülmüş değerleri özetler. Ayrıntılar sahiplerin bölümlerindedir: [§1 Güvenlik (Sinem)](#1-güvenlik-k4-k6-k7-sinem), [§2 Performans (Aslı Ceren)](#2-performans-k8-k9-k10-aslı-ceren), [§3 Kullanım kolaylığı ve erişilebilirlik (İrem)](#3-kullanım-kolaylığı-ve-erişilebilirlik-k11-k12-i̇rem), [§4 Bakım yapılabilirlik (Seray)](#4-bakım-yapılabilirlik-k5-k13-k14-k15-seray), [§5 Dağıtılabilirlik, efor ve davranış (Fatma Zehra)](#5-dağıtılabilirlik-efor-ve-davranış-k16-k18-k1k3-fatma-zehra). Henüz ölçülmemiş ölçütler "Bekliyor" olarak bırakıldı; bunlar için tahmin yazılmadı. Bölüm, bekleyen satırlar doldurulunca güncellenecek.

### 6.1 K1–K18 özet tablosu

| Ölçüt | Eşik | Eski | Yeni | Karar | Kanıt | İlgili mimari karar (WBS-2) |
| --- | --- | --- | --- | --- | --- | --- |
| K1 Davranışın korunması | %100 | Referans (beklenen davranış) | 10/11 (%90,9): AUTH 9/9, GRD 1/2 | **Karşılanmadı (ölçülen kapsamda).** T-GRD-03 kalem farkı | [§5](#5-dağıtılabilirlik-efor-ve-davranış-k16-k18-k1k3-fatma-zehra) · [WBS-5 §9](WBS-5-karsilastirmali-test.md#9-özet-k1k3-fatma-zehra) | [§2.1](WBS-2-tasarim.md#21-genel-yaklaşım) modül sınırları, [§3.5.1](WBS-2-tasarim.md#351-veri-tasarımı) not kalemi |
| K2 Hataların düzeltilmesi | %100 | — | Ölçülmedi (0 senaryo) | Bekliyor (sahip: Fatma Zehra; D sınıfı testler: Seray CRS, Aslı Ceren FILE) | [§5](#5-dağıtılabilirlik-efor-ve-davranış-k16-k18-k1k3-fatma-zehra) | — |
| K3 Hatalı girdiye dayanıklılık | 0 | Debug=0: 0/1 sayfa; yerel DEBUG_DEVELOPER: 3 sayfa (4 yanıt) 500 ve yığın izi | 0/29 yanıt | **Karşılandı (ölçülen kapsamda)** | [§5](#5-dağıtılabilirlik-efor-ve-davranış-k16-k18-k1k3-fatma-zehra) · [T-AUTH-10](../ortam/testler/karsilastirma/evidence/t-auth-10/tablo.md) | [§2.2](WBS-2-tasarim.md#22-katmanlar) tek tip hata gövdesi |
| K4 Yetkisiz erişimin engellenmesi | %100; matris eskiyle aynı | 13/13 (%100) | 13/13 (%100) | **Karşılandı (ölçülen kapsamda)** | [§1](#1-güvenlik-k4-k6-k7-sinem) · [Ayrıntı](wbs6-guvenlik-hazirlik.md#k4-ölçüm-sonucu--03122026) | [§2.4](WBS-2-tasarim.md#24-kimlik-doğrulama-ve-yetkilendirme-yaklaşımı) ilke tabanlı yetki, [§2.1](WBS-2-tasarim.md#21-genel-yaklaşım) ortak AUTH |
| K5 Test kapsamı | Satır ≥ %80, dal ≥ %60 | — | — | Bekliyor (sahip: Seray) | [§4](#4-bakım-yapılabilirlik-k5-k13-k14-k15-seray) | — |
| K6 Statik güvenlik | Yüksek/kritik 0; bulgu/KLOC ≤ eski | Ölçülmedi (CodeQL PHP desteklemez) | CodeQL C#: 0 bulgu | Kısmi: yüksek/kritik 0 sağlandı; bulgu/KLOC karşılaştırması Bekliyor (sahip: Sinem) | [§1](#1-güvenlik-k4-k6-k7-sinem) · [CodeQL](wbs6-guvenlik-hazirlik.md#k6-codeql-doğrulaması--03122026) | [§1.4](WBS-2-tasarim.md#14-seçilen-teknoloji-yığını) EF Core parametreli sorgular, [§2.2](WBS-2-tasarim.md#22-katmanlar) API hata katmanı |
| K7 Dinamik güvenlik | Yüksek 0; orta ≤ eski | 47 URL: yüksek 1, orta 2 | 16 URL: yüksek 0, orta 1 | **Karşılandı (oturumsuz pasif kapsamda)** | [§1](#1-güvenlik-k4-k6-k7-sinem) · [ZAP](../ortam/testler/wbs6-k7/evidence/zap/baseline.json) | [§1.4](WBS-2-tasarim.md#14-seçilen-teknoloji-yığını) ASP.NET Core/Blazor; güvenlik başlığı ara katmanı yok |
| K8 Yanıt süresi | p95 ≤ eski; 50 VU'da ≤ 1.000 ms | WBS-1 §8: 50 VU p95 1.249–1.615 ms | — | Bekliyor (sahip: Aslı Ceren) | [§2](#2-performans-k8-k9-k10-aslı-ceren) | — |
| K9 Yük altında hata | < %1 | WBS-1 §8: %0 | — | Bekliyor (sahip: Aslı Ceren) | [§2](#2-performans-k8-k9-k10-aslı-ceren) | — |
| K10 Kaynak kullanımı | ≤ eski | WBS-1 §8 | — | Bekliyor (sahip: Aslı Ceren) | [§2](#2-performans-k8-k9-k10-aslı-ceren) | — |
| K11 Kullanım kolaylığı | Tamamlama ≥ %90; süre ve tıklama ≤ eski; SUS ≥ 68 | — | — | Bekliyor (sahip: İrem) | [§3](#3-kullanım-kolaylığı-ve-erişilebilirlik-k11-k12-i̇rem) | — |
| K12 Erişilebilirlik | Kritik 0; toplam ≤ eski | — | — | Bekliyor (sahip: İrem) | [§3](#3-kullanım-kolaylığı-ve-erişilebilirlik-k11-k12-i̇rem) | — |
| K13 Sürdürülebilirlik | Derece A; tekrar ≤ %3; karmaşıklık ≤ 15 | — | — | Bekliyor (sahip: Seray) | [§4](#4-bakım-yapılabilirlik-k5-k13-k14-k15-seray) | — |
| K14 Standartlara uyum | 0 | — | — | Bekliyor (sahip: Seray) | [§4](#4-bakım-yapılabilirlik-k5-k13-k14-k15-seray) | — |
| K15 Kod büyüklüğü | ≤ eski (raporlanır) | — | — | Bekliyor (sahip: Seray) | [§4](#4-bakım-yapılabilirlik-k5-k13-k14-k15-seray) | — |
| K16 Efor | Gerçek efor < baştan yazma tahmini | Uygulanmaz | Tahmin 4.878,0 saat (tahmin); gerçek efor yalnız YZ kodlama süresi, kısmi (0,0030) | Bekliyor (sahip: Fatma Zehra; ekip efor kaydı yok) | [§5.2](#52-bulgular-ve-değerlendirme-k16-k18) · [ölçüm](../ortam/testler/wbs6-k16/evidence/sloc-558a2ff.json) | [§4.4](WBS-2-tasarim.md#44-yapay-zekâ-destekli-geliştirme-eforunun-cocomo-tahminiyle-karşılaştırma-tasarımı) YZ destekli süreç |
| K17 YZ eforu ve COCOMO karşılaştırması | Eşik yok, raporlanır | Uygulanmaz | Efor kaydı olan 8 satır: ~10,9 saat / 2.697,7 saat (Basic COCOMO, tahmin) = 0,0040; toplam satır Bekliyor | Bekliyor (sahip: Fatma Zehra; ASG §1.4, §2.4 ve FILE §2.4 eforları: Aslı Ceren) | [WBS-3 §3](WBS-3-gelistirme.md#3-yapay-zekâ-destekli-geliştirme-ve-cocomo-elle-tahmini-karşılaştırması) | [§4.4](WBS-2-tasarim.md#44-yapay-zekâ-destekli-geliştirme-eforunun-cocomo-tahminiyle-karşılaştırma-tasarımı) |
| K18 Dağıtılabilirlik | `docker compose up` ile çalışır | Tek komutla kurulmaz; imaj 569,0 MB; sıcak açılış ~2 sn | Tek komut; imaj 431,4 MB; soğuk 25,3 sn, sıcak ~11,6 sn | **Karşılandı** | [§5.2](#52-bulgular-ve-değerlendirme-k16-k18) · [kayıt](../ortam/testler/wbs6-k18/evidence/yeni/NOT.md) | [§2.1](WBS-2-tasarim.md#21-genel-yaklaşım) tek dağıtım birimi, [§2.6](WBS-2-tasarim.md#26-dağıtım-diyagramı) Compose |

**Durum:** 18 ölçütün 5'i karara bağlandı (K1 karşılanmadı; K3, K4, K7, K18 karşılandı). 13'ü bekliyor: Aslı Ceren 3 (K8–K10), İrem 2 (K11, K12), Seray 4 (K5, K13–K15), Sinem 1 (K6 karşılaştırması), Fatma Zehra 3 (K2: Seray ve Aslı Ceren'in D testlerine bağlı; K16: ekip efor kaydı; K17: Aslı Ceren'in eforlarına bağlı).

K8 için not: FILE-NFR-01 kapsamında tek bir uçta (dosya indirme, 50 VU) ayrı bir ölçüm var ([sonuçlar](../ortam/testler/file-nfr01/results.md)). Bu ölçüm WBS-1 §8'deki K8 senaryolarının tekrarı olmadığı için K8 kararına sayılmadı.

### 6.2 İyileşmeler

- **Hata yanıtları (K3).** Yeni sistem 29 ret, kabul ve okuma yanıtında hiç 5xx veya yığın izi vermedi. Moodle'ın bu davranışı debug ayarına bağlıdır. Neden: API katmanındaki tek tip hata gövdesi kararı ([WBS-2 §2.2](WBS-2-tasarim.md#22-katmanlar), `ApiErrorMiddleware`).
- **Yetki (K4).** Ret oranı iki sistemde de %100'dür ve matrisin yedi satırı uyumludur. Yeni sistem reddi JSON hata koduyla ayırır. Neden: ortak AUTH ve ilke tabanlı yetkilendirme ([§2.4](WBS-2-tasarim.md#24-kimlik-doğrulama-ve-yetkilendirme-yaklaşımı)).
- **Dinamik güvenlik (K7).** Moodle'ın yüksek riskli uyarısı (`20020`) ve CSRF belirteci uyarısı (`10202`) yeni sistemde oluşmadı. Neden: ASP.NET Core antiforgery ve çerez ayarları ([§1.4](WBS-2-tasarim.md#14-seçilen-teknoloji-yığını)). Taranan yüzey daha dar olduğu için bu iyileşme kısmidir (§6.4).
- **Dağıtım (K18).** Yeni sistem tek komutla ve elle kurulum adımı olmadan boş veritabanından çalışır. Çalışma için gereken imajlar daha küçüktür: sıkıştırılmış 431,4 MB'a karşı 569,0 MB. Neden: tek dağıtım birimi ve başlangıçta migration ([§2.1](WBS-2-tasarim.md#21-genel-yaklaşım), [§2.6](WBS-2-tasarim.md#26-dağıtım-diyagramı)).

### 6.3 Olumsuz etkiler

- **Not defteri kalemi (K1, T-GRD-03).** Yeni not defteri, ödeve puan girilmeden kalem göstermiyor. Moodle ise ödev oluşturulunca kalemi gösteriyor. K1 bu yüzden 10/11 kaldı. Bulgu iki kararla ilgilidir. Modül sınırı kararına göre ASG–GRD bağı yalnız arayüzle kurulur ve ödev oluşturma GRD'ye iletilmez ([§2.1](WBS-2-tasarim.md#21-genel-yaklaşım)). Veri tasarımı ise yalnız "bir ödev için tek ana kalem" der; kalemin ne zaman oluşacağını belirtmez ([§3.5.1](WBS-2-tasarim.md#351-veri-tasarımı)). Bu davranış bilinçli bir fark olarak yazılı değildir. Kayda geçme mi, GRD-BUG ile düzeltme mi karar bekliyor.
- **Yeniden başlatma süresi (K18).** Sıcak açılış Moodle'dan yavaştır (~11,6 sn'ye karşı ~2 sn). Bu, yeniden başlatmada daha uzun kesinti demektir. Nedeni ölçülmedi. .NET başlangıcı ve başlangıçtaki migration denetimi olası etkenlerdir (tahmin). İlgili kararlar: tek dağıtım birimi ve `Database:Initialize` ile başlangıçta migration ([§2.1](WBS-2-tasarim.md#21-genel-yaklaşım), [§2.6](WBS-2-tasarim.md#26-dağıtım-diyagramı)).
- **Başlangıç bağımlılığı (K18).** Örnek veri açıkken uygulama ClamAV hazır olmadan başlarsa çöküyordu. Compose `depends_on` ClamAV'ın sağlığını beklemez ([§2.6](WBS-2-tasarim.md#26-dağıtım-diyagramı)). PR #96 bekleme süresi ekledi, ancak K18 bu düzeltmeyle yeniden ölçülmedi.
- **Güvenlik başlıkları (K7).** CSP eksik yapılandırılmış (`10055`). Uygulama tanımlı bir güvenlik başlığı ara katmanı yoktur. Bu, Kestrel ve Blazor varsayılanlarına dayanma kararının sonucudur ([§1.4](WBS-2-tasarim.md#14-seçilen-teknoloji-yığını), [§1.1](#11-bulgular-ve-değerlendirme)).
- **HTTP sözleşmesi (K4).** WBS-2 §2.4 yetkisiz isteğe `404` öngörür. Yeni sistem ise duruma göre `401`, `403`, `404` ve `400` döndürür ([§1](#1-güvenlik-k4-k6-k7-sinem)). Ret oranını etkilemez, ancak tasarımdan bir sapmadır.

### 6.4 Sınırlılıklar

- **K16'nın gerçek efor tarafı ölçülemedi.** Ekip saat kaydı tutulmadı. Elde yalnız WBS-3'teki YZ ile kodlama süreleri var. Analiz, tasarım, test ve belge eforu yok ([§5.2](#52-bulgular-ve-değerlendirme-k16-k18)).
- **COCOMO küçük kodda yüksek tahmin verir.** K16 (COCOMO II) ve K17 (Basic COCOMO) oranları kesin ölçüm değil, gösterge olarak okunmalıdır ([WBS-3 §3](WBS-3-gelistirme.md#3-yapay-zekâ-destekli-geliştirme-ve-cocomo-elle-tahmini-karşılaştırması)). Gerçek efor kayıtlarında insan süresi ile modelin çalışma süresi her zaman ayrıştırılamadı.
- **Moodle'ın yerel kurulumu geliştirici debug modundadır.** `config.php`'de DEBUG_DEVELOPER ve `debugdisplay=1` açıktır. WBS-1 ön koşulu (debug=0) ile yalnız T-AUTH-10 koşuldu. İki GRD sayfasının debug kapalı sonucu 03.12 tarihli tarihsel kayıttır ([§5.1](#51-bulgular-ve-değerlendirme-k1k3)).
- **Örneklem küçüktür.** K1 ve K3 yalnız AUTH ve GRD'nin 11–12 senaryosunu kapsar; CRS, ASG ve FILE yoktur. K4 eski oranının 3 reti tarihsel kayıttır. K7 yalnızca oturumsuz pasif taramadır (yeni 16, eski 47 URL). K18 tek makinede ölçüldü: soğuk açılış 1, sıcak açılış 3 kez.
- **Kapsam dışı modüller.** ADV ve PLAN K4, K6 ve K7 ölçümlerine girmedi ([§1.1](#11-bulgular-ve-değerlendirme)).
