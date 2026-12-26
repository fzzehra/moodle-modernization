# Eski ve yeni sistem, aynı makinede: k6, Lighthouse, ekran görüntüleri (Seray, 27.12.2026)

**Revizyonlar:** yeni `main` `10ae253c121fc6a19a04ffa64fbaecfbf3f734b4`, eski Moodle `cfe123f26fc7071981fe949cb16cd5a08a8234f1`. Bu ölçüm WBS-5 ve WBS-6 kabul kararlarının yerine geçmez; K8 eşiği yeniden karara bağlanmadı.

## k6, 50 eş zamanlı oturum

| Hedef | Eski p95'ler, ms | Yeni p95'ler, ms | Eski medyan p95 | Yeni medyan p95 | İstek eski / yeni | Hata |
| --- | --- | --- | ---: | ---: | ---: | ---: |
| Ders listesi | 337,67 / 463,22 / 365,67 / 403,00 / 284,61 | 46,71 / 26,44 / 96,40 / 31,23 / 30,55 | 365,67 | 31,23 | 3.538 / 3.750 | 0 |
| Ders sayfası | 656,31 / 428,13 / 340,11 / 453,50 / 589,37 | 34,51 / 18,66 / 35,54 / 18,52 / 36,52 | 453,50 | 34,51 | 3.483 / 3.750 | 0 |
| Ödev sayfası | 468,69 / 789,31 / 489,37 / 540,93 / 581,10 | 150,25 / 117,50 / 154,40 / 76,43 / 123,07 | 540,93 | 123,07 | 3.443 / 3.750 | 0 |
| Notlarım | 759,28 / 524,45 / 508,09 / 470,09 / 530,05 | 25,62 / 72,78 / 27,86 / 30,12 / 21,57 | 524,45 | 27,86 | 3.466 / 3.750 | 0 |
| Dosya indirme, 1 MiB | 79,15 / 147,77 / 75,85 | 46,41 / 41,67 / 52,98 | 79,15 | 46,41 | 4.401 / 4.500 | 0 |

**Dosya indirmenin ilk serisi (tabloda değil).** İlk koşuda yeni sistemin dosyaları Mac klasöründe, Moodle'ınkiler Docker birimindeydi; medyan p95 eski 71,34 / yeni 85,35 ms çıktı ([ham özetler](evidence/dosya-ilk-seri/)). Depolama eşit olmadığı için yeni sistemin dosyaları da Docker birimine alındı ve iki sistem yeniden ölçüldü.

**Ortam.** MacBook (Mac15,12, Apple M3, 8 çekirdek, 16 GiB), macOS 27.2.1, Docker 29.1.3 (8 CPU, 7,65 GiB), güç kablosu takılı. Kota iki sistemde aynı: uygulama 4 CPU/2 GiB, `postgres:17` 2 CPU/1 GiB; üretici k6 2.4.0, 2 CPU/1 GiB. Moodle PHP 8.3 + Apache, hata ayıklama kapalı, OPcache açık. Yeni sistem Release derlemesi, Development ortamı.

**Yöntem.** WBS-6 K8 HTML ve T-FILE-15 protokolleri: 10 sn ısınma; HTML için beşer 15 sn, dosya için üçer 30 sn tekrar; 1 sn bekleme. HTML'de 10 öğrenci hesabına ait 50 ayrı oturum, dosyada tek hesaba ait 50 ayrı oturum. Girişler yükten öncedir. Her yanıtta sayfa işareti, dosyada boyut ve SHA-256 denetlenir. WBS'den farkı: tekrarlar dönüşümlüdür (eski-yeni, yeni-eski) ve ölçülmeyen sistem o sırada duraklatılır.

**Veri.** Moodle laboratuvarının kopyası ve uygulamanın örnek verisi: aynı 3 ders, 4 ödev, 10 öğrenci. Yeni sistemin örnek verisinde not olmadığı için Moodle'daki beş not, WBS-6'daki SQL ile yalnız ölçüm kopyasına eklendi ([notlar.sql](notlar.sql)).

**Sınırlar**

- Yeni sistemde ders listesi, ders ve not sayfalarının HTML'i Blazor kabuğudur; veri sonradan gelir. Moodle'ın HTML'i veriyi içerir. Bu üç satır sayfanın tamamlanma süresi değildir. Ödev sayfası iki sistemde de veriyi içerir.
- Ders listesi ve ders sayfası, yeni sistemin konteyneri port ve depolama düzeltmesi için yeniden oluşturulmadan önce ölçüldü. Ödev, not ve dosya sonradan ölçüldü. Düzeltme bu iki sayfanın içeriğini değiştirmedi.
- Docker Desktop dosya paylaşımı 17 koşuda özet dosyasını yazamadı; sonucu görülmeyen bu koşular aynen tekrarlandı.
- Üretici, uygulama ve veritabanı aynı makinededir. Mac'te arka plan uygulamaları açıktı.

## Lighthouse

Lighthouse 13.9.1, masaüstü ayarı, Playwright Chromium, sayfa başına üç koşu; hücreler **eski / yeni** medyanıdır. İkisi de `ogrenci1` ile, giriş sayfası oturumsuz. Moodle'ın ilk ziyaret turu sayfayı örttüğü için kopyada kapatıldı.

| Sayfa | Performans | Erişilebilirlik | İyi uygulamalar | LCP, ms | Toplam boyut, KiB | İstek |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Giriş | 91 / 100 | 100 / 100 | 100 / 100 | 1.978 / 627 | 2.926 / 308 | 53 / 22 |
| Dersler | 100 / 99 | 99 / 100 | 100 / 100 | 688 / 737 | 2.493 / 383 | 98 / 38 |
| Ders | 100 / 99 | 100 / 100 | 100 / 96 | 690 / 743 | 1.778 / 383 | 102 / 38 |
| Ödev | 99 / 100 | 99 / 100 | 77 / 100 | 690 / 571 | 2.523 / 378 | 105 / 26 |
| Notlarım | 100 / 99 | 100 / 100 | 96 / 100 | 691 / 749 | 2.501 / 382 | 101 / 32 |

Tek kullanıcıyla ve yerel makinede iki sistem de yüksek puan alır; dört sayfada performans farkı 1 puandır. Belirgin fark indirilen boyuttadır. Yeni sistemde LCP, ders listesi, ders ve not sayfalarında Moodle'dan biraz geçtir. `label-content-name-mismatch` erişilebilirlik denetimi giriş dışındaki sayfalarda iki sistemde de başarısızdır (puana etkisi yok). Erişilebilirlik puanı otomatik denetimdir, WCAG uyum kanıtı değildir. Koşuların tamamı: [ozet.json](evidence/lighthouse/ozet.json).

## Ekran görüntüleri

[docs/ekran-karsilastirma](../../../../docs/ekran-karsilastirma/): giriş, dersler, ders, ödev, notlarım; aynı hesap (`ogrenci1`), 1280×800, İngilizce arayüz.

## Yeniden üretme

```bash
sh ortam/testler/metrik-karsilastirma/ayni-makine/kur.sh <özel-dizin>          # yalıtılmış olc-* kopyaları
python3 -I ortam/testler/metrik-karsilastirma/ayni-makine/olc.py <özel-dizin>  # yaklaşık 20 dk; --pilot kısa deneme
python3 ortam/testler/metrik-karsilastirma/ayni-makine/tarayici.py <özel-dizin> <node> <lighthouse/cli/index.js>
```

`kur.sh` ölçümden sonra elle çalıştırılan komutlardan derlendi, baştan sona tek seferde koşulmadı. `<özel-dizin>` Docker'ın erişebildiği bir yerde olmalı (`/Applications` altı paylaşılmaz). Oturum çerezleri yalnız oraya yazılır, depoya konmaz. Ham özetler: [evidence](evidence/), toplu: [ozet.json](evidence/ozet.json).
