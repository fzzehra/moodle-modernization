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
