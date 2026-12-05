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

WBS-1 §8'deki k6 senaryoları yeni sistemde aynı koşullarda tekrarlanır.

| Ölçüt | Eşik | Revizyon ve kapsam | Tarihsel referans (eski) | Yeni koşu | Kanıt | Fark ve karar | İlgili mimari karar |
| --- | --- | --- | --- | --- | --- | --- | --- |
| K8 Yanıt süresi | p95 ≤ eski; 50 eş zamanlı kullanıcıda p95 ≤ 1.000 ms | | | | | | |
| K9 Yük altında hata | < %1 | | | | | | |
| K10 Kaynak kullanımı | ≤ eski | | | | | | |

_Bulgular ve değerlendirme: doldurulacak._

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
| K16 Efor | Gerçek efor < baştan yazma tahmini | Yeni: `558a2ff0b6f8bcd0d652b36177fa0bc4fd9edb35` (proje geneli). Kapsam: `src/` üretim kodu, WBS-3 §3 satır kuralları (boş ve yorum hariç; Migrations, `*.Designer.cs` hariç); 47a4105'te WBS-3 §3 sayımıyla birebir aynı (294 dosya, 8.121 satır). Model: COCOMO II Post-Architecture, baştan yazma; beş ölçek faktörü ve bütün efor çarpanları Nominal (varsayım, §5.2). Eski: uygulanmaz. | **Yok.** Moodle için geliştirme eforu verisi yok; K16 yalnız yeni sistemin eforunu tahminle karşılaştırır. | **Baştan yazma tahmini (tahmin), 05.12.2026:** 8.789 SLOC → 32,09 kişi-ay, **4.878,0 saat**. **Gerçek efor:** ekip saat kaydı yok. Yalnız WBS-3 §3'te YZ efor kaydı olan 7 satır var: ~9,9 saat / 3.202,2 saat (5.994 SLOC, aynı model) = **0,0031** (kısmi). | [Betik](../ortam/testler/wbs6-k16/sloc_cocomo.py) · [main ölçümü](../ortam/testler/wbs6-k16/evidence/sloc-558a2ff.json) · [47a4105 ölçümü](../ortam/testler/wbs6-k16/evidence/sloc-47a4105.json) | **Bekliyor.** Gerçek efor yalnız YZ kayıtlı kodlama süresidir. Analiz, tasarım, karşılaştırmalı test ve belge eforu (WBS-1, 2, 5, 6) ve 4 satırın YZ eforu (Altyapı, ASG §1.4/§2.4, FILE §2.4) yok. Tahmin ise tam geliştirme eforudur. Oranın çok küçük olması büyük ölçüde bu kapsam farkından gelir. | YZ destekli dönüşüm süreci (WBS-2 §4.4): bütün kod YZ ile yazılır; modüler monolit modülleri ayrı satırlarda ölçülebilir kıldı. |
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
- **K16 sonucu.** Baştan yazma tahmini 4.878,0 saattir (32,09 kişi-ay; tahmin). Gerçek ekip eforu kaydı olmadığından eşik değerlendirilemedi; karar bekliyor. Kayıtlı tek gerçek efor WBS-3'teki 7 satırın YZ süresidir (~9,9 saat). Bunun aynı kodun COCOMO II tahminine oranı 0,0031'dir. Bu oran gerçek eforun tamamını değil yalnız YZ ile kodlama süresini içerir; analiz, tasarım, test ve belge eforu ile 4 satırın eforu eksiktir. COCOMO modelleri bu büyüklükte kodda yüksek tahmin verir (WBS-3 §3 sınırlılıkları). Bu yüzden oran gösterge olarak okunmalıdır, eşiğin karşılandığına kanıt değildir.
- **K18.** Yeni sistem tek komutla, boş veritabanından çalışır hâle geldi (soğuk 25,3 sn). Moodle'ın ilk kurulumu birden çok elle adım ve ortam değişkeni gerektirir. Çalışma için gereken imajlar yeni sistemde daha küçüktür. Sıcak açılışta Moodle daha hızlıdır (~2 sn'ye karşı ~11,6 sn). Bu, K18 eşiğini etkilemez ama yeniden başlatmada kısa bir kesinti süresi demektir.
- **Ölçümde görülen sorunlar.** (1) İlk denemede `modern-db` 55432 portunu bağlayamadı: port Windows'un dışlanmış port aralığına düşmüştü, WinNAT yeniden başlatılarak çözüldü. Bu, Windows + Docker Desktop'a özgü bir ortam sorunudur; sabit host portu yayımlamak yeni sistemi bu tür çakışmalara açık tutar. (2) Örnek veri açıkken (`SEED_SAMPLE_DATA=true`) uygulama ClamAV hazır olmadan başlarsa çöker (bilinen başlangıç hatası, Seray'a bildirildi). `depends_on` ClamAV'ın sağlığını beklemez. Ölçüm örnek veri kapalıyken yapıldığı için sonuçlar bundan etkilenmedi. Ölçülen revizyondan sonra PR #96 (`dff5292`) örnek veri yükleyicisine ClamAV bekleme süresi ekledi (`Seed__ScannerWaitSeconds`, varsayılan 180 sn; dolarsa dosya tohumlaması atlanır, uygulama açılır). Bu düzeltmeyle K18 yeniden ölçülmedi.
- **Sınırlılıklar.** Tek makine, yerel imaj önbelleği (çekme süresi yok), soğuk açılış 1 kez, sıcak 3 kez. Moodle'ın soğuk kurulumu ölçülmedi. Sağlık ucu yalnız uygulamanın ayakta olduğunu söyler; veritabanı hazırlığı migration sırası ve giriş denemesiyle (401) dolaylı doğrulandı.

_K17 bulguları: doldurulacak._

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
