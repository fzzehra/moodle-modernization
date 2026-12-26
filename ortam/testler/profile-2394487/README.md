# ASG ve FILE bellek profili • 26.12.2026

Yeni uygulama 2394487, Docker Desktop/WSL, .NET 10. [Çözümleme](analyze.py) için `python3 analyze.py`. UTC saniye sınırları, System.Runtime 1 s, dotnet-counters 10.0.750501. Yük öncesi son örnek, 50 VU çalışması sırasında (kurulum dahil) en yüksek örnek ve son boşta örneği. Tüm değerler MiB.

| İşlem | Süreç çalışma kümesi | Son GC için ayrılan bellek | Yük sonrası örnek |
|---|---|---|---:|
| ASG | 269,80 → 315,77 → 316,78 | 62,25 → 104,56 → 104,56 | 77 |
| FILE | 359,96 → 403,28 → 383,18 | 144,32 → 187,33 → 167,33 | 79 |

ASG için [ham sayaçlar](runtime-asg.csv), [fazlar](new.times), FILE için [ham sayaçlar](runtime-file.csv), [fazlar](file.times). Süreç geneli ölçülür. Son GC metriği canlı nesne miktarı değildir. ASG son örneği yük sırasındaki tepeyi aştı. FILE kısmen geri düştü. Kısa bekleme, kalıcı sızıntıyı veya belirli bir sınıfın tahsislerini kanıtlamaz. Bu verilere dayanarak havuz ya da GC yapılandırması değiştirilmedi. Sonraki ayrım için uzun kararlı yük ve bekleme ile aynı GC neslinde tutulan nesnelerin tür bazında karşılaştırılması gerekir.

## ASG HTML

WBS-6 laboratuvarında SENG101 Ödev 1. Mevcut Moodle ve yeni sistemin özel DB kopyası. Uygulama 4 CPU/2 GiB, DB 2 CPU/1 GiB. [HTML senaryosu](../wbs6-current-latest/html.js) için yeni sistem tabanı laboratuvar kopyasına yönlendirildi, ödev adı için HTML Ö kodlaması çözüldü, p99 eklendi. Her VU ayrı oturum, 10 öğrenci dönüşümlü, döngüler arasında 1 s. Önce Moodle sonra yeni, her birinde 5 ve 50 VU ile birer 15 s profil. Resmî tekrar sayısı ve ısınma yok. Gerçek tarayıcı etkileşimi ölçülmedi.

| VU | Moodle istek / hata / p95 ms | Yeni istek / hata / p95 ms |
|---|---|---|
| 5 | [64 / 0 / 333,82](old-5.json) | [75 / 0 / 250,57](new-5.json) |
| 50 | [206 / 3 / 9321,17](old-50.json) | [750 / 0 / 218,60](new-50.json) |

Moodle için üç GET zaman aşımı görüldü. Hata kontrolü koşuyu durdurduğundan old-50 sonrası cgroup anlık kaydı ve bitiş zamanı yok. Yeni sistem ayrı başlatıldı. İki basamak birlikte, uygulama konteyneri örnek ortalama/tepe RAM değerleri [Moodle](old.stats) 254,08/569,50 ve [yeni](new.stats) 224,35/259,90 MiB. Yeni tarafta sayaç toplayıcı da konteynerde çalıştı. Docker çalışma kümesi ile süreç RSS aynı ölçü değildir.

## FILE ve kabul sınırı

[FILE](file-50.json) ayrı 3 CPU/1536 MiB uygulama kopyasında tek sentetik hesabın 50 oturumuyla 10 s boyunca 1 MiB içerik yükleme ve SHA-256 ile geri okuma. 450/450 doğru. Kısa profil, karşılaştırmalı yük serisine eklenmedi.

[Önceki 6 CPU kalibrasyonunda](../wbs6-profile/evidence/calibration6cpu/capacity.json) 50 VU tarayıcı kapasite kontrolü Moodle için 4/4, yeni için 0/4. Yeni ödev senaryosunda üretici CPU örnek tepesi %442,35 ve 13 kısıtlama dönemi, ders ve not sayfalarında %548,63 ve %581,97. HTML yanıtları, tarayıcı betikleri ve istemci çizimi ayrı maliyetlerdir. Üretici kısıtlandığında uygulamaya tek başına neden atfedilemez. CRS ve GRD için önce bağımsız, kapasite kontrolünü geçen üreticide yeniden kalibrasyon gerekir. ADV için ayrı veri yok. [K8 tarayıcı 50 VU ve K10](../../../docs/WBS-6-kalite-olcumu.md) kararları değişmedi. Önceki geçerli 5 VU ve RAM başarısızlıkları korundu.
