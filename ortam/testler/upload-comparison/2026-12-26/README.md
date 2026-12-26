# Taslak yükleme • 26.12.2026

Moodle cfe123f ve yeni 2394487 (#252, #256 başlık değişikliğinden önce). İzole Docker Desktop kopyaları. Her uygulama 3 CPU/1536 MiB, DB 2 CPU/1300 MiB. İki taraf aynı gerçek clamd servisini (2 CPU/2 GiB) sırayla kullandı. k6 2 CPU/1400 MiB. Kota 4 GiB, tekil dosya limiti 50 MiB. Tek sentetik öğrenci, VU başına bağımsız oturum ve taslak. Ayrı kullanıcı ölçeğine genellenemez.

[Betik](upload.js) her tur POST sonrası başarılı yüklemeyi GET ile okur, 1 MiB uzunluğu ve SHA-256 değerini denetler, 1 s bekler. Girdi 1048576 adet ASCII x, SHA-256 `8f990ba0b577b51cf009ea049368c16bbda1b21e1b93be07a824758bb253c39b`. Bu, yinelenen içerik yüküdür. Her sistemde 5 VU yük, 25 ve 50 VU kısa stres. Her basamakta 8 s ısınma (0), ardından 3 × 10 s, başlangıç sırası dönüşümlü. Oturum açma ve taslak hazırlama süre dışında. Önceki testlerin taslakları her koşudan önce yalnız laboratuvar kopyasında temizlendi. Uzun süreli doygunluk testi veya K8/K10 kabul koşusu değildir.

Yeniden üretim için k6 konteynerine salt okunur /private dizininde fixture.txt ile sessions.json (VU sırasıyla base, host, cookie, token, id ve Moodle için ctx, repo alanlı dizi) bağlanır. Oturumlar yerel olarak üretilir ve yayımlanmaz. SYSTEM old/new, USERS 5/25/50, SECONDS 8/10 ve SUMMARY çıktı yolu ile çalıştırılır. Her alt dizin tests/k6_metrics.py performance_metrics girdisidir. run0 ölçümleri dashboard dışında tutuldu. Ham k6 özetleri, ANSI temizlenmiş Docker stats, uygulama cgroup memory.stat önce/sonra örnekleri ve dashboard.json birlikte saklandı.

Gecikme POST süresi (ms), hız toplam deneme/s, hata tüm işlem oranı. HTTP 200 uygulama hataları ret sayıldı. Okuma hatası GET veya içerik uyuşmazlığını kapsar. CPU (%) ve RAM (MiB) yalnız uygulama konteynerinin örneklenen ortalama ve tepe değerleridir. Başlangıç ve bitiş örnekleri dahil, DB ve ClamAV ham stats içinde.

[İlk birikimli seri](cumulative/README.md) ayrı tutuldu. İlk 5 VU ısınmasında Moodle 10 storedfilecannotcreatefile döndürdü. Sonraki basamaklarda Moodle public/lib/filelib.php içindeki file_is_draft_areas_limit_reached kullanıcı başına kapasite 50, boşalma 0,2/s sınırı nedeniyle maxdraftitemids döndürdü. Reddedilen hızlı işlemler başarı gecikmesi gibi yorumlanmamalı.

| Sistem | VU | Tur | POST | p50 | p95 | p99 | /s | Hata % | Ret | Okuma | CPU ort | CPU tepe | RAM ort | RAM tepe | Örnek |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|

| old | 5 | 0 | 40 | 70.3 | 81.51 | 84.59 | 4.56 | 0 | 0 | 0 | 20.88 | 26.54 | 422.65 | 424.7 | 17 |
| old | 5 | 1 | 50 | 66.69 | 87.87 | 100.24 | 4.56 | 0 | 0 | 0 | 18.93 | 29.08 | 246.74 | 265.6 | 22 |
| old | 5 | 2 | 50 | 68.48 | 84.35 | 88.77 | 4.6 | 38.0 | 19 | 0 | 18.65 | 25.7 | 214.53 | 216.4 | 21 |
| old | 5 | 3 | 50 | 70.02 | 85.79 | 88.43 | 4.58 | 24.0 | 12 | 0 | 18.09 | 25.59 | 215.65 | 216.7 | 21 |
| new | 5 | 0 | 40 | 53.48 | 64.73 | 70.13 | 4.71 | 0 | 0 | 0 | 16.84 | 22.25 | 311.68 | 312.0 | 16 |
| new | 5 | 1 | 50 | 49.42 | 59.23 | 63.34 | 4.73 | 0 | 0 | 0 | 18.21 | 22.27 | 314.02 | 317.4 | 20 |
| new | 5 | 2 | 50 | 52.24 | 119.71 | 158.35 | 4.66 | 0 | 0 | 0 | 17.69 | 35.36 | 319.19 | 327.6 | 21 |
| new | 5 | 3 | 50 | 47.07 | 62.27 | 75.52 | 4.72 | 0 | 0 | 0 | 18.28 | 22.99 | 308.92 | 318.1 | 20 |
| old | 25 | 0 | 158 | 64.72 | 2634.45 | 3623.99 | 17.43 | 1.899 | 3 | 0 | 66.13 | 99.05 | 267.21 | 293.9 | 18 |
| old | 25 | 1 | 201 | 73.12 | 2797.37 | 3818.5 | 18.15 | 0 | 0 | 0 | 80.23 | 107.23 | 267.03 | 294.4 | 22 |
| old | 25 | 2 | 233 | 63.27 | 279.26 | 308.96 | 21.16 | 0.429 | 1 | 0 | 85.71 | 121.31 | 305.97 | 312.3 | 21 |
| old | 25 | 3 | 201 | 65.85 | 2702.39 | 3734.18 | 18.26 | 0 | 0 | 0 | 68.26 | 100.92 | 265.48 | 294.6 | 21 |
| new | 25 | 0 | 200 | 59.22 | 250.73 | 309.88 | 22.59 | 0 | 0 | 0 | 56.37 | 70.61 | 321.76 | 336.7 | 17 |
| new | 25 | 1 | 250 | 43.38 | 257.42 | 339.77 | 22.91 | 0 | 0 | 0 | 57.1 | 76.95 | 346.89 | 355.3 | 21 |
| new | 25 | 2 | 250 | 57.31 | 219.11 | 308.25 | 22.62 | 0 | 0 | 0 | 63.02 | 80.82 | 348.88 | 355.8 | 22 |
| new | 25 | 3 | 228 | 33.89 | 915.93 | 1015.54 | 21.29 | 0 | 0 | 0 | 66.63 | 100.65 | 354.4 | 375.0 | 21 |
| old | 50 | 0 | 298 | 62.67 | 2964.85 | 5009.43 | 33.71 | 44.295 | 132 | 0 | 104.99 | 193.96 | 356.11 | 408.9 | 17 |
| old | 50 | 1 | 393 | 59.64 | 2505.15 | 4596.03 | 35.42 | 51.654 | 203 | 0 | 112.99 | 233.76 | 377.26 | 416.0 | 22 |
| old | 50 | 2 | 454 | 43.77 | 801.88 | 959.07 | 41.11 | 77.974 | 354 | 0 | 116.87 | 241.54 | 417.35 | 420.4 | 22 |
| old | 50 | 3 | 375 | 92.73 | 3294.6 | 4471.79 | 33.98 | 54.667 | 205 | 0 | 114.09 | 224.43 | 373.29 | 430.8 | 21 |
| new | 50 | 0 | 369 | 61.13 | 483.94 | 588.16 | 41.81 | 0 | 0 | 0 | 115.35 | 134.58 | 363.5 | 369.4 | 17 |
| new | 50 | 1 | 494 | 30.4 | 405.69 | 540.37 | 44.78 | 0 | 0 | 0 | 119.92 | 131.36 | 349.75 | 369.8 | 21 |
| new | 50 | 2 | 477 | 43.05 | 392.29 | 547.86 | 43.29 | 0 | 0 | 0 | 115.91 | 187.87 | 357.86 | 372.3 | 22 |
| new | 50 | 3 | 479 | 32.41 | 427.72 | 565.49 | 43.45 | 0 | 0 | 0 | 103.94 | 134.11 | 360.8 | 390.4 | 22 |

[HTTP ve uygulama hata kodları](errors.json). Moodle depolama hatası storedfilecannotcreatefile altta yatan DB istisnasını tek başına açıklamaz. 50 VU tek hesapla aynı anda 50 taslak oluşturduğu için temiz başlangıçta da hız sınırı devreye girebilir.

Isınma hariç yeni sistem 2328/2328, Moodle 1213/2007 kabul. Kabul edilen tüm dosyaların içeriği doğrulandı. 5/25/50 VU için üç koşunun p95 medyanları Moodle 85,79 / 2702,39 / 2505,15 ms, yeni 62,27 / 257,42 / 405,69 ms. Moodle ret sayıları 31 / 1 / 762. Tek kullanıcıda ölçülen bu sonuçlar çok kullanıcılı sistem kapasitesini göstermez. Dashboard Completed durumu özetin okunabildiğini belirtir. Kabul eşiği tanımlanmadı.
