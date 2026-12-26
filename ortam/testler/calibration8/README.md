# 50 VU tarayıcı kalibrasyonu • 26.12.2026

**Kabul ölçümüne geçilmedi.** SENG101 Ödev 1 ilk eşlenik hedefti. Moodle cfe123f ve yeni b54788c. Her uygulama 4 CPU/2 GiB, DB 2 CPU/1 GiB, Playwright 1.56.1 Chromium 8 CPU/3 GiB, 1 GiB shm. Aynı Docker Desktop VM 8 işlemci ve yaklaşık 7,66 GiB bellek sunuyor. 10 sentetik hesapla 50 bağımsız tarayıcı oturumu. [Sürücü](../wbs6-profile/calibration_driver.py) ayrı çıktı dizini, yeni kopya adı ceren-cal8 ve 8 CPU üretici kotasıyla çalıştırıldı. [Tarayıcı betiği](../wbs6-profile/browser.cjs) değişmedi. Sırasıyla yeni ve eski, her biri 10 s ısınma, 5 s bekleme, 15 s kalibrasyon.

| Gösterge | Moodle | Yeni |
|---|---:|---:|
| Navigasyon hatası / toplam | [50/50](browser-old-assignment-50-calibration.summary.json) | [7/66](browser-new-assignment-50-calibration.summary.json) |
| Gözlenen p95, ms | 15099,00 | 15173,28 |
| Üretici örnek CPU tepe % | 321,18 | 868,67 |
| VM CPU tepe % | 77,87 | 96,59 |
| En düşük kullanılabilir VM belleği MiB | 2387,38 | 2078,20 |
| Üretici memory.events max artışı | 0 | 25764 |
| Uygulama örnek ortalama / tepe CPU % | 386,74 / 416,63 | 73,47 / 286,77 |
| Uygulama örnek ortalama / tepe RAM MiB | 1012,75 / 1100,80 | 238,68 / 243,70 |

Uygulama örnekleri kalibrasyon dosyasının tamamından, kurulum dahil 7 ve 6 örnektir. [Kapasite kontrolü](capacity.json) yalnız ölçüm penceresini kullanır. Üretici CPU tepesinin %720'den, VM CPU tepesinin %85'ten küçük olması gerekir. Docker stats kısa aralıkta kota üstü örnek verebilir. VM sınırı da bağımsız olarak aşıldı. Bellek limitine temas sayısı OOM sayısı değildir. Eski uygulamada yüksek CPU ile birlikte bütün navigasyonlar zaman aşımına uğradı. Yeni sistemde üretici doygunluğu nedeniyle p95 uygulama gecikmesi olarak yorumlanamaz.

Yeniden hesaplama için depo kökünde `python3 ortam/testler/wbs6-current5/capacity.py --evidence ortam/testler/calibration8 --quota 8 --vus 50 --label calibration`. İlk çift yeterli kapasite göstermediği için kalan altı pilot ve resmî tekrarlar yapılmadı. Bu seriden K8, K9 veya K10 başarısı çıkarılmadı. Beş VU kanıtları ve K10 RAM başarısızlığı korunuyor.

[Standart GitHub Linux runner](https://docs.github.com/en/actions/reference/runners/github-hosted-runners) açık depoda 4 vCPU sunuyor. Tek runner aynı üretici ve uygulama kotalarını ayıramaz. Ayrı üretici için başlangıç önerisi 10 veya daha fazla ayrılmış CPU, 3 GiB üstünde tarayıcı belleği, hedefte mevcut 4+2 CPU ve eşit ağ koşullarıdır. Bu bir yeterlilik garantisi değildir. Tüm sekiz kapasite kapısı ve veri doğrulamaları geçmeden kabul serisi başlatılmamalıdır. Ücretli runner kullanılmadı.

## Bağımsız üretici ön kontrolü • 27.12.2026

Yerel Docker sunucusu 8 CPU ve 8.222.568.448 bayt RAM bildiriyor. default ve desktop-linux bağlamları bağımsız bir ikinci fiziksel üretici kanıtı sağlamıyor. İlk çiftte yeni sistemin VM CPU tepe değeri %96,59 ile %85 sınırını geçti. 50 VU kabul serisi için donanım kapısı açık kaldı.

- [Standart açık depo Ubuntu runner](https://docs.github.com/en/actions/reference/runners/github-hosted-runners) 4 vCPU. Birden fazla runner üzerinde bölmek, ağ yolu ve birleştirilmiş ölçüm penceresi kalibrasyonu gerektirir. Bu depoda özel test ağına erişen bağımsız bir runner doğrulanamadı.
- [Grafana Private Load Zone](https://grafana.com/docs/grafana-cloud/testing/k6/author-run/private-load-zone/) özel ağda ek yük üretim altyapısı gerektirir. Ücretsiz kotanın 50 gerçek tarayıcıyı karşılayacağı doğrulanamadı.
- Mevcut ayrı okul bilgisayarı veya ekip donanımı, izole LAN üzerinde aynı istemci imajıyla aday olabilir. Her iki hedefte aynı ağ yolunu kullanın. Önce 50 bağımsız oturumu ve içerik işaretlerini, sonra sekiz pilotun tamamında kapasiteyi doğrulayın. VM CPU <%85, üretici tepe <%90 kota, ≥512 MiB kullanılabilir RAM ve sıfır kısıtlama/OOM koşulları korunur. Başarısız pilotları kabul dağılımına katmayın.

K8 50 VU tarayıcı kararı açık. K9 <%1, K10 ortalama ve tepe CPU/RAM ≤ eski koşulları aynen geçerlidir.
