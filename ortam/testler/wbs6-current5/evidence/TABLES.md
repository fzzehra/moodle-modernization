# Gerçek ölçüm tabloları

Browser satırlarında hata varsa süreler tamamlanan denemelerin duvar saatidir; gerçek veri-hazır dağılımı sansürlüdür. Başarılı istek/sn ayrı tabloda verilir. CPU yüzde, RAM MiB; peak değerler örneklenmiş tepelerdir. True=geçti, False=geçmedi, None=yeterli veri/karşılaştırma yok.

Eksik beşli tekrarlar sonuçlandırılmaz. p95 ve medyan beş koşunun medyanı; ortalama koşu ortalamalarının ortalaması; hata istek sayısıyla ağırlıklı.

## html

| Hedef | VU | Sistem | Ort. ms | Medyan ms | p95 ms | İstek | Deneme/sn | Hata % | Sansür/hata |
|---|---:|---|---:|---:|---:|---:|---:|---:|---|
| list | 5 | old | 132.02 | 130.92 | 149.67 | 350.00 | 4.67 | 0.00 | hayır |
| list | 5 | new | 3.53 | 3.24 | 4.59 | 375.00 | 5.00 | 0.00 | hayır |
| course | 5 | old | 162.93 | 162.23 | 175.87 | 325.00 | 4.33 | 0.00 | hayır |
| course | 5 | new | 3.16 | 3.35 | 4.49 | 375.00 | 5.00 | 0.00 | hayır |
| assignment | 5 | old | 278.77 | 275.96 | 347.00 | 305.00 | 4.07 | 0.00 | hayır |
| assignment | 5 | new | 18.36 | 17.73 | 27.18 | 375.00 | 5.00 | 0.00 | hayır |
| grades | 5 | old | 224.11 | 228.48 | 260.65 | 325.00 | 4.33 | 0.00 | hayır |
| grades | 5 | new | 3.13 | 3.13 | 4.82 | 375.00 | 5.00 | 0.00 | hayır |

| Hedef | VU | p95 değişim % | K8* | K9 | K10 | U | p exact | p Holm |
|---|---:|---:|---|---|---|---:|---:|---:|
| list | 5 | -96.93 | True | True | True | 0.0 | 0.007936507936507936 | 0.06349206349206349 |
| course | 5 | -97.45 | True | True | True | 0.0 | 0.007936507936507936 | 0.06349206349206349 |
| assignment | 5 | -92.17 | True | True | True | 0.0 | 0.007936507936507936 | 0.06349206349206349 |
| grades | 5 | -98.15 | True | True | True | 0.0 | 0.007936507936507936 | 0.06349206349206349 |

| Hedef | VU | Bileşen | Ölçüt | Eski | Yeni | Değişim % |
|---|---:|---|---|---:|---:|---:|
| list | 5 | app | cpu_mean | 49.12 | 3.75 | -92.37 |
| list | 5 | app | cpu_peak | 54.70 | 21.80 | -60.15 |
| list | 5 | app | ram_mean | 211.46 | 146.64 | -30.65 |
| list | 5 | app | ram_peak | 214.80 | 152.70 | -28.91 |
| list | 5 | db | cpu_mean | 9.55 | 0.14 | -98.57 |
| list | 5 | db | cpu_peak | 14.93 | 1.03 | -93.10 |
| list | 5 | db | ram_mean | 65.53 | 28.64 | -56.30 |
| list | 5 | db | ram_peak | 80.49 | 29.41 | -63.46 |
| course | 5 | app | cpu_mean | 55.95 | 1.33 | -97.62 |
| course | 5 | app | cpu_peak | 68.52 | 1.86 | -97.29 |
| course | 5 | app | ram_mean | 244.23 | 162.13 | -33.62 |
| course | 5 | app | ram_peak | 246.20 | 169.60 | -31.11 |
| course | 5 | db | cpu_mean | 11.68 | 0.06 | -99.49 |
| course | 5 | db | cpu_peak | 13.09 | 0.21 | -98.40 |
| course | 5 | db | ram_mean | 68.68 | 29.47 | -57.09 |
| course | 5 | db | ram_peak | 82.84 | 29.94 | -63.86 |
| assignment | 5 | app | cpu_mean | 60.28 | 6.57 | -89.09 |
| assignment | 5 | app | cpu_peak | 83.46 | 16.66 | -80.04 |
| assignment | 5 | app | ram_mean | 260.45 | 176.58 | -32.20 |
| assignment | 5 | app | ram_peak | 262.30 | 177.20 | -32.44 |
| assignment | 5 | db | cpu_mean | 20.25 | 2.54 | -87.44 |
| assignment | 5 | db | cpu_peak | 34.05 | 3.71 | -89.10 |
| assignment | 5 | db | ram_mean | 72.99 | 39.47 | -45.93 |
| assignment | 5 | db | ram_peak | 90.44 | 40.93 | -54.74 |
| grades | 5 | app | cpu_mean | 65.34 | 1.39 | -97.88 |
| grades | 5 | app | cpu_peak | 80.77 | 3.64 | -95.49 |
| grades | 5 | app | ram_mean | 259.51 | 181.47 | -30.07 |
| grades | 5 | app | ram_peak | 262.10 | 182.70 | -30.29 |
| grades | 5 | db | cpu_mean | 15.49 | 0.06 | -99.64 |
| grades | 5 | db | cpu_peak | 28.33 | 0.19 | -99.33 |
| grades | 5 | db | ram_mean | 72.18 | 40.24 | -44.24 |
| grades | 5 | db | ram_peak | 88.58 | 40.71 | -54.04 |

| Hedef | VU | Ort. değişim % | Medyan değişim % | İstek/sn değişim % | Hata farkı yüzde puan |
|---|---:|---:|---:|---:|---:|
| list | 5 | -97.32 | -97.52 | 7.14 | 0.00 |
| course | 5 | -98.06 | -97.94 | 15.38 | 0.00 |
| assignment | 5 | -93.41 | -93.58 | 22.95 | 0.00 |
| grades | 5 | -98.60 | -98.63 | 15.38 | 0.00 |

| Hedef | VU | Sistem | Başarılı istek | Başarılı istek/sn | Gecikmede hata/sansür |
|---|---:|---|---:|---:|---|
| list | 5 | old | 350 | 4.67 | False |
| list | 5 | new | 375 | 5.00 | False |
| course | 5 | old | 325 | 4.33 | False |
| course | 5 | new | 375 | 5.00 | False |
| assignment | 5 | old | 305 | 4.07 | False |
| assignment | 5 | new | 375 | 5.00 | False |
| grades | 5 | old | 325 | 4.33 | False |
| grades | 5 | new | 375 | 5.00 | False |

* K8 HTML yalnız ilk yanıt kapsamındadır; browser tablosu ayrı veri-hazır metriğidir. True/False aynı protokol için eşik hesabıdır; katmanlar birbirine karıştırılmaz.

## browser

| Hedef | VU | Sistem | Ort. ms | Medyan ms | p95 ms | İstek | Deneme/sn | Hata % | Sansür/hata |
|---|---:|---|---:|---:|---:|---:|---:|---:|---|
| list | 5 | old | 2795.08 | 2436.28 | 4271.87 | 112.00 | 1.49 | 0.00 | hayır |
| list | 5 | new | 171.16 | 163.75 | 335.17 | 328.00 | 4.37 | 0.00 | hayır |
| course | 5 | old | 3048.07 | 2663.52 | 4559.39 | 101.00 | 1.35 | 0.00 | hayır |
| course | 5 | new | 176.85 | 166.14 | 326.35 | 328.00 | 4.37 | 0.00 | hayır |
| assignment | 5 | old | 3224.19 | 3021.93 | 4587.77 | 100.00 | 1.33 | 0.00 | hayır |
| assignment | 5 | new | 88.31 | 79.54 | 169.04 | 350.00 | 4.67 | 0.00 | hayır |
| grades | 5 | old | 3013.00 | 2561.39 | 4960.11 | 103.00 | 1.37 | 0.00 | hayır |
| grades | 5 | new | 207.59 | 193.23 | 384.94 | 325.00 | 4.33 | 0.00 | hayır |

| Hedef | VU | p95 değişim % | K8* | K9 | K10 | U | p exact | p Holm |
|---|---:|---:|---|---|---|---:|---:|---:|
| list | 5 | -92.15 | True | True | False | 0.0 | 0.007936507936507936 | 0.06349206349206349 |
| course | 5 | -92.84 | True | True | False | 0.0 | 0.007936507936507936 | 0.06349206349206349 |
| assignment | 5 | -96.32 | True | True | False | 0.0 | 0.007936507936507936 | 0.06349206349206349 |
| grades | 5 | -92.24 | True | True | False | 0.0 | 0.007936507936507936 | 0.06349206349206349 |

| Hedef | VU | Bileşen | Ölçüt | Eski | Yeni | Değişim % |
|---|---:|---|---|---:|---:|---:|
| list | 5 | app | cpu_mean | 394.27 | 15.32 | -96.11 |
| list | 5 | app | cpu_peak | 402.21 | 60.50 | -84.96 |
| list | 5 | app | ram_mean | 299.33 | 210.23 | -29.77 |
| list | 5 | app | ram_peak | 360.50 | 222.20 | -38.36 |
| list | 5 | db | cpu_mean | 5.03 | 2.38 | -52.62 |
| list | 5 | db | cpu_peak | 15.22 | 3.30 | -78.32 |
| list | 5 | db | ram_mean | 29.67 | 45.11 | 52.02 |
| list | 5 | db | ram_peak | 38.67 | 45.72 | 18.23 |
| course | 5 | app | cpu_mean | 396.27 | 10.94 | -97.24 |
| course | 5 | app | cpu_peak | 423.97 | 13.89 | -96.72 |
| course | 5 | app | ram_mean | 304.25 | 229.77 | -24.48 |
| course | 5 | app | ram_peak | 322.60 | 234.50 | -27.31 |
| course | 5 | db | cpu_mean | 4.88 | 1.49 | -69.37 |
| course | 5 | db | cpu_peak | 26.14 | 2.76 | -89.44 |
| course | 5 | db | ram_mean | 32.09 | 45.99 | 43.32 |
| course | 5 | db | ram_peak | 41.38 | 46.32 | 11.94 |
| assignment | 5 | app | cpu_mean | 396.37 | 5.69 | -98.57 |
| assignment | 5 | app | cpu_peak | 415.91 | 8.22 | -98.02 |
| assignment | 5 | app | ram_mean | 308.47 | 247.22 | -19.86 |
| assignment | 5 | app | ram_peak | 325.70 | 248.80 | -23.61 |
| assignment | 5 | db | cpu_mean | 7.97 | 2.82 | -64.65 |
| assignment | 5 | db | cpu_peak | 31.37 | 10.37 | -66.94 |
| assignment | 5 | db | ram_mean | 35.21 | 36.12 | 2.57 |
| assignment | 5 | db | ram_peak | 55.48 | 46.21 | -16.71 |
| grades | 5 | app | cpu_mean | 399.63 | 12.08 | -96.98 |
| grades | 5 | app | cpu_peak | 466.68 | 17.49 | -96.25 |
| grades | 5 | app | ram_mean | 303.84 | 272.23 | -10.40 |
| grades | 5 | app | ram_peak | 323.50 | 278.50 | -13.91 |
| grades | 5 | db | cpu_mean | 7.08 | 2.04 | -71.23 |
| grades | 5 | db | cpu_peak | 16.63 | 3.22 | -80.64 |
| grades | 5 | db | ram_mean | 34.97 | 41.53 | 18.78 |
| grades | 5 | db | ram_peak | 42.09 | 42.97 | 2.09 |

| Hedef | VU | Ort. değişim % | Medyan değişim % | İstek/sn değişim % | Hata farkı yüzde puan |
|---|---:|---:|---:|---:|---:|
| list | 5 | -93.88 | -93.28 | 192.86 | 0.00 |
| course | 5 | -94.20 | -93.76 | 224.75 | 0.00 |
| assignment | 5 | -97.26 | -97.37 | 250.00 | 0.00 |
| grades | 5 | -93.11 | -92.46 | 215.53 | 0.00 |

| Hedef | VU | Sistem | Başarılı istek | Başarılı istek/sn | Gecikmede hata/sansür |
|---|---:|---|---:|---:|---|
| list | 5 | old | 112 | 1.49 | False |
| list | 5 | new | 328 | 4.37 | False |
| course | 5 | old | 101 | 1.35 | False |
| course | 5 | new | 328 | 4.37 | False |
| assignment | 5 | old | 100 | 1.33 | False |
| assignment | 5 | new | 350 | 4.67 | False |
| grades | 5 | old | 103 | 1.37 | False |
| grades | 5 | new | 325 | 4.33 | False |

* K8 HTML yalnız ilk yanıt kapsamındadır; browser tablosu ayrı veri-hazır metriğidir. True/False aynı protokol için eşik hesabıdır; katmanlar birbirine karıştırılmaz.
