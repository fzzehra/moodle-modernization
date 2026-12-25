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

1. Docker Desktop açık ("Engine running").
2. Eski Moodle ve yeni sistem başlatıldı (ön koşullar). `down` ve `docker volume prune` çalıştırılmadı.
3. Ağ ve güç: bilgisayar prizde, uyku kapalı.
4. Sunumdan 10 dakika önce demoyu bir kez baştan sona çalıştır.
5. Sunum komutunu çalıştır: ısınma satırlarında iki sistem de "hazır" demeli.
6. Ekran 1920x1080 değilse `DEMO_SCREEN` ayarlı.
7. Demo kendiliğinden ilerler. Yalnız bir adım hata verirse (doğrulama farkı dahil) durur: `R` adımı tekrar dener,
   `Q` çıkar. Yeniden denenen adımlar demo sonunda listelenir. Terminal etkileşimli değilse sormadan hatayla çıkar.
8. Konteynerleri yeniden başlattıktan sonra demoya başlamadan en az 2-3 dakika bekle. Demo sırasında Wi-Fi/VPN
   değiştirme, konteyner başlatma ya da durdurma. Bir koşu, Wi-Fi erişim noktası geçişi sırasında
   `ERR_NETWORK_CHANGED` ile kaldı. Demo tamamen yereldir; sunumda Wi-Fi'ı kapatmak bunu önleyebilir (denenmedi).

## Çalıştırma (PowerShell, depo kökünden)

    node tests/e2e/demo/run.mjs          # senaryo 1
    node tests/e2e/demo/run.mjs 2        # senaryo 2
    node tests/e2e/demo/run.mjs hepsi    # 1, ardından 2 (aynı pencerelerde)

- **Senaryo 1** (ogrenci1, yalnız okuma): giriş, ders listesi, SENG101, Ödev 1, teslimim, notlarım, çıkış.
- **Senaryo 2** (ogrenci7, teslim): giriş, "Demo Dersi", "Demo Ödevi" (teslim yok), metni yaz ve kaydet,
  "teslim edildi", çıkış.

| Ortam değişkeni | Varsayılan | Anlamı |
| --- | --- | --- |
| `DEMO_SPEED` | `normal` | `yavaş`, `normal`, `hızlı` |
| `DEMO_SCREEN` | `1920x1080` | Ekran boyutu; her pencere genişliğin yarısı. Görev çubuğu örtüyorsa `1920x1040` |
| `DEMO_OLD_URL`, `DEMO_NEW_URL` | 8000, 8080 | Sistem adresleri |
| `DEMO_OLD_WEB`, `DEMO_OLD_DB` | `moodle-docker-webserver-1`, `moodle-docker-db-1` | Eski Moodle konteynerleri |

Örnek: `$env:DEMO_SPEED='yavaş'; node tests/e2e/demo/run.mjs`
(değişken PowerShell oturumunda kalır; `Remove-Item Env:DEMO_SPEED` ile silin).

Her çalıştırma önce bir ısınma yapar: pencereler açılmadan demodaki sayfaları iki sistemde arka planda bir kez
açar (sınır 180 sn; demoda sayfa açılışı 120 sn, doğrulamalar 20 sn).

## Geçici demo dersi (senaryo 2)

Pencereler açılmadan önce iki sistemde de `DEMO-<tarih>-<saat>` kısa adlı "Demo Dersi" açılır (ogretmen1 öğretmen,
ogrenci7 öğrenci, metin teslimli "Demo Ödevi"); koşu bitince, hata ya da `Q` ile çıkınca da silinir.

- Eski Moodle: `runtestscenario.php` ve `admin/cli/delete_course.php` (`docker exec`); veritabanı yalnız okunur.
- Yeni sistem: kendi HTTP API'si (yonetici1).
- Yalnız kısa adı bu kalıpta **ve** kimlik numarası `yanyana-<kısa ad>` olan dersler silinir.
- Her koşu (senaryo 1 dahil) başında yarım kalmış demo derslerini temizler.
- Demoyu `Ctrl+C` ile değil `Q` ile kapatın; `Ctrl+C` temizliği atlar, ders bir sonraki koşuda silinir.

Bilinen farklar (demo bunları gizlemez):

- `hepsi` ile senaryo 1'in ders listesinde sağda "Demo Dersi" de görünür: yeni sistem öğrenciye tüm görünür dersleri
  listeler, eski Moodle yalnız kayıtlı olduklarını.
- Eski Moodle her teslimde ogrenci7'ye "Assignment submission confirmation" bildirimi bırakır; ders silinince de
  kalır (zil rozeti artar). Yeni sistem teslimde henüz bildirim üretmez (ASG olayları bağlı değil).
- Eski test Moodle'ında performans hata ayıklama paneli açıktır (`perfdebug`); sayfa altında görünür.
- Eski Moodle'ın ilk girişte açtığı tanıtım turu demo tarayıcısında bastırılır (Moodle'a tercih yazılmaz).

## Çıktılar

`coverage/demo/<tarih-saat>/`: `eski.webm`, `yeni.webm`, `eski-trace.zip`, `yeni-trace.zip`, `ekran/`.
`ffmpeg` PATH'te varsa `yan-yana.mp4` de üretilir. Trace: `npx playwright show-trace <dosya>`.

Senaryo 1 iki sistemde veri değiştirmez; senaryo 2 yalnız geçici dersin içinde yazar ve ders silinir. Giriş, çıkış,
ders açma ve silmenin oturum ve log kayıtları kalır.
