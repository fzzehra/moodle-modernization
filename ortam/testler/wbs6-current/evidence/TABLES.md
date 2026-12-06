# Gerçek ölçüm tabloları

Browser satırlarında hata varsa süreler tamamlanan denemelerin duvar saatidir; gerçek veri-hazır dağılımı sansürlüdür. Başarılı istek/sn ayrı tabloda verilir. CPU yüzde, RAM MiB; peak değerler örneklenmiş tepelerdir. True=geçti, False=geçmedi, None=yeterli veri/karşılaştırma yok.

Eksik beşli tekrarlar sonuçlandırılmaz. p95 ve medyan beş koşunun medyanı; ortalama koşu ortalamalarının ortalaması; hata istek sayısıyla ağırlıklı.

## html

| Hedef | VU | Sistem | Ort. ms | Medyan ms | p95 ms | İstek | Deneme/sn | Hata % | Sansür/hata |
|---|---:|---|---:|---:|---:|---:|---:|---:|---|
| list | 50 | old | 1977.51 | 1791.73 | 4417.69 | 1365.00 | 18.20 | 0.00 | hayır |
| list | 50 | new | 4.81 | 3.94 | 10.13 | 3750.00 | 50.00 | 0.00 | hayır |
| course | 50 | old | 3124.27 | 2860.83 | 6693.73 | 1005.00 | 13.40 | 0.10 | evet |
| course | 50 | new | 6.95 | 5.90 | 12.24 | 3750.00 | 50.00 | 0.00 | hayır |
| assignment | 50 | old | 2440.41 | 2271.01 | 4295.46 | 1171.00 | 15.61 | 0.00 | hayır |
| assignment | 50 | new | 44.89 | 42.24 | 93.50 | 3750.00 | 50.00 | 0.00 | hayır |
| grades | 50 | old | 2358.29 | 2211.63 | 4665.66 | 1224.00 | 16.32 | 0.00 | hayır |
| grades | 50 | new | 3.29 | 2.52 | 7.15 | 3750.00 | 50.00 | 0.00 | hayır |

| Hedef | VU | p95 değişim % | K8* | K9 | K10 | U | p exact | p Holm |
|---|---:|---:|---|---|---|---:|---:|---:|
| list | 50 | -99.77 | True | True | True | 0.0 | 0.007936507936507936 | 0.06349206349206349 |
| course | 50 | -99.82 | True | True | True | — | — | — |
| assignment | 50 | -97.82 | True | True | False | 0.0 | 0.007936507936507936 | 0.06349206349206349 |
| grades | 50 | -99.85 | True | True | False | 0.0 | 0.007936507936507936 | 0.06349206349206349 |

| Hedef | VU | Bileşen | Ölçüt | Eski | Yeni | Değişim % |
|---|---:|---|---|---:|---:|---:|
| list | 50 | app | cpu_mean | 395.59 | 5.86 | -98.52 |
| list | 50 | app | cpu_peak | 406.54 | 10.73 | -97.36 |
| list | 50 | app | ram_mean | 456.91 | 149.43 | -67.30 |
| list | 50 | app | ram_peak | 489.60 | 159.40 | -67.44 |
| list | 50 | db | cpu_mean | 67.14 | 0.16 | -99.76 |
| list | 50 | db | cpu_peak | 107.43 | 0.92 | -99.14 |
| list | 50 | db | ram_mean | 62.88 | 28.82 | -54.17 |
| list | 50 | db | ram_peak | 92.93 | 29.31 | -68.46 |
| course | 50 | app | cpu_mean | 352.07 | 4.88 | -98.61 |
| course | 50 | app | cpu_peak | 402.50 | 7.24 | -98.20 |
| course | 50 | app | ram_mean | 546.36 | 141.41 | -74.12 |
| course | 50 | app | ram_peak | 578.60 | 155.90 | -73.06 |
| course | 50 | db | cpu_mean | 54.62 | 0.07 | -99.87 |
| course | 50 | db | cpu_peak | 79.26 | 0.68 | -99.14 |
| course | 50 | db | ram_mean | 83.16 | 29.35 | -64.71 |
| course | 50 | db | ram_peak | 113.20 | 29.72 | -73.75 |
| assignment | 50 | app | cpu_mean | 367.75 | 36.18 | -90.16 |
| assignment | 50 | app | cpu_peak | 415.37 | 55.15 | -86.72 |
| assignment | 50 | app | ram_mean | 554.38 | 218.41 | -60.60 |
| assignment | 50 | app | ram_peak | 587.70 | 253.40 | -56.88 |
| assignment | 50 | db | cpu_mean | 117.17 | 22.14 | -81.10 |
| assignment | 50 | db | cpu_peak | 183.41 | 29.22 | -84.07 |
| assignment | 50 | db | ram_mean | 96.84 | 127.15 | 31.30 |
| assignment | 50 | db | ram_peak | 136.50 | 128.20 | -6.08 |
| grades | 50 | app | cpu_mean | 396.11 | 4.17 | -98.95 |
| grades | 50 | app | cpu_peak | 412.07 | 6.65 | -98.39 |
| grades | 50 | app | ram_mean | 543.64 | 171.54 | -68.45 |
| grades | 50 | app | ram_peak | 576.70 | 196.10 | -66.00 |
| grades | 50 | db | cpu_mean | 85.27 | 0.16 | -99.82 |
| grades | 50 | db | cpu_peak | 134.92 | 0.42 | -99.69 |
| grades | 50 | db | ram_mean | 96.03 | 129.44 | 34.79 |
| grades | 50 | db | ram_peak | 132.70 | 130.10 | -1.96 |

| Hedef | VU | Ort. değişim % | Medyan değişim % | İstek/sn değişim % | Hata farkı yüzde puan |
|---|---:|---:|---:|---:|---:|
| list | 50 | -99.76 | -99.78 | 174.73 | 0.00 |
| course | 50 | -99.78 | -99.79 | 273.13 | -0.10 |
| assignment | 50 | -98.16 | -98.14 | 220.24 | 0.00 |
| grades | 50 | -99.86 | -99.89 | 206.37 | 0.00 |

| Hedef | VU | Sistem | Başarılı istek | Başarılı istek/sn | Gecikmede hata/sansür |
|---|---:|---|---:|---:|---|
| list | 50 | old | 1365 | 18.20 | False |
| list | 50 | new | 3750 | 50.00 | False |
| course | 50 | old | 1004 | 13.39 | True |
| course | 50 | new | 3750 | 50.00 | False |
| assignment | 50 | old | 1171 | 15.61 | False |
| assignment | 50 | new | 3750 | 50.00 | False |
| grades | 50 | old | 1224 | 16.32 | False |
| grades | 50 | new | 3750 | 50.00 | False |

* K8 HTML yalnız ilk yanıt kapsamındadır; browser tablosu ayrı veri-hazır metriğidir. True/False aynı protokol için eşik hesabıdır; katmanlar birbirine karıştırılmaz.

## browser

| Hedef | VU | Sistem | Ort. ms | Medyan ms | p95 ms | İstek | Deneme/sn | Hata % | Sansür/hata |
|---|---:|---|---:|---:|---:|---:|---:|---:|---|
| list | 50 | old | 15022.59 | 15024.02 | 15029.05 | 250.00 | 3.33 | 99.60 | evet |
| list | 50 | new | 2315.37 | 2418.83 | 4149.62 | 1205.00 | 16.07 | 0.00 | hayır |
| course | 50 | old | 15086.18 | 15069.47 | 15073.86 | 250.00 | 3.33 | 100.00 | evet |
| course | 50 | new | 2107.87 | 2248.23 | 3514.05 | 1340.00 | 17.87 | 0.00 | hayır |
| assignment | 50 | old | 15049.47 | 15046.86 | 15056.22 | 250.00 | 3.33 | 100.00 | evet |
| assignment | 50 | new | 1434.86 | 1167.91 | 2282.47 | 1624.00 | 21.65 | 0.00 | hayır |
| grades | 50 | old | 15051.89 | 15058.31 | 15065.21 | 250.00 | 3.33 | 100.00 | evet |
| grades | 50 | new | 2470.93 | 2277.61 | 3981.35 | 1199.00 | 15.99 | 0.00 | hayır |

| Hedef | VU | p95 değişim % | K8* | K9 | K10 | U | p exact | p Holm |
|---|---:|---:|---|---|---|---:|---:|---:|
| list | 50 | sansürlü | False | True | False | — | — | — |
| course | 50 | sansürlü | False | True | False | — | — | — |
| assignment | 50 | sansürlü | False | True | False | — | — | — |
| grades | 50 | sansürlü | False | True | False | — | — | — |

| Hedef | VU | Bileşen | Ölçüt | Eski | Yeni | Değişim % |
|---|---:|---|---|---:|---:|---:|
| list | 50 | app | cpu_mean | 407.14 | 55.50 | -86.37 |
| list | 50 | app | cpu_peak | 488.51 | 143.79 | -70.57 |
| list | 50 | app | ram_mean | 960.00 | 305.89 | -68.14 |
| list | 50 | app | ram_peak | 1049.60 | 326.50 | -68.89 |
| list | 50 | db | cpu_mean | 10.46 | 12.03 | 15.10 |
| list | 50 | db | cpu_peak | 76.33 | 32.16 | -57.87 |
| list | 50 | db | ram_mean | 45.69 | 224.34 | 390.98 |
| list | 50 | db | ram_peak | 101.50 | 227.50 | 124.14 |
| course | 50 | app | cpu_mean | 409.36 | 34.35 | -91.61 |
| course | 50 | app | cpu_peak | 512.15 | 65.41 | -87.23 |
| course | 50 | app | ram_mean | 1032.01 | 325.35 | -68.47 |
| course | 50 | app | ram_peak | 1098.75 | 342.70 | -68.81 |
| course | 50 | db | cpu_mean | 16.11 | 6.29 | -60.94 |
| course | 50 | db | cpu_peak | 101.58 | 18.93 | -81.36 |
| course | 50 | db | ram_mean | 71.54 | 228.61 | 219.57 |
| course | 50 | db | ram_peak | 173.40 | 229.20 | 32.18 |
| assignment | 50 | app | cpu_mean | 403.34 | 19.76 | -95.10 |
| assignment | 50 | app | cpu_peak | 437.09 | 105.21 | -75.93 |
| assignment | 50 | app | ram_mean | 1048.69 | 325.91 | -68.92 |
| assignment | 50 | app | ram_peak | 1103.87 | 339.80 | -69.22 |
| assignment | 50 | db | cpu_mean | 31.64 | 15.26 | -51.78 |
| assignment | 50 | db | cpu_peak | 145.40 | 44.11 | -69.66 |
| assignment | 50 | db | ram_mean | 71.89 | 127.42 | 77.25 |
| assignment | 50 | db | ram_peak | 168.00 | 128.50 | -23.51 |
| grades | 50 | app | cpu_mean | 401.68 | 28.05 | -93.02 |
| grades | 50 | app | cpu_peak | 424.70 | 76.94 | -81.88 |
| grades | 50 | app | ram_mean | 1038.40 | 356.99 | -65.62 |
| grades | 50 | app | ram_peak | 1078.27 | 382.60 | -64.52 |
| grades | 50 | db | cpu_mean | 18.84 | 5.19 | -72.45 |
| grades | 50 | db | cpu_peak | 86.65 | 18.89 | -78.20 |
| grades | 50 | db | ram_mean | 65.87 | 130.76 | 98.51 |
| grades | 50 | db | ram_peak | 121.30 | 131.20 | 8.16 |

| Hedef | VU | Ort. değişim % | Medyan değişim % | İstek/sn değişim % | Hata farkı yüzde puan |
|---|---:|---:|---:|---:|---:|
| list | 50 | tanımsız | tanımsız | 382.00 | -99.60 |
| course | 50 | tanımsız | tanımsız | 436.00 | -100.00 |
| assignment | 50 | tanımsız | tanımsız | 549.60 | -100.00 |
| grades | 50 | tanımsız | tanımsız | 379.60 | -100.00 |

| Hedef | VU | Sistem | Başarılı istek | Başarılı istek/sn | Gecikmede hata/sansür |
|---|---:|---|---:|---:|---|
| list | 50 | old | 1 | 0.01 | True |
| list | 50 | new | 1205 | 16.07 | False |
| course | 50 | old | 0 | 0.00 | True |
| course | 50 | new | 1340 | 17.87 | False |
| assignment | 50 | old | 0 | 0.00 | True |
| assignment | 50 | new | 1624 | 21.65 | False |
| grades | 50 | old | 0 | 0.00 | True |
| grades | 50 | new | 1199 | 15.99 | False |

* K8 HTML yalnız ilk yanıt kapsamındadır; browser tablosu ayrı veri-hazır metriğidir. True/False aynı protokol için eşik hesabıdır; katmanlar birbirine karıştırılmaz.
