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

Hazırlık ve ara sonuçlar: [WBS-6 güvenlik ölçümü hazırlığı](wbs6-guvenlik-hazirlik.md).

| Ölçüt | Eşik | Revizyon ve kapsam | Tarihsel referans (eski) | Yeni koşu | Kanıt | Fark ve karar | İlgili mimari karar |
| --- | --- | --- | --- | --- | --- | --- | --- |
| K4 Yetkisiz erişimin engellenmesi | %100 reddedilir; matris eski sistemle aynı (bilinçli değişiklikler **D** olarak kayıtlı) | | | | | | |
| K6 Statik güvenlik | Yüksek/kritik 0; bulgu / 1.000 satır ≤ eski | | | | | | |
| K7 Dinamik güvenlik | Yüksek risk 0; orta risk ≤ eski | | | | | | |

_Bulgular ve değerlendirme: doldurulacak._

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
