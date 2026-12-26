# Yeni sistem k6 p95: NTF sonrası bulut ölçümü (Seray, 26.12.2026)

**Bu ölçüm yalnız yeni sistemi kapsar ve WBS-5/WBS-6'daki eski–yeni karşılaştırmasının yerine geçmez.** Farklı makinede koştu; Moodle aynı makinede ölçülmedi. K8 kararına sayılmaz. Amaç, arayüz geçişi ve NTF'den sonra HTML ve dosya indirme süresinde belirgin bir bozulma olup olmadığını görmektir.

| Hedef (50 oturum) | Koşu p95'leri, ms | Medyan p95, ms | İstek | Hata |
| --- | --- | ---: | ---: | ---: |
| `/courses` | 17,66 / 29,85 / 26,97 / 24,17 / 31,33 | 26,97 | 3.750 | 0 |
| `/courses/1` | 18,44 / 19,75 / 20,99 / 27,69 / 16,13 | 19,75 | 3.750 | 0 |
| `/assignments/1` (**geçersiz**, aşağıya bakın) | 25,23 / 23,60 / 24,95 / 26,56 / 26,32 | 25,23 | 3.750 | 0 |
| `/courses/1/my-grades` | 27,37 / 21,73 / 34,59 / 28,30 / 25,79 | 27,37 | 3.750 | 0 |
| Dosya indirme, 1 MiB | 32,12 / 29,90 / 37,32 | 32,12 | 4.500 | 0 |

**Düzeltme (27.12.2026): ödev satırı geçersiz.** Uygulama `AsgApi__BaseUrl=http://localhost:8080` ile çalışırken k6 `lab-new:8080` adresini kullandı. Bu durumda ödev sayfası içerik yerine "The API address does not match this application's address" hatasını HTTP 200 ile gösterir ve kullanılan sayfa işareti bunu ayırt etmez. Davranış 27.12.2026'da Mac'te aynı ayarla yeniden üretildi. Geçerli değer [aynı makine ölçümündedir](../ayni-makine/README.md); aşağıdaki kurulum komutu da ödev sayfası için uygun değildir.

**Ortam.** `main` `5054f4b`, Release derlemesi, Development ortamı, `aspnet:10.0` konteyneri. Bulut makinesi 4 sanal CPU (Xeon 2,10 GHz), 15 GiB bellek. Kota WBS-6 ile aynı: uygulama 4 CPU/2 GiB, `postgres:17` 2 CPU/1 GiB; üretici 2 CPU/1 GiB, k6 2.4.0. Kotaların toplamı makinenin 4 CPU'sunu aşar, ama örneklenen tepe kullanım uygulamada %24, veritabanında %5, üreticide %14 (tek çekirdeğe göre) kaldı.

**Yöntem.** 10 sn ısınma; HTML için beşer 15 sn, dosya için üçer 30 sn tekrar; 1 sn bekleme. HTML'de 10 öğrenci hesabına ait 50 ayrı oturum, dosyada tek hesaba ait 50 ayrı oturum. Dosya betiği T-FILE-15'inkinin aynısıdır ([`file_performance.js`](../../karsilastirma/file_performance.js)); her yanıtta boyut ve SHA-256 denetlenir.

**WBS-6'dan farklar.** Girişler yükten önce yapılır; sayfa işaretleri İngilizce arayüze göredir; veri uygulamanın örnek verisidir ve öğrencinin yayımlanmış notu yoktur. HTML yanıtı Blazor kabuğudur, ders ya da not verisini içermez; içerik hazır süresi ölçülmedi.

## Yeniden üretme

```bash
dotnet publish src/Moodle.Api/Moodle.Api.csproj -c Release -o <yayın>
docker network create lab
docker run -d --name lab-db --network lab --cpus 2 --memory 1g -e POSTGRES_USER=moodle -e POSTGRES_DB=moodle -e POSTGRES_PASSWORD=lab_only postgres:17
docker run -d --name lab-clam --network lab clamav/clamav:stable
docker run -d --name lab-new --network lab --cpus 4 --memory 2g -p 127.0.0.1:8580:8080 -w /app \
  -v <yayın>:/app:ro -v <dosyalar>:/var/moodle-files -v <anahtarlar>:/var/moodle-keys \
  -e ASPNETCORE_URLS=http://+:8080 -e ASPNETCORE_ENVIRONMENT=Development -e FILES_ROOT=/var/moodle-files \
  -e DataProtection__KeysPath=/var/moodle-keys -e SEED_SAMPLE_DATA=true -e ASG_SEED_SAMPLE=true -e Database__Initialize=true \
  -e Files__CleanupEnabled=false -e ClamAv__Host=lab-clam -e AsgApi__BaseUrl=http://localhost:8080 \
  -e "ConnectionStrings__Default=Host=lab-db;Database=moodle;Username=moodle;Password=lab_only" \
  mcr.microsoft.com/dotnet/aspnet:10.0 dotnet Moodle.Api.dll
python3 -I ortam/testler/metrik-karsilastirma/k6/run.py <özel-dizin>   # ClamAV hazır olmalı; yüklemeden sonra durdurulur
```

Oturum çerezleri yalnız `<özel-dizin>`'e yazılır, depoya konmaz. Ham özetler: [evidence](evidence/), toplu: [ozet.json](evidence/ozet.json).
