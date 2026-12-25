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
   değiştirme, konteyner başlatma ya da durdurma.

## Çalıştırma (PowerShell, depo kökünden)

    node tests/e2e/demo/run.mjs

| Ortam değişkeni | Varsayılan | Anlamı |
| --- | --- | --- |
| `DEMO_SPEED` | `normal` | `yavaş`, `normal`, `hızlı` |
| `DEMO_SCREEN` | `1920x1080` | Ekran boyutu; her pencere genişliğin yarısı. Görev çubuğu örtüyorsa `1920x1040` |
| `DEMO_OLD_URL`, `DEMO_NEW_URL` | 8000, 8080 | Sistem adresleri |

Örnek: `$env:DEMO_SPEED='yavaş'; node tests/e2e/demo/run.mjs`
(değişken PowerShell oturumunda kalır; `Remove-Item Env:DEMO_SPEED` ile silin).

Her çalıştırma önce bir ısınma yapar: pencereler açılmadan demodaki sayfaları iki sistemde arka planda bir kez
açar (sınır 180 sn; demoda sayfa açılışı 120 sn, doğrulamalar 20 sn).

## Çıktılar

`coverage/demo/<tarih-saat>/`: `eski.webm`, `yeni.webm`, `eski-trace.zip`, `yeni-trace.zip`, `ekran/`.
`ffmpeg` PATH'te varsa `yan-yana.mp4` de üretilir. Trace: `npx playwright show-trace <dosya>`.

Demo iki sistemde veri değiştirmez (giriş ve çıkışın oturum ve log kayıtları dışında).
