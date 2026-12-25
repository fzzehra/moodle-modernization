# ASG ve FILE HTTP ölçümleri

Yeni uygulama `f1f0caf9a06270b4d299def938d0a3eb60197e97`. Moodle PHP Apache 8.3 ve .NET 10 aynı Docker Desktop / WSL2 makinesinde sıralı çalıştı. Uygulama başına 4 CPU ve 2 GiB, PostgreSQL 17 başına 2 CPU ve 1 GiB. Yeni DB geçici bellek dosya sisteminde, eski DB Docker volume üzerinde. Bu nedenle fark yalnızca uygulama koduna bağlanamaz. Ortak makinedeki yük üreticisi bağımsız kalibre edilmedi. Sonuçlar yerel gözlemdir, WBS-6 kabulünü değiştirmez.

10 sn ısınma hariç. Sistem sırası her turda değişti, koşular arasında 5 sn beklendi. Her VU istek sonunda 1 sn bekledi. Her yüzdelik, ilgili koşu yüzdeliklerinin medyanıdır. Hız hedef istek sayısının tüm k6 süresine oranlarının medyanıdır. Hata payı ve istek sayısı tüm ölçüm koşularını içerir. Isınmalar 0 numaralı kayıtlardır.

| Senaryo | Sistem | p50 ms | p95 ms | p99 ms | İstek/sn | Hata | İstek |
|---|---|---:|---:|---:|---:|---:|---:|
| ASG | old | 319.29 | 362.36 | 368.71 | 3.36 | 0.00% | 300 |
| ASG | new | 18.12 | 35.56 | 39.30 | 4.74 | 0.00% | 375 |
| FILE | old | 31.75 | 106.10 | 4290.50 | 42.39 | 0.00% | 4063 |
| FILE | new | 10.01 | 43.19 | 143.75 | 48.94 | 0.00% | 4500 |

## Kapsam ve yeniden çalıştırma

k6 2.4.0 kullanıldı. ASG, SENG101 Ödev 1 için beş öğrenci oturumuyla 5 × 15 sn HTML GET ölçer. Moodle sayfa türü ve URL, yeni uygulama tam başlık ve URL ile denetlendi. İlk pilotta HTML kodlaması nedeniyle başlık eşleşmedi. Tekrar öncesinde Ö karakteri çözümlendi. Giriş ve yeni sistemdeki öğrenciye özel API kontrolleri süre trendine dahil değildir. Tarayıcı çizimi ve etkileşim ölçülmedi.

FILE, aynı test hesabının 50 farklı oturumunda 3 × 30 sn özel dosya indirmesidir. Eski adresler pilotta 404 verdi. Yeni örneklerde her yanıt için 200, tam 1 MiB (1048576 adet x baytı) ve SHA-256 arandı. Bu sonuç yükleme süresini göstermez. Ortak oturumlu eski ölçümlerle veya geçmiş WBS sonuçlarıyla birleştirilmemelidir.

Yalnız yetkili yerel test ağında çalıştırın. ASG için WBS-6 targets.json içindeki eski hedef wbs6-old, yeni servis ceren-f1:8080 olmalı. FILE için T-FILE-15 biçiminde her sistemin url, host, sha256 ve 50 ayrı güncel sessions değerini içeren özel perf-sessions.json gerekir. Oturumları Git dışında saklayın. Ağ ve servisler çalışırken bu klasörde özel dosya yollarını TARGETS ve SESSIONS olarak tanımlayın. SYSTEM için old ve new kullanın. Her tekrarda yeni çıktı adı seçin.

```bash
mkdir -p out
docker run --rm --network wbs6-net -v "$TARGETS:/results/targets.json:ro" -v "$PWD/asg:/src:ro" -v "$PWD/out:/out" grafana/k6:2.4.0 run -e SYSTEM="$SYSTEM" -e TARGET=assignment -e VUS=5 -e SECONDS_PER_RUN=15 -e SUMMARY="/out/asg-$SYSTEM-$RUN.json" /src/load.js
docker run --rm --network ceren-file-net -v "$SESSIONS:/private/perf-sessions.json:ro" -v "$PWD/file:/src:ro" -v "$PWD/out:/out" grafana/k6:2.4.0 run -e SYSTEM="$SYSTEM" -e DURATION=30s -e SUMMARY="/out/file-$SYSTEM-$RUN.json" /src/load.js
```

Canlı demo için docker run komutunda imaj adından önce `-p 127.0.0.1:5665:5665 -e K6_WEB_DASHBOARD=true -e K6_WEB_DASHBOARD_HOST=0.0.0.0` ekleyin ve koşu sırasında http://127.0.0.1:5665 açın. Allure hazırlığında üçüncü parametreye tek bir runN.summary.json verin. FILE için sistem klasörü de verilebilir. Ortak okuyucu klasörde yalnız ilk üç koşuyu okur.
