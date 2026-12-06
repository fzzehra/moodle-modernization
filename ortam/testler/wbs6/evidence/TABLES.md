# Gerçek ölçüm tabloları

Browser satırlarında hata varsa süreler tamamlanan denemelerin duvar saatidir; gerçek veri-hazır dağılımı sansürlüdür. Başarılı istek/sn ayrı tabloda verilir. CPU yüzde, RAM MiB; peak değerler örneklenmiş tepelerdir. True=geçti, False=geçmedi, None=yeterli veri/karşılaştırma yok.

Eksik beşli tekrarlar sonuçlandırılmaz. p95 ve medyan beş koşunun medyanı; ortalama koşu ortalamalarının ortalaması; hata istek sayısıyla ağırlıklı.

## html

| Hedef | VU | Sistem | Ort. ms | Medyan ms | p95 ms | İstek | Deneme/sn | Hata % | Sansür/hata |
|---|---:|---|---:|---:|---:|---:|---:|---:|---|
| list | 5 | old | 176.96 | 183.48 | 201.29 | 325.00 | 4.33 | 0.00 | hayır |
| list | 5 | new | 2.70 | 2.50 | 3.72 | 375.00 | 5.00 | 0.00 | hayır |
| list | 50 | old | 1832.43 | 1660.25 | 3894.40 | 1421.00 | 18.95 | 0.00 | hayır |
| list | 50 | new | 4.43 | 3.36 | 10.22 | 3750.00 | 50.00 | 0.00 | hayır |
| course | 5 | old | 173.53 | 174.02 | 199.87 | 326.00 | 4.35 | 0.00 | hayır |
| course | 5 | new | 2.86 | 2.86 | 5.60 | 375.00 | 5.00 | 0.00 | hayır |
| course | 50 | old | 2045.20 | 1909.15 | 3286.82 | 1331.00 | 17.75 | 0.00 | hayır |
| course | 50 | new | 4.66 | 3.91 | 10.44 | 3750.00 | 50.00 | 0.00 | hayır |
| assignment | 5 | old | 198.31 | 198.46 | 211.84 | 325.00 | 4.33 | 0.00 | hayır |
| assignment | 5 | new | 13.82 | 13.54 | 18.09 | 375.00 | 5.00 | 0.00 | hayır |
| assignment | 50 | old | 2114.01 | 1931.98 | 3207.08 | 1328.00 | 17.71 | 0.00 | hayır |
| assignment | 50 | new | 40.36 | 42.00 | 61.68 | 3750.00 | 50.00 | 0.00 | hayır |
| grades | 5 | old | 171.85 | 170.73 | 182.43 | 325.00 | 4.33 | 0.00 | hayır |
| grades | 5 | new | 2.83 | 2.86 | 3.54 | 375.00 | 5.00 | 0.00 | hayır |
| grades | 50 | old | 1792.54 | 1690.15 | 2791.40 | 1445.00 | 19.27 | 0.00 | hayır |
| grades | 50 | new | 4.78 | 4.54 | 9.58 | 3750.00 | 50.00 | 0.00 | hayır |

| Hedef | VU | p95 değişim % | K8* | K9 | K10 | U | p exact | p Holm |
|---|---:|---:|---|---|---|---:|---:|---:|
| list | 5 | -98.15 | True | True | False | 0.0 | 0.007936507936507936 | 0.12698412698412698 |
| list | 50 | -99.74 | True | True | True | 0.0 | 0.007936507936507936 | 0.12698412698412698 |
| course | 5 | -97.20 | True | True | True | 0.0 | 0.007936507936507936 | 0.12698412698412698 |
| course | 50 | -99.68 | True | True | True | 0.0 | 0.007936507936507936 | 0.12698412698412698 |
| assignment | 5 | -91.46 | True | True | True | 0.0 | 0.007936507936507936 | 0.12698412698412698 |
| assignment | 50 | -98.08 | True | True | False | 0.0 | 0.007936507936507936 | 0.12698412698412698 |
| grades | 5 | -98.06 | True | True | False | 0.0 | 0.007936507936507936 | 0.12698412698412698 |
| grades | 50 | -99.66 | True | True | True | 0.0 | 0.007936507936507936 | 0.12698412698412698 |

| Hedef | VU | Bileşen | Ölçüt | Eski | Yeni | Değişim % |
|---|---:|---|---|---:|---:|---:|
| list | 5 | app | cpu_mean | 52.35 | 3.35 | -93.59 |
| list | 5 | app | cpu_peak | 81.34 | 23.52 | -71.08 |
| list | 5 | app | ram_mean | 138.72 | 142.97 | 3.07 |
| list | 5 | app | ram_peak | 140.40 | 149.50 | 6.48 |
| list | 5 | db | cpu_mean | 10.19 | 0.08 | -99.17 |
| list | 5 | db | cpu_peak | 13.06 | 0.22 | -98.32 |
| list | 5 | db | ram_mean | 29.02 | 25.59 | -11.81 |
| list | 5 | db | ram_peak | 42.56 | 26.46 | -37.83 |
| list | 50 | app | cpu_mean | 394.95 | 4.11 | -98.96 |
| list | 50 | app | cpu_peak | 408.00 | 5.36 | -98.69 |
| list | 50 | app | ram_mean | 462.00 | 148.56 | -67.84 |
| list | 50 | app | ram_peak | 506.00 | 161.10 | -68.16 |
| list | 50 | db | cpu_mean | 69.27 | 0.09 | -99.87 |
| list | 50 | db | cpu_peak | 99.46 | 0.85 | -99.15 |
| list | 50 | db | ram_mean | 59.39 | 26.53 | -55.33 |
| list | 50 | db | ram_peak | 81.25 | 27.04 | -66.72 |
| course | 5 | app | cpu_mean | 57.47 | 1.33 | -97.68 |
| course | 5 | app | cpu_peak | 76.43 | 3.09 | -95.96 |
| course | 5 | app | ram_mean | 191.96 | 152.45 | -20.58 |
| course | 5 | app | ram_peak | 337.70 | 153.20 | -54.63 |
| course | 5 | db | cpu_mean | 11.22 | 0.17 | -98.48 |
| course | 5 | db | cpu_peak | 15.60 | 1.59 | -89.81 |
| course | 5 | db | ram_mean | 31.54 | 27.60 | -12.49 |
| course | 5 | db | ram_peak | 37.18 | 28.21 | -24.13 |
| course | 50 | app | cpu_mean | 377.73 | 5.14 | -98.64 |
| course | 50 | app | cpu_peak | 400.41 | 5.94 | -98.52 |
| course | 50 | app | ram_mean | 558.92 | 154.83 | -72.30 |
| course | 50 | app | ram_peak | 584.60 | 160.80 | -72.49 |
| course | 50 | db | cpu_mean | 56.65 | 0.09 | -99.84 |
| course | 50 | db | cpu_peak | 73.41 | 1.15 | -98.43 |
| course | 50 | db | ram_mean | 78.66 | 28.10 | -64.27 |
| course | 50 | db | ram_peak | 115.70 | 28.30 | -75.54 |
| assignment | 5 | app | cpu_mean | 60.29 | 5.21 | -91.35 |
| assignment | 5 | app | cpu_peak | 71.82 | 13.79 | -80.80 |
| assignment | 5 | app | ram_mean | 201.70 | 182.30 | -9.62 |
| assignment | 5 | app | ram_peak | 366.40 | 189.20 | -48.36 |
| assignment | 5 | db | cpu_mean | 20.00 | 2.01 | -89.96 |
| assignment | 5 | db | cpu_peak | 25.96 | 3.03 | -88.33 |
| assignment | 5 | db | ram_mean | 36.68 | 34.52 | -5.90 |
| assignment | 5 | db | ram_peak | 50.46 | 34.94 | -30.76 |
| assignment | 50 | app | cpu_mean | 396.55 | 32.82 | -91.72 |
| assignment | 50 | app | cpu_peak | 418.78 | 44.05 | -89.48 |
| assignment | 50 | app | ram_mean | 568.90 | 217.75 | -61.73 |
| assignment | 50 | app | ram_peak | 599.10 | 228.80 | -61.81 |
| assignment | 50 | db | cpu_mean | 119.83 | 20.32 | -83.04 |
| assignment | 50 | db | cpu_peak | 158.30 | 26.30 | -83.39 |
| assignment | 50 | db | ram_mean | 105.73 | 126.05 | 19.22 |
| assignment | 50 | db | ram_peak | 177.80 | 129.80 | -27.00 |
| grades | 5 | app | cpu_mean | 57.32 | 1.39 | -97.58 |
| grades | 5 | app | cpu_peak | 94.09 | 3.17 | -96.63 |
| grades | 5 | app | ram_mean | 202.07 | 207.36 | 2.62 |
| grades | 5 | app | ram_peak | 372.40 | 212.80 | -42.86 |
| grades | 5 | db | cpu_mean | 15.47 | 0.35 | -97.77 |
| grades | 5 | db | cpu_peak | 18.82 | 4.23 | -77.52 |
| grades | 5 | db | ram_mean | 40.44 | 83.39 | 106.21 |
| grades | 5 | db | ram_peak | 55.59 | 130.40 | 134.57 |
| grades | 50 | app | cpu_mean | 394.94 | 4.48 | -98.87 |
| grades | 50 | app | cpu_peak | 399.57 | 5.65 | -98.59 |
| grades | 50 | app | ram_mean | 552.33 | 180.07 | -67.40 |
| grades | 50 | app | ram_peak | 584.80 | 185.20 | -68.33 |
| grades | 50 | db | cpu_mean | 91.47 | 0.08 | -99.91 |
| grades | 50 | db | cpu_peak | 112.06 | 0.56 | -99.50 |
| grades | 50 | db | ram_mean | 90.49 | 28.56 | -68.44 |
| grades | 50 | db | ram_peak | 129.10 | 28.83 | -77.67 |

| Hedef | VU | Ort. değişim % | Medyan değişim % | İstek/sn değişim % | Hata farkı yüzde puan |
|---|---:|---:|---:|---:|---:|
| list | 5 | -98.47 | -98.64 | 15.38 | 0.00 |
| list | 50 | -99.76 | -99.80 | 163.90 | 0.00 |
| course | 5 | -98.35 | -98.36 | 15.03 | 0.00 |
| course | 50 | -99.77 | -99.80 | 181.74 | 0.00 |
| assignment | 5 | -93.03 | -93.18 | 15.38 | 0.00 |
| assignment | 50 | -98.09 | -97.83 | 182.38 | 0.00 |
| grades | 5 | -98.36 | -98.32 | 15.38 | 0.00 |
| grades | 50 | -99.73 | -99.73 | 159.52 | 0.00 |

| Hedef | VU | Sistem | Başarılı istek | Başarılı istek/sn | Gecikmede hata/sansür |
|---|---:|---|---:|---:|---|
| list | 5 | old | 325 | 4.33 | False |
| list | 5 | new | 375 | 5.00 | False |
| list | 50 | old | 1421 | 18.95 | False |
| list | 50 | new | 3750 | 50.00 | False |
| course | 5 | old | 326 | 4.35 | False |
| course | 5 | new | 375 | 5.00 | False |
| course | 50 | old | 1331 | 17.75 | False |
| course | 50 | new | 3750 | 50.00 | False |
| assignment | 5 | old | 325 | 4.33 | False |
| assignment | 5 | new | 375 | 5.00 | False |
| assignment | 50 | old | 1328 | 17.71 | False |
| assignment | 50 | new | 3750 | 50.00 | False |
| grades | 5 | old | 325 | 4.33 | False |
| grades | 5 | new | 375 | 5.00 | False |
| grades | 50 | old | 1445 | 19.27 | False |
| grades | 50 | new | 3750 | 50.00 | False |

* K8 HTML yalnız ilk yanıt kapsamındadır; browser tablosu ayrı veri-hazır metriğidir. True/False aynı protokol için eşik hesabıdır; katmanlar birbirine karıştırılmaz.

## browser

| Hedef | VU | Sistem | Ort. ms | Medyan ms | p95 ms | İstek | Deneme/sn | Hata % | Sansür/hata |
|---|---:|---|---:|---:|---:|---:|---:|---:|---|
| list | 5 | old | 1687.00 | 1565.80 | 3160.04 | 147.00 | 1.96 | 0.00 | hayır |
| list | 5 | new | 226.94 | 152.77 | 1099.63 | 318.00 | 4.24 | 0.00 | hayır |
| list | 50 | old | 15005.70 | 15075.10 | 15088.97 | 251.00 | 3.35 | 98.01 | evet |
| list | 50 | new | 9650.31 | 11538.06 | 14466.75 | 441.00 | 5.88 | 2.49 | evet |
| course | 5 | old | 2469.82 | 2344.32 | 3695.89 | 123.00 | 1.64 | 0.00 | hayır |
| course | 5 | new | 195.53 | 181.52 | 586.61 | 325.00 | 4.33 | 0.00 | hayır |
| course | 50 | old | 15183.64 | 15176.28 | 15208.42 | 250.00 | 3.33 | 100.00 | evet |
| course | 50 | new | 6096.37 | 5013.43 | 8666.38 | 612.00 | 8.16 | 0.00 | hayır |
| assignment | 5 | old | 2578.59 | 2472.25 | 3783.00 | 117.00 | 1.56 | 0.00 | hayır |
| assignment | 5 | new | 115.07 | 98.91 | 378.07 | 351.00 | 4.68 | 0.00 | hayır |
| assignment | 50 | old | 15151.58 | 15084.09 | 15154.31 | 250.00 | 3.33 | 100.00 | evet |
| assignment | 50 | new | 2928.44 | 2349.39 | 4418.29 | 1063.00 | 14.17 | 0.00 | hayır |
| grades | 5 | old | 2439.09 | 2354.09 | 3402.19 | 119.00 | 1.59 | 0.00 | hayır |
| grades | 5 | new | 316.46 | 301.82 | 691.61 | 290.00 | 3.87 | 0.00 | hayır |
| grades | 50 | old | 15170.63 | 15200.17 | 15200.48 | 250.00 | 3.33 | 100.00 | evet |
| grades | 50 | new | 7966.40 | 7908.97 | 9976.10 | 572.00 | 7.63 | 0.00 | hayır |

| Hedef | VU | p95 değişim % | K8* | K9 | K10 | U | p exact | p Holm |
|---|---:|---:|---|---|---|---:|---:|---:|
| list | 5 | -65.20 | True | True | False | 0.0 | 0.007936507936507936 | 0.12698412698412698 |
| list | 50 | sansürlü | None | False | False | — | — | — |
| course | 5 | -84.13 | True | True | False | 0.0 | 0.007936507936507936 | 0.12698412698412698 |
| course | 50 | sansürlü | False | True | False | — | — | — |
| assignment | 5 | -90.01 | True | True | False | 0.0 | 0.007936507936507936 | 0.12698412698412698 |
| assignment | 50 | sansürlü | False | True | False | — | — | — |
| grades | 5 | -79.67 | True | True | True | 0.0 | 0.007936507936507936 | 0.12698412698412698 |
| grades | 50 | sansürlü | False | True | False | — | — | — |

| Hedef | VU | Bileşen | Ölçüt | Eski | Yeni | Değişim % |
|---|---:|---|---|---:|---:|---:|
| list | 5 | app | cpu_mean | 355.27 | 18.26 | -94.86 |
| list | 5 | app | cpu_peak | 406.36 | 69.64 | -82.86 |
| list | 5 | app | ram_mean | 287.18 | 208.30 | -27.46 |
| list | 5 | app | ram_peak | 307.60 | 215.60 | -29.91 |
| list | 5 | db | cpu_mean | 7.51 | 2.02 | -73.11 |
| list | 5 | db | cpu_peak | 26.16 | 4.08 | -84.40 |
| list | 5 | db | ram_mean | 29.71 | 45.35 | 52.64 |
| list | 5 | db | ram_peak | 36.46 | 46.21 | 26.74 |
| list | 50 | app | cpu_mean | 398.14 | 17.09 | -95.71 |
| list | 50 | app | cpu_peak | 405.85 | 47.04 | -88.41 |
| list | 50 | app | ram_mean | 968.39 | 277.24 | -71.37 |
| list | 50 | app | ram_peak | 1021.00 | 300.90 | -70.53 |
| list | 50 | db | cpu_mean | 11.69 | 2.15 | -81.64 |
| list | 50 | db | cpu_peak | 56.50 | 15.91 | -71.84 |
| list | 50 | db | ram_mean | 47.87 | 93.52 | 95.36 |
| list | 50 | db | ram_peak | 93.71 | 98.22 | 4.81 |
| course | 5 | app | cpu_mean | 364.85 | 16.02 | -95.61 |
| course | 5 | app | cpu_peak | 421.47 | 78.52 | -81.37 |
| course | 5 | app | ram_mean | 525.86 | 200.13 | -61.94 |
| course | 5 | app | ram_peak | 842.10 | 207.50 | -75.36 |
| course | 5 | db | cpu_mean | 11.85 | 1.12 | -90.58 |
| course | 5 | db | cpu_peak | 38.19 | 1.81 | -95.26 |
| course | 5 | db | ram_mean | 36.47 | 41.20 | 12.98 |
| course | 5 | db | ram_peak | 51.95 | 41.94 | -19.27 |
| course | 50 | app | cpu_mean | 399.56 | 19.50 | -95.12 |
| course | 50 | app | cpu_peak | 406.70 | 44.32 | -89.10 |
| course | 50 | app | ram_mean | 1007.87 | 281.78 | -72.04 |
| course | 50 | app | ram_peak | 1058.82 | 329.70 | -68.86 |
| course | 50 | db | cpu_mean | 12.12 | 2.86 | -76.39 |
| course | 50 | db | cpu_peak | 61.01 | 25.27 | -58.58 |
| course | 50 | db | ram_mean | 64.95 | 126.45 | 94.69 |
| course | 50 | db | ram_peak | 154.70 | 145.70 | -5.82 |
| assignment | 5 | app | cpu_mean | 383.91 | 5.59 | -98.54 |
| assignment | 5 | app | cpu_peak | 408.07 | 12.58 | -96.92 |
| assignment | 5 | app | ram_mean | 531.33 | 320.45 | -39.69 |
| assignment | 5 | app | ram_peak | 899.80 | 327.90 | -63.56 |
| assignment | 5 | db | cpu_mean | 15.22 | 2.03 | -86.63 |
| assignment | 5 | db | cpu_peak | 34.22 | 2.84 | -91.70 |
| assignment | 5 | db | ram_mean | 40.06 | 94.69 | 136.38 |
| assignment | 5 | db | ram_peak | 50.41 | 95.25 | 88.95 |
| assignment | 50 | app | cpu_mean | 399.81 | 11.10 | -97.22 |
| assignment | 50 | app | cpu_peak | 415.68 | 42.20 | -89.85 |
| assignment | 50 | app | ram_mean | 1020.94 | 302.02 | -70.42 |
| assignment | 50 | app | ram_peak | 1074.18 | 310.50 | -71.09 |
| assignment | 50 | db | cpu_mean | 26.51 | 7.53 | -71.61 |
| assignment | 50 | db | cpu_peak | 95.11 | 27.32 | -71.28 |
| assignment | 50 | db | ram_mean | 75.59 | 97.58 | 29.09 |
| assignment | 50 | db | ram_peak | 148.80 | 106.90 | -28.16 |
| grades | 5 | app | cpu_mean | 360.29 | 9.54 | -97.35 |
| grades | 5 | app | cpu_peak | 411.10 | 15.82 | -96.15 |
| grades | 5 | app | ram_mean | 321.00 | 292.52 | -8.87 |
| grades | 5 | app | ram_peak | 343.70 | 311.30 | -9.43 |
| grades | 5 | db | cpu_mean | 12.18 | 1.33 | -89.07 |
| grades | 5 | db | cpu_peak | 34.53 | 3.44 | -90.04 |
| grades | 5 | db | ram_mean | 41.74 | 38.26 | -8.32 |
| grades | 5 | db | ram_peak | 49.41 | 38.79 | -21.49 |
| grades | 50 | app | cpu_mean | 398.63 | 16.44 | -95.88 |
| grades | 50 | app | cpu_peak | 405.58 | 40.83 | -89.93 |
| grades | 50 | app | ram_mean | 1004.86 | 329.30 | -67.23 |
| grades | 50 | app | ram_peak | 1040.38 | 383.40 | -63.15 |
| grades | 50 | db | cpu_mean | 19.27 | 2.07 | -89.26 |
| grades | 50 | db | cpu_peak | 86.34 | 18.31 | -78.79 |
| grades | 50 | db | ram_mean | 69.97 | 86.00 | 22.92 |
| grades | 50 | db | ram_peak | 140.40 | 95.80 | -31.77 |

| Hedef | VU | Ort. değişim % | Medyan değişim % | İstek/sn değişim % | Hata farkı yüzde puan |
|---|---:|---:|---:|---:|---:|
| list | 5 | -86.55 | -90.24 | 116.33 | 0.00 |
| list | 50 | tanımsız | tanımsız | 75.70 | -95.51 |
| course | 5 | -92.08 | -92.26 | 164.23 | 0.00 |
| course | 50 | tanımsız | tanımsız | 144.80 | -100.00 |
| assignment | 5 | -95.54 | -96.00 | 200.00 | 0.00 |
| assignment | 50 | tanımsız | tanımsız | 325.20 | -100.00 |
| grades | 5 | -87.03 | -87.18 | 143.70 | 0.00 |
| grades | 50 | tanımsız | tanımsız | 128.80 | -100.00 |

| Hedef | VU | Sistem | Başarılı istek | Başarılı istek/sn | Gecikmede hata/sansür |
|---|---:|---|---:|---:|---|
| list | 5 | old | 147 | 1.96 | False |
| list | 5 | new | 318 | 4.24 | False |
| list | 50 | old | 5 | 0.07 | True |
| list | 50 | new | 430 | 5.73 | True |
| course | 5 | old | 123 | 1.64 | False |
| course | 5 | new | 325 | 4.33 | False |
| course | 50 | old | 0 | 0.00 | True |
| course | 50 | new | 612 | 8.16 | False |
| assignment | 5 | old | 117 | 1.56 | False |
| assignment | 5 | new | 351 | 4.68 | False |
| assignment | 50 | old | 0 | 0.00 | True |
| assignment | 50 | new | 1063 | 14.17 | False |
| grades | 5 | old | 119 | 1.59 | False |
| grades | 5 | new | 290 | 3.87 | False |
| grades | 50 | old | 0 | 0.00 | True |
| grades | 50 | new | 572 | 7.63 | False |

* K8 HTML yalnız ilk yanıt kapsamındadır; browser tablosu ayrı veri-hazır metriğidir. True/False aynı protokol için eşik hesabıdır; katmanlar birbirine karıştırılmaz.

