# Zehra için canlı gösterim

## k6 Web Dashboard

Windows'ta Git, WSL 2 tabanlı Docker Desktop (Linux containers) ve güncel Edge yeterli. PowerShell'de depo kökünden çalıştırın. İlk derleme için internet gerekir. 8180 ve 5665 yerel portları boş olmalı. Komutlar yalnız izole asg-v2 test ortamı içindir.

```powershell
docker version
docker compose version
docker compose -p asg-v2 -f docker/docker-compose.yml -f docker/docker-compose.v2-test.yml up -d --build --wait --wait-timeout 900
curl.exe -f http://127.0.0.1:8180/api/v1/health
Get-Content -Raw ortam/testler/ceren-k6-f1f0caf/demo.js | docker run --rm -i --network asg-v2_default -p 127.0.0.1:5665:5665 -e K6_WEB_DASHBOARD=true -e K6_WEB_DASHBOARD_HOST=0.0.0.0 -e K6_WEB_DASHBOARD_PERIOD=2s grafana/k6@sha256:3d8e5c7f1d53ec59408c2ffbd9943602a0985ffcbd4a2430ec00f3ffca89796e run --no-usage-report -q -
```

Koşu devam ederken [canlı panoyu](http://127.0.0.1:5665/) açın. Overview, Timings ve Summary sekmelerinde istek hızını, süreyi ve hata oranını gösterin. Kapanınca komutu yeniden çalıştırın. Boş sayfada Edge dilini Türkçe veya İngilizce seçin. Doğrulamada Linux Chromium'un en-US@posix yereli hata verdi. tr-TR ile /events HTTP 200 ve 20 grafik öğesi görüldü. 27.12.2026 tarihinde Playwright Chromium ve k6 2.4.0 ile test edildi. Bir kontrol koşusunda uygulama yeniden başlatılırken 4/89 hata kaydedildi. İlk koşu 90/90, yukarıdaki sabit imajla son koşu 120/120 başarılıydı. Son koşu tarayıcıda HTTP Request Rate 1/s, hata %0 ve sürenin 3 ms’den 721 µs’ye değişimini gösterdi.

[Mevcut pano](../ortam/testler/ceren-k6-f1f0caf/README.md) k6 çalışırken açılır. [Demo](../ortam/testler/ceren-k6-f1f0caf/demo.js) yalnız sağlık kontrolüne saniyede bir GET gönderir. Oturum açmaz. K8 sunumunda aşağıdaki kayıtlı ölçümleri kullanın. İş bitince aynı compose komutundaki up ve sonraki seçeneklerin yerine stop yazın.

## ZAP ve kanıtlar

27.12.2026 tarihinde depoda, yerel çalışma alanında ve kontrol edilen Windows kullanıcı klasörlerinde yeniden açılabilir ZAP .session kaydı bulunamadı. JSON raporuyla geçmiş Sites ağacı veya History oturumunu geri yüklemek mümkün değildir.

1. Windows için [ZAP Desktop](https://www.zaproxy.org/download/) kurun. Kurulum gerektiriyorsa 64 bit Java 17 veya üzerini kullanın. Açılışta geçici oturum seçin. Yerel 8080 portunu başka uygulama kullanıyorsa Settings → Network → Local Servers/Proxies üzerinden boş bir port seçin.
2. Quick Start → Manual Explore ile izole modern uygulamayı http://127.0.0.1:8180 üzerinden açın. Yalnız geçici sunum rolüyle ödev ve dosya taslaklarını görüntüleyin. Sites ağacından sayfa seçip Response sekmesinde JSON içerik türü ile X-Content-Type-Options başlığını gösterin. Alerts ve Passive Scan kuyruğu bu yeni gezinmeye aittir. İstek çerezlerini, oturum değerlerini ve kişisel verileri ekrana yansıtmayın. Oturumu kapatıp geçici oturumu saklamadan çıkın.
3. [Tarihsel rapor](asg-upload-scan/README.md), [anonim pasif özet](asg-upload-scan/passive.json), [ASG notu](../ortam/testler/asg-grd/evidence/zap/baseline.json) ve [WBS-6 temel taraması](../ortam/testler/wbs6-k7/evidence/zap/baseline.json) ayrı kapsamlardır. Yalnız anonim özeti ekrana açın. Moodle 58, yeni beş pasif uyarı örneği farklı rota kümelerinden gelir. #256 sonrasında iki rol ve sekiz yanıtta başlık doğrulandı. Aktif tarama kanıtı yok.

## Seray'ın süreleri ve final raporu

[Aynı makine serisi](../ortam/testler/metrik-karsilastirma/ayni-makine/README.md), yeni 10ae253 ve Moodle cfe123f, 50 oturum, dört HTML hedefinde beşer koşunun p95 medyanı. Süreler ms cinsindendir.

| Hedef | Moodle | Yeni |
|---|---:|---:|
| Ders listesi | 365,67 | 31,23 |
| Ders | 453,50 | 34,51 |
| Ödev | 540,93 | 123,07 |
| Notlarım | 524,45 | 27,86 |

Yuvarlanmış aralıklar Moodle 366–541 ms, yeni 28–123 ms. 1 MiB indirme ayrı hedef. [Final raporu §5.4](final-rapor.md) HTML satırında tarihsel WBS-6 serisini, Moodle 2.065–2.706 ms ve yeni 8–71 ms olarak verir. Seray’ın iki sistemli ek serisi de dört hedefte yeni sistemi daha hızlı buldu. Revizyon, ortam ve özetleme yöntemi farklı olduğu için iki aralık ayrı slayt başlıklarıyla sunulmalı. [Yalnız yeni sistem bulut serisi](../ortam/testler/metrik-karsilastirma/k6/README.md) ayrı tutulur. 50 tarayıcı için kabul açık.
