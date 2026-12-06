# Gerçek ölçüm tabloları

Browser satırlarında hata varsa süreler tamamlanan denemelerin duvar saatidir; gerçek veri-hazır dağılımı sansürlüdür. Başarılı istek/sn ayrı tabloda verilir. CPU yüzde, RAM MiB; peak değerler örneklenmiş tepelerdir. True=geçti, False=geçmedi, None=yeterli veri/karşılaştırma yok.

Eksik beşli tekrarlar sonuçlandırılmaz. p95 ve medyan beş koşunun medyanı; ortalama koşu ortalamalarının ortalaması; hata istek sayısıyla ağırlıklı.

## html

| Hedef | VU | Sistem | Ort. ms | Medyan ms | p95 ms | İstek | Deneme/sn | Hata % | Sansür/hata |
|---|---:|---|---:|---:|---:|---:|---:|---:|---|
| list | 50 | old | 1309.18 | 1306.45 | 2065.06 | 1754.00 | 23.39 | 0.00 | hayır |
| list | 50 | new | 3.95 | 3.43 | 8.06 | 3750.00 | 50.00 | 0.00 | hayır |
| course | 50 | old | 1581.14 | 1517.85 | 2493.44 | 1572.00 | 20.96 | 0.00 | hayır |
| course | 50 | new | 3.87 | 3.12 | 8.22 | 3750.00 | 50.00 | 0.00 | hayır |
| assignment | 50 | old | 1710.27 | 1530.00 | 2705.82 | 1479.00 | 19.72 | 0.00 | hayır |
| assignment | 50 | new | 38.88 | 41.60 | 70.71 | 3750.00 | 50.00 | 0.00 | hayır |
| grades | 50 | old | 1423.29 | 1303.89 | 2401.44 | 1648.00 | 21.97 | 0.00 | hayır |
| grades | 50 | new | 4.16 | 3.29 | 9.46 | 3750.00 | 50.00 | 0.00 | hayır |

| Hedef | VU | p95 değişim % | K8* | K9 | K10 | U | p exact | p Holm |
|---|---:|---:|---|---|---|---:|---:|---:|
| list | 50 | -99.61 | True | True | True | 0.0 | 0.007936507936507936 | 0.06349206349206349 |
| course | 50 | -99.67 | True | True | True | 0.0 | 0.007936507936507936 | 0.06349206349206349 |
| assignment | 50 | -97.39 | True | True | False | 0.0 | 0.007936507936507936 | 0.06349206349206349 |
| grades | 50 | -99.61 | True | True | False | 0.0 | 0.007936507936507936 | 0.06349206349206349 |

| Hedef | VU | Bileşen | Ölçüt | Eski | Yeni | Değişim % |
|---|---:|---|---|---:|---:|---:|
| list | 50 | app | cpu_mean | 348.39 | 4.17 | -98.80 |
| list | 50 | app | cpu_peak | 413.26 | 5.75 | -98.61 |
| list | 50 | app | ram_mean | 485.93 | 163.44 | -66.37 |
| list | 50 | app | ram_peak | 520.10 | 190.10 | -63.45 |
| list | 50 | db | cpu_mean | 71.78 | 0.15 | -99.79 |
| list | 50 | db | cpu_peak | 101.09 | 0.98 | -99.03 |
| list | 50 | db | ram_mean | 58.80 | 28.36 | -51.77 |
| list | 50 | db | ram_peak | 104.40 | 28.99 | -72.23 |
| course | 50 | app | cpu_mean | 361.33 | 4.17 | -98.85 |
| course | 50 | app | cpu_peak | 403.78 | 5.47 | -98.65 |
| course | 50 | app | ram_mean | 571.73 | 149.84 | -73.79 |
| course | 50 | app | ram_peak | 596.90 | 156.50 | -73.78 |
| course | 50 | db | cpu_mean | 61.49 | 0.10 | -99.84 |
| course | 50 | db | cpu_peak | 94.65 | 0.71 | -99.25 |
| course | 50 | db | ram_mean | 79.52 | 29.61 | -62.77 |
| course | 50 | db | ram_peak | 135.30 | 29.80 | -77.97 |
| assignment | 50 | app | cpu_mean | 380.77 | 36.34 | -90.46 |
| assignment | 50 | app | cpu_peak | 407.43 | 57.27 | -85.94 |
| assignment | 50 | app | ram_mean | 587.70 | 217.82 | -62.94 |
| assignment | 50 | app | ram_peak | 606.20 | 234.40 | -61.33 |
| assignment | 50 | db | cpu_mean | 125.63 | 22.90 | -81.77 |
| assignment | 50 | db | cpu_peak | 174.90 | 30.55 | -82.53 |
| assignment | 50 | db | ram_mean | 100.67 | 126.19 | 25.35 |
| assignment | 50 | db | ram_peak | 140.50 | 127.20 | -9.47 |
| grades | 50 | app | cpu_mean | 393.41 | 4.58 | -98.84 |
| grades | 50 | app | cpu_peak | 403.18 | 6.48 | -98.39 |
| grades | 50 | app | ram_mean | 574.61 | 179.86 | -68.70 |
| grades | 50 | app | ram_peak | 594.00 | 191.80 | -67.71 |
| grades | 50 | db | cpu_mean | 103.69 | 0.15 | -99.86 |
| grades | 50 | db | cpu_peak | 135.57 | 0.43 | -99.68 |
| grades | 50 | db | ram_mean | 87.71 | 128.02 | 45.96 |
| grades | 50 | db | ram_peak | 120.80 | 128.60 | 6.46 |

| Hedef | VU | Ort. değişim % | Medyan değişim % | İstek/sn değişim % | Hata farkı yüzde puan |
|---|---:|---:|---:|---:|---:|
| list | 50 | -99.70 | -99.74 | 113.80 | 0.00 |
| course | 50 | -99.76 | -99.79 | 138.55 | 0.00 |
| assignment | 50 | -97.73 | -97.28 | 153.55 | 0.00 |
| grades | 50 | -99.71 | -99.75 | 127.55 | 0.00 |

| Hedef | VU | Sistem | Başarılı istek | Başarılı istek/sn | Gecikmede hata/sansür |
|---|---:|---|---:|---:|---|
| list | 50 | old | 1754 | 23.39 | False |
| list | 50 | new | 3750 | 50.00 | False |
| course | 50 | old | 1572 | 20.96 | False |
| course | 50 | new | 3750 | 50.00 | False |
| assignment | 50 | old | 1479 | 19.72 | False |
| assignment | 50 | new | 3750 | 50.00 | False |
| grades | 50 | old | 1648 | 21.97 | False |
| grades | 50 | new | 3750 | 50.00 | False |

* K8 HTML yalnız ilk yanıt kapsamındadır; browser tablosu ayrı veri-hazır metriğidir. True/False aynı protokol için eşik hesabıdır; katmanlar birbirine karıştırılmaz.

## browser

| Hedef | VU | Sistem | Ort. ms | Medyan ms | p95 ms | İstek | Deneme/sn | Hata % | Sansür/hata |
|---|---:|---|---:|---:|---:|---:|---:|---:|---|
| list | 50 | old | 14962.43 | 15017.42 | 15036.64 | 251.00 | 3.35 | 98.80 | evet |
| list | 50 | new | 2438.81 | 2419.51 | 4001.57 | 1185.00 | 15.80 | 0.00 | hayır |
| course | 50 | old | 15043.25 | 15049.15 | 15054.54 | 250.00 | 3.33 | 100.00 | evet |
| course | 50 | new | 2008.95 | 2153.30 | 3512.37 | 1424.00 | 18.99 | 0.00 | hayır |
| assignment | 50 | old | 15061.05 | 15065.17 | 15072.09 | 250.00 | 3.33 | 100.00 | evet |
| assignment | 50 | new | 1229.85 | 1063.10 | 2212.46 | 1767.00 | 23.56 | 0.00 | hayır |
| grades | 50 | old | 15045.00 | 15058.69 | 15064.83 | 250.00 | 3.33 | 100.00 | evet |
| grades | 50 | new | 2599.50 | 2497.25 | 4271.44 | 1131.00 | 15.08 | 0.00 | hayır |

| Hedef | VU | p95 değişim % | K8* | K9 | K10 | U | p exact | p Holm |
|---|---:|---:|---|---|---|---:|---:|---:|
| list | 50 | sansürlü | False | True | False | — | — | — |
| course | 50 | sansürlü | False | True | False | — | — | — |
| assignment | 50 | sansürlü | False | True | False | — | — | — |
| grades | 50 | sansürlü | False | True | False | — | — | — |

| Hedef | VU | Bileşen | Ölçüt | Eski | Yeni | Değişim % |
|---|---:|---|---|---:|---:|---:|
| list | 50 | app | cpu_mean | 402.12 | 53.03 | -86.81 |
| list | 50 | app | cpu_peak | 425.35 | 154.82 | -63.60 |
| list | 50 | app | ram_mean | 972.23 | 303.81 | -68.75 |
| list | 50 | app | ram_peak | 1061.89 | 336.90 | -68.27 |
| list | 50 | db | cpu_mean | 13.05 | 10.21 | -21.75 |
| list | 50 | db | cpu_peak | 72.73 | 26.09 | -64.13 |
| list | 50 | db | ram_mean | 47.01 | 155.31 | 230.35 |
| list | 50 | db | ram_peak | 115.40 | 173.80 | 50.61 |
| course | 50 | app | cpu_mean | 399.20 | 33.82 | -91.53 |
| course | 50 | app | cpu_peak | 411.45 | 80.97 | -80.32 |
| course | 50 | app | ram_mean | 1035.29 | 304.56 | -70.58 |
| course | 50 | app | ram_peak | 1074.18 | 319.90 | -70.22 |
| course | 50 | db | cpu_mean | 15.88 | 5.12 | -67.74 |
| course | 50 | db | cpu_peak | 76.72 | 19.67 | -74.36 |
| course | 50 | db | ram_mean | 63.89 | 166.07 | 159.95 |
| course | 50 | db | ram_peak | 131.20 | 175.50 | 33.77 |
| assignment | 50 | app | cpu_mean | 400.98 | 16.47 | -95.89 |
| assignment | 50 | app | cpu_peak | 411.21 | 53.57 | -86.97 |
| assignment | 50 | app | ram_mean | 1049.58 | 331.83 | -68.38 |
| assignment | 50 | app | ram_peak | 1085.44 | 358.50 | -66.97 |
| assignment | 50 | db | cpu_mean | 17.17 | 13.53 | -21.19 |
| assignment | 50 | db | cpu_peak | 74.75 | 40.64 | -45.63 |
| assignment | 50 | db | ram_mean | 67.28 | 127.86 | 90.04 |
| assignment | 50 | db | ram_peak | 153.00 | 128.80 | -15.82 |
| grades | 50 | app | cpu_mean | 401.94 | 45.41 | -88.70 |
| grades | 50 | app | cpu_peak | 417.52 | 83.65 | -79.97 |
| grades | 50 | app | ram_mean | 1039.54 | 361.56 | -65.22 |
| grades | 50 | app | ram_peak | 1089.54 | 398.80 | -63.40 |
| grades | 50 | db | cpu_mean | 20.05 | 7.22 | -64.02 |
| grades | 50 | db | cpu_peak | 91.90 | 31.91 | -65.28 |
| grades | 50 | db | ram_mean | 66.98 | 165.70 | 147.40 |
| grades | 50 | db | ram_peak | 143.90 | 186.40 | 29.53 |

| Hedef | VU | Ort. değişim % | Medyan değişim % | İstek/sn değişim % | Hata farkı yüzde puan |
|---|---:|---:|---:|---:|---:|
| list | 50 | tanımsız | tanımsız | 372.11 | -98.80 |
| course | 50 | tanımsız | tanımsız | 469.60 | -100.00 |
| assignment | 50 | tanımsız | tanımsız | 606.80 | -100.00 |
| grades | 50 | tanımsız | tanımsız | 352.40 | -100.00 |

| Hedef | VU | Sistem | Başarılı istek | Başarılı istek/sn | Gecikmede hata/sansür |
|---|---:|---|---:|---:|---|
| list | 50 | old | 3 | 0.04 | True |
| list | 50 | new | 1185 | 15.80 | False |
| course | 50 | old | 0 | 0.00 | True |
| course | 50 | new | 1424 | 18.99 | False |
| assignment | 50 | old | 0 | 0.00 | True |
| assignment | 50 | new | 1767 | 23.56 | False |
| grades | 50 | old | 0 | 0.00 | True |
| grades | 50 | new | 1131 | 15.08 | False |

* K8 HTML yalnız ilk yanıt kapsamındadır; browser tablosu ayrı veri-hazır metriğidir. True/False aynı protokol için eşik hesabıdır; katmanlar birbirine karıştırılmaz.
