# Zehra için canlı gösterim

## İki canlı k6 panosu

Yalnız izole, sentetik öğrenci hesaplı test sistemlerini kullanın. [Moodle](../ortam/README.md) localhost:8000, [yeni uygulama](../docker/docker-compose.yml) localhost:8080 üzerinde önceden çalışıyor olmalı. Windows PowerShell'de depo kökünden ilk kurulum:

```powershell
winget install k6 --source winget
```

Yeni PowerShell penceresinde aşağıdaki komutları çalıştırın. Betik önce Moodle giriş formunu ve yeni sistemin oturum API'sini kontrol eder. İki k6 işlemiyle tarayıcı sekmelerini açar. 5665, 5666, 6565 ve 6566 boş olmalı.

```powershell
k6 version
powershell.exe -NoProfile -File ./ortam/testler/ceren-k6-f1f0caf/live.ps1
# Sunum için önerilen alternatif (Zehra eski sistemde 50 VU ile %54 hata bildirdi, kabul ölçümü değildir):
powershell.exe -NoProfile -File ./ortam/testler/ceren-k6-f1f0caf/live.ps1 -Users 10
```

- [Eski Moodle](http://127.0.0.1:5665/ui/?endpoint=/) ve [yeni sistem](http://127.0.0.1:5666/ui/?endpoint=/) sekmelerini yan yana yerleştirin. Otomatik açılmazsa bağlantılara tıklayın. Overview → VUs, HTTP Request Rate, HTTP Request Failed ve page_errors grafiklerini izleyin. Koşu bitince sekmeleri kapatın. Pano açıkken k6 çıkışı bekleyebilir.
- Portlar farklıysa komuta `-OldPort 8000 -NewPort 8080` ekleyip değerleri değiştirin. Moodle wwwroot ve yeni sistem AsgApi__BaseUrl kendi localhost adresleriyle eşleşmeli.
- [Senaryo](../ortam/testler/ceren-k6-f1f0caf/live.js) her sistemde 30 saniyede 0 → 50 VU, 60 saniye 50 VU, 30 saniyede 50 → 0 uygular. Her VU kendi çerez kavanozuyla giriş yapar. On sentetik öğrenci hesabı beşer kez kullanılır, **50 bağımsız oturum** açılır. Çerez veya token dosyası gerekmez.
- Her adım arasında bir saniye beklenir. Ders listesi, SENG101, SENG101 Ödev 1 ve kişisel not raporu okunur. Moodle ders 2 ve etkinlik 1, yeni sistem ders 1 ve ödev 1 olmalı. Yeni sistemin JavaScript ile yüklediği üç sayfada veri API'leri de okunur. HTTP istek sayıları bu nedenle farklıdır. Yönlendirme izlenmez. Oturum işareti, sayfa ve veri kontrolleri başarısızsa sonucu hata olarak gösterin. Yalnız giriş için POST kullanılır.
- İzole doğrulamada k6 2.4.0 ile Moodle 8280 ve yeni sistem 8380 üzerinden aynı anda 120 saniye çalıştı. Örneklere ait iç Host adları kullanıldı. Her iki panoda Chromium ile 20 grafik öğesi ve canlı akış görüldü. İki süreçte de 50 oturum, Moodle 1.945/1.945 ve yeni 4.355/4.355 geçerli sayfa, sırasıyla 2.045 ve 7.725 HTTP isteği, her iki tarafta %0 HTTP ve sayfa hatası kaydedildi. Aynı makinede kaynaklar paylaşıldığından bu gösterim K8/K10 kabul ölçümü değildir.
- [Önceki sağlık kontrolü](../ortam/testler/ceren-k6-f1f0caf/demo.js) ve tarihsel sonuçlar ayrı tutulur.

## ZAP

Sunumda yalnız [kayıtlı pasif tarama raporunu](asg-upload-scan/passive.json) gösterin. Oturum bilgilerini paylaşmayın.

## Seray'ın süreleri ve final raporu

[Aynı makine serisi](../ortam/testler/metrik-karsilastirma/ayni-makine/README.md), yeni 10ae253 ve Moodle cfe123f, 50 oturum, dört HTML hedefinde beşer koşunun p95 medyanı. Süreler ms cinsindendir.

| Hedef | Moodle | Yeni |
|---|---:|---:|
| Ders listesi | 365,67 | 31,23 |
| Ders | 453,50 | 34,51 |
| Ödev | 540,93 | 123,07 |
| Notlarım | 524,45 | 27,86 |

Yuvarlanmış aralıklar Moodle 366–541 ms, yeni 28–123 ms. 1 MiB indirme ayrı hedef. [Final raporu §5.4](final-rapor.md) HTML satırında tarihsel WBS-6 serisini, Moodle 2.065–2.706 ms ve yeni 8–71 ms olarak verir. Seray’ın iki sistemli ek serisi de dört hedefte yeni sistemi daha hızlı buldu. Revizyon, ortam ve özetleme yöntemi farklı olduğu için iki aralık ayrı slayt başlıklarıyla sunulmalı. [Yalnız yeni sistem bulut serisi](../ortam/testler/metrik-karsilastirma/k6/README.md) ayrı tutulur. 50 tarayıcı için kabul açık.
