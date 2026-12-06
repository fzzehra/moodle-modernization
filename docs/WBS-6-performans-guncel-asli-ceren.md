# WBS-6 güncel performans doğrulaması — Aslı Ceren

Bu rapor önceki [160 koşuluk raporun](WBS-6-performans-asli-ceren.md) devamıdır. Tarihsel uygulama `9b99f11a91f2d48601e374cb73ac44d7f6a6e108` sonuçları değiştirilmez veya güncel sürüme atfedilmez. Genel performans kabulü açık kalır; HTML yanıtı ile tarayıcı içerik-hazır süresi ayrı değerlendirilir.

## Revizyonlar ve kanıt ayrımı

| Küme | Uygulama | Kapsam | Kanıt |
| --- | --- | --- | --- |
| Tarihsel | `9b99f11a91f2d48601e374cb73ac44d7f6a6e108` | 160 resmi koşu, 5/50 VU | [Özgün rapor](WBS-6-performans-asli-ceren.md) |
| İlk sabit revizyon | `c33aadd3e82e0e2a6c60583fff7a223a6119e097` | 05.12 UTC, 80 resmi koşu, 50 VU | [Protokol](../ortam/testler/wbs6-current/PROTOKOL.md), [tablolar](../ortam/testler/wbs6-current/evidence/TABLES.md) |
| Son doğrulama | `faea29755b3b3abe007ba6a7543e6838c9a6131a` | 06.12 UTC, taze eski/yeni eşleştirme | [Protokol](../ortam/testler/wbs6-current-latest/PROTOKOL.md), [ortam](../ortam/testler/wbs6-current-latest/evidence/environment-latest.json) |

Son uygulama PR #109'un **merge edilmemiş** arayüz revizyonudur; tabanı `011f1f60e28df7fd1b4abbd984d68996565d4c24`. Sonraki main `f790d60f2f85e1823f0e89f7502e19c36a1a92c1` yalnız kullanılmayan course-completions migration adımını ekledi; ölçülen dört okuma yolunu değiştirmedi. Main'e alınmış veya production ortamında ölçülmüş gibi sunulmaz. Eski Moodle `cfe123f26fc7071981fe949cb16cd5a08a8234f1` kopyası kullanıldı.

## Koşullar ve eşdeğerlik

Dört senaryo: katalog, SENG101 ders ayrıntısı, Ödev 1, kişisel not. Her katman/sistem/hedef için beşer 15 sn resmi 50 VU koşusu; 10 sn ısınma, 5 sn ara, 1 sn düşünme. 5 VU/3 sn pilotlar işlevsel kontroldür; yeni 5 VU performans kabulü değildir. 50 bağımsız oturum, 10 sentetik öğrenci hesabının beşer kullanımıdır; 50 farklı hesap değildir. Giriş ve fixture doğrulaması zamanlanan pencereye dahil edilmez.

Her iki uygulama 4 CPU/2 GiB, DB 2 CPU/1 GiB; üretici 4 CPU/3 GiB ve 1 GiB shm. Host 8 mantıksal CPU, 8.222.576.640 bayt RAM. Tarihsel üretici 2 CPU idi: tarihsel 160 ile doğrudan hızlanma oranı çıkarılmaz. Release imajı Development ortamında çalıştı; üretim PLAN koruması değiştirilmedi. İki sistem ve katmanlar sırayla ölçüldü; karşı sistem, UI testleri ve ClamAV yük sırasında durduruldu. Aynı host ve eski-sonra-yeni sabit sıra, önbellek ve zaman etkilerini tamamen ortadan kaldırmaz.

15 sentetik kullanıcı, 3 ders, 4 ödev, 10 içerikli teslim ve 5 sayısal not iki tarafta salt okunur SQL ile doğrulandı. Yeni dosya deposundaki iki blob boyut ve SHA256 ile doğrulandı. Dosya alanları iki sistemde birebir aynı değildir; [envanter](../ortam/testler/wbs6-current-latest/evidence/fixture-current.json) farkları açıklar. Dört senaryo blob indirmediğinden tam dosya aktarımı eşdeğerliği veya gerçek import başarısı iddia edilmez. Özgün DB/volume ve eski ham kanıtlar korunarak bağımsız kopyalar kullanıldı.

ClamAV gerçek TCP PONG, INSTREAM ve EICAR ile doğrulandı. Yerel 1 GiB tarayıcı imza yenilemesinde OOM oldu; yük penceresi dışında 2 GiB ile yeniden başlatılıp doğrulandı. Ölçüm sırasında durduruldu; yazma/antivirüs performansı bu çalışmanın konusu değildir. K11/K12 ve gerçek migration kapsam dışıdır.

İlk gece kontrolleri ile son pilot arasında 11,35 saat vardı. Eski kontrolleri kullanma planı sonuçlara bakılmadan iptal edildi; son revizyon için eski ve yeni **taze 80 koşu** planlandı. İlk 80 koşu ayrı korunur; farklı revizyonlar veya geceler bir istatistik havuzuna katılmaz.

## Yöntem ve karar sınırları

p95 beş koşu p95'inin medyanı, hata tüm isteklerle ağırlıklı orandır. Kaynak ortalamaları gerçek zaman penceresindeki örnek sayısıyla ağırlıklı; tepe örneklenmiş en büyük değerdir. Uygulama ve DB CPU/RAM ayrı raporlanır. K8 p95 ≤ eski ve 50 VU ≤ 1.000 ms; K9 hata < %1; K10 iki bileşenin ortalama/tepe CPU/RAM boyutlarının tamamında ≤ eskidir.

Hatalı veya zaman aşımına uğramış tarayıcı denemelerinin süresi gerçek başarılı içerik-hazır p95 değildir. Böyle seriler sansürlüdür: göreli hızlanma veya anlamlılık sonucu çıkarılmaz. Beşli koşu düzeyinde kesin Mann–Whitney ve sekiz planlı karşılaştırma ailesinde Holm uygulanır; tek tek istekler bağımsız deney tekrarı sayılmaz. HTML kabuğunun hızlı olması tarayıcı kabulünü kapatmaz. 5 VU resmi tekrarları ve açık kabul koşulları tamamlanmadan genel kabul verilmez.

## Sürüm değişikliklerinin etkisi

- PLAN ve parola doğrulayıcı değişiklikleri oturum/giriş ön koşullarında kontrol edildi; dört okuma senaryosunun doğrudan işlevi değildir. Giriş gecikmesi ölçüm dışında kaldı.
- CRS kayıt/kapasite modeli ve ortak ADV bağımlılıkları ders/katalog okuma servislerinin oluşturulmasını etkileyebilir. Bu nedenle yalnız GRD yerine dört hedef son imajla yeniden doğrulandı.
- GRD öğrenci filtresi kişisel not API'si, hesap başına beklenen not ve görünür tablo ile kontrol edildi. Yeni ders başlığının ek CRS isteği de son tarayıcı hazır koşuluna dahil edildi.
- FILE kilit değişikliği yazma/temizleme yolundadır; burada dosya içeriği indirilmez. Gerçek ClamAV ve dosya bütünlüğü ön koşulu kontrol edildi; yazma kilit performansının ölçüldüğü iddia edilmez.
- ASG arayüz değişikliği mevcut başlık/form/tablo markup ve CSS'idir. API/yetki/iş kuralları aynı kaldı. Etkiyi tek başına arayüze bağlayacak profiling veya deney tasarımı yoktur.



## Son revizyonun gerçek sonuçları

Resmi 80 koşu UTC aralığı: 2026-12-06T08:21:05.551351+00:00 – 2026-12-06T09:09:16.948246+00:00.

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

HTML kabuğu ve tarayıcı içerik-hazır metrikleri birleştirilmez. Sansürlü eski browser p95 yerine tamamlanan başarısız denemelerin süreleri yalnız tam ham tabloda gösterilir; göreli hızlanma kanıtı değildir.

| Katman/hedef | Bileşen | CPU ort. eski/yeni % | CPU örnek tepe eski/yeni % | RAM ort. eski/yeni MiB | RAM örnek tepe eski/yeni MiB |
| --- | --- | ---: | ---: | ---: | ---: |
| html / Katalog | app | 348.39 / 4.17 | 413.26 / 5.75 | 485.93 / 163.44 | 520.10 / 190.10 |
| html / Katalog | db | 71.78 / 0.15 | 101.09 / 0.98 | 58.80 / 28.36 | 104.40 / 28.99 |
| html / SENG101 | app | 361.33 / 4.17 | 403.78 / 5.47 | 571.73 / 149.84 | 596.90 / 156.50 |
| html / SENG101 | db | 61.49 / 0.10 | 94.65 / 0.71 | 79.52 / 29.61 | 135.30 / 29.80 |
| html / Ödev 1 | app | 380.77 / 36.34 | 407.43 / 57.27 | 587.70 / 217.82 | 606.20 / 234.40 |
| html / Ödev 1 | db | 125.63 / 22.90 | 174.90 / 30.55 | 100.67 / 126.19 | 140.50 / 127.20 |
| html / Kişisel not | app | 393.41 / 4.58 | 403.18 / 6.48 | 574.61 / 179.86 | 594.00 / 191.80 |
| html / Kişisel not | db | 103.69 / 0.15 | 135.57 / 0.43 | 87.71 / 128.02 | 120.80 / 128.60 |
| browser / Katalog | app | 402.12 / 53.03 | 425.35 / 154.82 | 972.23 / 303.81 | 1061.89 / 336.90 |
| browser / Katalog | db | 13.05 / 10.21 | 72.73 / 26.09 | 47.01 / 155.31 | 115.40 / 173.80 |
| browser / SENG101 | app | 399.20 / 33.82 | 411.45 / 80.97 | 1035.29 / 304.56 | 1074.18 / 319.90 |
| browser / SENG101 | db | 15.88 / 5.12 | 76.72 / 19.67 | 63.89 / 166.07 | 131.20 / 175.50 |
| browser / Ödev 1 | app | 400.98 / 16.47 | 411.21 / 53.57 | 1049.58 / 331.83 | 1085.44 / 358.50 |
| browser / Ödev 1 | db | 17.17 / 13.53 | 74.75 / 40.64 | 67.28 / 127.86 | 153.00 / 128.80 |
| browser / Kişisel not | app | 401.94 / 45.41 | 417.52 / 83.65 | 1039.54 / 361.56 | 1089.54 / 398.80 |
| browser / Kişisel not | db | 20.05 / 7.22 | 91.90 / 31.91 | 66.98 / 165.70 | 143.90 / 186.40 |

Tam ortalama/medyan/p95, istek ve başarılı istek sayısı, nominal hız, Mann–Whitney/Holm ve kaynak değişimleri: [TABLES](../ortam/testler/wbs6-current-latest/evidence/TABLES.md), [JSON](../ortam/testler/wbs6-current-latest/evidence/comparison.json). İstek/sn 15sn nominal pencereye göredir; tarayıcı kalan denemeleri sonradan tamamlayabilir. [Kapasite kaydı](../ortam/testler/wbs6-current-latest/evidence/capacity.json) gerçek toplam pencere hızını ayrıca verir.

**Üretici kapasitesi engeli:** son tarayıcı yeni sistem gruplarında üretici ortalama CPU katalog %335,14, ders %315,77, ödev %247,41, not %333,28; örneklenmiş tepeler sırasıyla %409,55 / %416,94 / %414,14 / %418,00. Kota %400'dür (Docker kısa örnekleri kota üstünde raporlayabilir). Dolayısıyla tarayıcı yük üreticisinin yeterli kapasitede olduğu doğrulanamadı; yeni sistemin dört grubunda da kota sınırı görüldü. RAM tepe yaklaşık 1.498–1.703 MiB ile 3 GiB sınırının altında kaldı. Bu gözlem uygulamanın tek başına yavaşlığını veya sunucu kapasitesini kanıtlamaz. Tablo, bu protokolde gözlenen K8 aşımını gösterir; ürünün bağımsız kapasite kabulü **sonuçlandırılamaz**. Ayrı yeterli kaynaklı üretici/kalibrasyon ve CPU throttling izlemesiyle dört tarayıcı hedefinin eski/yeni beşli tekrarları gerekir. Mevcut tek 8 CPU hostta sadece kotayı artırmak eşdeğerlik sorununu çözmez. Bu nedenle 80 koşuyu aynı koşullarda tekrar etmekle sonuç kapatılmadı. K10 kaynak artışı bellek sızıntısı kanıtı değildir; profiling gerekir.

## İlk sabit revizyonun korunmuş sonucu

K8_latency: 4/8, K9_errors: 8/8, K10_resources: 2/8. İlk 80 koşu son revizyonun yerine kullanılmaz. Eski browser süreleri bu kümede de sansürlüdür. [Ham doğrulama](../ortam/testler/wbs6-current/evidence/raw-verification-full.json) ve [tam tablolar](../ortam/testler/wbs6-current/evidence/TABLES.md) korunur.

## Kanıt doğrulaması ve açık kabul

[Ham denetim](../ortam/testler/wbs6-current-latest/evidence/raw-verification.json) gecikme, istek/hata sayısı ve app/DB/üretici kaynak örneklerini yeniden hesaplar. [Teslim denetimi](../ortam/testler/wbs6-current-latest/delivery-validation.json), [SHA256 envanteri](../ortam/testler/wbs6-current-latest/MANIFEST.json) ve [yeniden üretim](../ortam/testler/wbs6-current-latest/README.md) ayrı sunulur. Tarihsel939 evidence dosyasının hash kontrolü yapılır; özgün paket silinmez.

Üreticinin4CPU/3GiB kotası iki tarafta aynıdır. Örneklenmiş CPU/RAM değerleri kapasite kaydındadır; örneklerin kota altında olması kısa süreli throttling veya host rekabetini dışlamaz. Bağımsız üretici kalibrasyonu/cgroup throttling izi bulunmadığından zaman aşımının yalnız sunucuya ait olduğu iddia edilmez. Başarısız K8/K10 koşulları için profiling ve ayrı üreticili doğrulama; güncel5VU kabulü için resmi tekrar; merge sonrasında kod/fixture/ortam değişirse etkilenen hedeflerde yeni çift ölçüm gerekir. Bu gereksinimler gerçekleşmiş gibi kapatılmaz.

## YZ ve inceleme kaydı

**Model ve sürüm:** Codex; kesin alt sürüm görünür değil.
**Kullanılan adımlar:** revizyon incelemesi, fixture ve kaynak doğrulaması, gerçek yük ölçümü, ham hesap denetimi, rapor ve teslim kontrolü.
**Verilen bağlam:** kullanıcının gece oturumu kapsamı, güncel main, önceki rapor/ham veri, Docker fixture ve mevcut betikler.
**Yapılan iş:** tarihsel paketi koruyarak iki sabit revizyon için ayrı kanıt; HTML/tarayıcı ve K8/K9/K10 değerlendirmesi.
**Yapılan düzeltmeler:** ClamAV OOM yerel hazırlıkta giderildi; GRD hazır koşulu yeni başlığa uyarlandı; 11,35 saat arayla eski kontrol kullanma planı iptal edilerek taze çift ölçüldü. Bunlar ürün iş kuralı değişikliği değildir.
**Harcanan süre:** İnsan: ölçülmedi; YZ aktif çalışma: ölçülmedi. Duvar saati veya bekleme süresi aktif efor sayılmadı.
**İnsan incelemesi:** bekliyor.
**Kanıt:** bu rapor, ayrı ölçüm dizinleri ve mevcut PR #90.

Son statik kontrolde Python AST, dört Node JavaScript syntax ve iki ağsız k6 inspect kontrolü geçti; yeni yük gönderilmedi. [Koşu sonrası rol denetimi](../ortam/testler/wbs6-current-latest/evidence/postflight.json) iki tarafta10 aktif SENG101 öğrencisini doğruladı.
