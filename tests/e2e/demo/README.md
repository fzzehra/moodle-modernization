# Yan yana canlı demo (eski Moodle | yeni sistem)

İki görünür Chromium penceresi açar: solda eski Moodle, sağda yeni sistem. Adımlar iki pencerede birlikte yürür
ve her adımda iki tarafta da doğrulama yapılır. CI bunu çalıştırmaz.

## Ön koşullar

- Eski Moodle: http://localhost:8000 (`ortam/README.md`; WSL'de `bin/moodle-docker-compose up -d`, **`down` değil**).
- Yeni sistem: depo kökünde `$env:SEED_SAMPLE_DATA='true'; docker compose -f docker/docker-compose.yml up -d --build`.
- İki tarafta örnek veri: ogrenci1'in SENG101 Ödev 1 teslimi "Öğrenci 1 teslim metni", notu 85.
  Yeni sistemin Compose kurulumu bu ödev, teslim ve notu kendiliğinden üretmez; veritabanında daha önce girilmiş olmalıdır.
- Bir kez: `cd tests/e2e; npm ci; npx playwright install chromium`.

## Sunum öncesi kontrol listesi

1. Docker Desktop açık ("Engine running"); `docker ps` moodle-docker ve `docker` projesi konteynerlerini gösteriyor.
2. Eski Moodle ve yeni sistem başlatıldı (ön koşullar). `down` ve `docker volume prune` çalıştırılmadı.
3. İki adres de yanıt veriyor (PowerShell):

       (Invoke-WebRequest http://localhost:8000/login/index.php -UseBasicParsing).StatusCode
       (Invoke-WebRequest http://localhost:8080/login -UseBasicParsing).StatusCode

4. **Sunumda Wi-Fi'ı kapat.** Bir koşu Wi-Fi erişim noktası geçişi sırasında `ERR_NETWORK_CHANGED` ile kaldı.
   Demo tarayıcısı yalnız `localhost`'a istek atıyor (trace kayıtlarında dış istek yok); Wi-Fi kapalıyken koşu denenmedi,
   sunumdan önce bir kez dene.
5. Bilgisayar prizde, uyku kapalı. Gereksiz uygulamaları (tarayıcı, sohbet, Teams) kapat: senaryo 3 dört pencere açar
   ve bellek azsa çok yavaşlar.
6. Sunumdan 10 dakika önce demoyu bir kez baştan sona çalıştır.
7. **Komutu sunumdan 10-15 dakika önce çalıştır, HAZIR yazısını gör, sıra gelince Enter'a bas.** Isınma satırlarında
   iki sistem de "hazır" demeli.
8. Ekran 1920x1080 değilse `DEMO_SCREEN` ayarlı.
9. Demo kendiliğinden ilerler. Yalnız bir adım hata verirse (doğrulama farkı dahil) durur: `R` adımı tekrar dener,
   `Q` çıkar. Yeniden denenen adımlar demo sonunda listelenir. Terminal etkileşimli değilse sormadan hatayla çıkar.
10. Konteynerleri yeniden başlattıktan sonra demoya başlamadan en az 2-3 dakika bekle. Demo sırasında konteyner
    başlatma ya da durdurma.

## Çalıştırma (PowerShell, depo kökünden)

    node tests/e2e/demo/run.mjs          # senaryo 1
    node tests/e2e/demo/run.mjs 2        # senaryo 2
    node tests/e2e/demo/run.mjs 3        # senaryo 3
    node tests/e2e/demo/run.mjs 2 3      # seçilenler sırayla; tek ısınma, tek HAZIR beklemesi
    node tests/e2e/demo/run.mjs hepsi    # 1 ve 2 (iki pencere), ardından 3 (dört pencere)

Senaryolar küçükten büyüğe oynar. 3, 2 ile birlikte seçilirse onun teslimiyle devam eder.

**HAZIR beklemesi:** hazırlık ve ısınmadan sonra, pencereler açılmadan önce bir kez beklenir. `Enter` başlatır, demo
sona kadar kendi ilerler; `Q` + `Enter` ya da `Ctrl+C` çıkar ve geçici dersi siler. Beklerken dakikada bir iki sistemde
birkaç sayfa arka planda okunur; yanıt vermeyen sistem için `UYARI` yazılır. Terminal etkileşimli değilse beklenmez.

- **Senaryo 1** (ogrenci1, yalnız okuma): giriş, ders listesi, SENG101, Ödev 1, teslimim, notlarım, çıkış.
- **Senaryo 2** (ogrenci7, teslim): giriş, "Demo Dersi", "Demo Ödevi" (teslim yok), metni yaz ve kaydet,
  "teslim edildi", çıkış.
- **Senaryo 3** (ogretmen1 ve ogrenci7, dört pencere: solda eski, sağda yeni; üstte öğretmen, altta öğrenci):
  öğrenci bekler, öğretmen teslimi açar, 90 ve geri bildirim girer; yeni sistemde öğrencinin zil sayısı sayfa
  yenilenmeden artar, bildirim notlar sayfasını açar. Eski sistemde zil yenilemeden ve yenileyince okunur, ölçülen
  pencerenin altına yazılır. Moodle bu bildirimi `assign::cron` ile gönderir (kaynaktan); cron çalıştırılmaz.
  Tek başına çalışırken teslim hazırlıkta yapılır. İşlemci yüzünden bu sahnede yeni sistemin süs efektleri ve
  video kaydı kapalıdır.

| Ortam değişkeni | Varsayılan | Anlamı |
| --- | --- | --- |
| `DEMO_SPEED` | `normal` | `yavaş`, `normal`, `hızlı` |
| `DEMO_SCREEN` | `1920x1080` | Ekran boyutu (piksel); pencereler genişliğin yarısı. Görev çubuğu örtüyorsa `1920x1040` |
| `DEMO_ZOOM` | `0.75` | Senaryo 3'ün dört penceresinde yakınlık |
| `DEMO_VIDEO` | kapalı | `1`: senaryo 3'te de video kaydeder (işlemci yükü artar) |
| `DEMO_OLD_URL`, `DEMO_NEW_URL` | 8000, 8080 | Sistem adresleri |
| `DEMO_OLD_WEB`, `DEMO_OLD_DB` | `moodle-docker-webserver-1`, `moodle-docker-db-1` | Eski Moodle konteynerleri |

Örnek: `$env:DEMO_SPEED='yavaş'; node tests/e2e/demo/run.mjs`
(değişken PowerShell oturumunda kalır; `Remove-Item Env:DEMO_SPEED` ile silin).

Her çalıştırma önce bir ısınma yapar: pencereler açılmadan demodaki sayfaları iki sistemde arka planda bir kez
açar (sınır 180 sn; demoda sayfa açılışı 120 sn, doğrulamalar 20 sn).

## Geçici demo dersi (senaryo 2 ve 3)

Pencereler açılmadan önce iki sistemde de `DEMO-<tarih>-<saat>` kısa adlı "Demo Dersi" açılır (ogretmen1 öğretmen,
ogrenci7 öğrenci, metin teslimli "Demo Ödevi"); koşu bitince, hata ya da `Q` ile çıkınca da silinir.

- Eski Moodle: `runtestscenario.php` ve `admin/cli/delete_course.php` (`docker exec`); veritabanı yalnız okunur.
- Yeni sistem: kendi HTTP API'si (yonetici1).
- Yalnız kısa adı bu kalıpta **ve** kimlik numarası `yanyana-<kısa ad>` olan dersler silinir.
- Her koşu (senaryo 1 dahil) başında yarım kalmış demo derslerini temizler.
- Demoyu `Q` ile kapatın. `Ctrl+C` yalnız HAZIR beklemesinde dersi siler; demo oynarken ya da ısınmada temizliği atlar,
  ders bir sonraki koşuda silinir.

Bilinen farklar (demo bunları gizlemez):

- Yeni sistem öğrenciye tüm görünür dersleri, eski Moodle yalnız kayıtlı olduklarını listeler. Bu yüzden `hepsi`'de
  geçici ders senaryo 1 boyunca yeni sistemde gizlenir, sonra görünür yapılır.
- Yeni sistemde teslim sayfasından not ekranına bağlantı yok; öğretmen not defterinden gider.
- Geri bildirim iki sistemde de görünür: eski Moodle not raporunda, yeni sistem "My grades" sayfasında (düz metin).
- Eski Moodle her teslimde ogrenci7'ye "Assignment submission confirmation" bildirimi bırakır; ders silinince de
  kalır (zil rozeti artar). Yeni sistem de teslimde "alındı" bildirimi gönderir; ders silinince o dersin
  bildirimleri de silinir.
- Eski test Moodle'ındaki performans paneli (`perfdebug`) yalnız demo tarayıcısında CSS ile gizlenir.
- Eski Moodle'ın ilk girişte açtığı tanıtım turu demo tarayıcısında bastırılır (Moodle'a tercih yazılmaz).

## Çıktılar

`coverage/demo/<tarih-saat>/`: her pencere için `.webm` ve `-trace.zip`, ayrıca `ekran/`; `hepsi`'de `2pencere/` ve
`4pencere/` alt klasörleri.
`ffmpeg` PATH'te varsa `yan-yana.mp4` de üretilir. Trace: `npx playwright show-trace <dosya>`.

Senaryo 1 iki sistemde veri değiştirmez; senaryo 2 ve 3 yalnız geçici dersin içinde yazar ve ders silinir. Giriş, çıkış,
ders açma ve silmenin oturum ve log kayıtları kalır.
