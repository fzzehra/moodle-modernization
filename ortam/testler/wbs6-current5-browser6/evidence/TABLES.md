# Gerçek ölçüm tabloları

Browser satırlarında hata varsa süreler tamamlanan denemelerin duvar saatidir; gerçek veri-hazır dağılımı sansürlüdür. Başarılı istek/sn ayrı tabloda verilir. CPU yüzde, RAM MiB; peak değerler örneklenmiş tepelerdir. True=geçti, False=geçmedi, None=yeterli veri/karşılaştırma yok.

Eksik beşli tekrarlar sonuçlandırılmaz. p95 ve medyan beş koşunun medyanı; ortalama koşu ortalamalarının ortalaması; hata istek sayısıyla ağırlıklı.

## browser

| Hedef | VU | Sistem | Ort. ms | Medyan ms | p95 ms | İstek | Deneme/sn | Hata % | Sansür/hata |
|---|---:|---|---:|---:|---:|---:|---:|---:|---|
| list | 5 | old | 2830.95 | 2646.28 | 4389.67 | 110.00 | 1.47 | 0.00 | hayır |
| list | 5 | new | 165.88 | 155.51 | 268.30 | 329.00 | 4.39 | 0.00 | hayır |
| course | 5 | old | 2956.37 | 2621.70 | 4644.30 | 104.00 | 1.39 | 0.00 | hayır |
| course | 5 | new | 152.82 | 153.74 | 246.71 | 334.00 | 4.45 | 0.00 | hayır |
| assignment | 5 | old | 3132.78 | 2849.54 | 4553.26 | 102.00 | 1.36 | 0.00 | hayır |
| assignment | 5 | new | 86.16 | 76.15 | 154.08 | 350.00 | 4.67 | 0.00 | hayır |
| grades | 5 | old | 3110.15 | 2703.51 | 4778.22 | 100.00 | 1.33 | 0.00 | hayır |
| grades | 5 | new | 195.48 | 185.18 | 292.79 | 326.00 | 4.35 | 0.00 | hayır |

| Hedef | VU | p95 değişim % | K8* | K9 | K10 | U | p exact | p Holm |
|---|---:|---:|---|---|---|---:|---:|---:|
| list | 5 | -93.89 | True | True | False | 0.0 | 0.007936507936507936 | 0.031746031746031744 |
| course | 5 | -94.69 | True | True | False | 0.0 | 0.007936507936507936 | 0.031746031746031744 |
| assignment | 5 | -96.62 | True | True | False | 0.0 | 0.007936507936507936 | 0.031746031746031744 |
| grades | 5 | -93.87 | True | True | False | 0.0 | 0.007936507936507936 | 0.031746031746031744 |

| Hedef | VU | Bileşen | Ölçüt | Eski | Yeni | Değişim % |
|---|---:|---|---|---:|---:|---:|
| list | 5 | app | cpu_mean | 393.45 | 15.43 | -96.08 |
| list | 5 | app | cpu_peak | 406.41 | 47.77 | -88.25 |
| list | 5 | app | ram_mean | 288.98 | 208.84 | -27.73 |
| list | 5 | app | ram_peak | 350.50 | 219.50 | -37.38 |
| list | 5 | db | cpu_mean | 4.15 | 2.41 | -41.82 |
| list | 5 | db | cpu_peak | 15.69 | 3.22 | -79.48 |
| list | 5 | db | ram_mean | 28.51 | 45.00 | 57.83 |
| list | 5 | db | ram_peak | 37.54 | 45.93 | 22.35 |
| course | 5 | app | cpu_mean | 394.00 | 12.03 | -96.95 |
| course | 5 | app | cpu_peak | 408.01 | 18.82 | -95.39 |
| course | 5 | app | ram_mean | 294.81 | 230.88 | -21.69 |
| course | 5 | app | ram_peak | 314.50 | 233.40 | -25.79 |
| course | 5 | db | cpu_mean | 5.00 | 1.62 | -67.63 |
| course | 5 | db | cpu_peak | 15.43 | 2.48 | -83.93 |
| course | 5 | db | ram_mean | 30.36 | 45.88 | 51.10 |
| course | 5 | db | ram_peak | 37.20 | 46.26 | 24.35 |
| assignment | 5 | app | cpu_mean | 394.20 | 6.82 | -98.27 |
| assignment | 5 | app | cpu_peak | 422.64 | 15.52 | -96.33 |
| assignment | 5 | app | ram_mean | 295.27 | 243.85 | -17.42 |
| assignment | 5 | app | ram_peak | 311.30 | 248.00 | -20.33 |
| assignment | 5 | db | cpu_mean | 8.22 | 2.64 | -67.86 |
| assignment | 5 | db | cpu_peak | 30.46 | 6.77 | -77.77 |
| assignment | 5 | db | ram_mean | 33.93 | 35.65 | 5.08 |
| assignment | 5 | db | ram_peak | 41.01 | 45.91 | 11.95 |
| grades | 5 | app | cpu_mean | 397.01 | 12.72 | -96.80 |
| grades | 5 | app | cpu_peak | 438.56 | 21.17 | -95.17 |
| grades | 5 | app | ram_mean | 295.02 | 266.57 | -9.64 |
| grades | 5 | app | ram_peak | 315.00 | 273.10 | -13.30 |
| grades | 5 | db | cpu_mean | 3.42 | 2.31 | -32.48 |
| grades | 5 | db | cpu_peak | 13.14 | 3.32 | -74.73 |
| grades | 5 | db | ram_mean | 31.38 | 41.51 | 32.28 |
| grades | 5 | db | ram_peak | 36.13 | 41.78 | 15.64 |

| Hedef | VU | Ort. değişim % | Medyan değişim % | İstek/sn değişim % | Hata farkı yüzde puan |
|---|---:|---:|---:|---:|---:|
| list | 5 | -94.14 | -94.12 | 199.09 | 0.00 |
| course | 5 | -94.83 | -94.14 | 221.15 | 0.00 |
| assignment | 5 | -97.25 | -97.33 | 243.14 | 0.00 |
| grades | 5 | -93.71 | -93.15 | 226.00 | 0.00 |

| Hedef | VU | Sistem | Başarılı istek | Başarılı istek/sn | Gecikmede hata/sansür |
|---|---:|---|---:|---:|---|
| list | 5 | old | 110 | 1.47 | False |
| list | 5 | new | 329 | 4.39 | False |
| course | 5 | old | 104 | 1.39 | False |
| course | 5 | new | 334 | 4.45 | False |
| assignment | 5 | old | 102 | 1.36 | False |
| assignment | 5 | new | 350 | 4.67 | False |
| grades | 5 | old | 100 | 1.33 | False |
| grades | 5 | new | 326 | 4.35 | False |

* K8 HTML yalnız ilk yanıt kapsamındadır; browser tablosu ayrı veri-hazır metriğidir. True/False aynı protokol için eşik hesabıdır; katmanlar birbirine karıştırılmaz.
