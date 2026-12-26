# ASG • Uzun HTML bellek gözlemi

26.12.2026 UTC. [Önceki kısa profil](../profile-2394487/README.md) ile aynı imajlar (2394487 ve cfe123f), aynı SENG101 ödev sayfası ve aynı beş sentetik öğrenci. 4 CPU/2 GiB uygulama, 2 CPU/1 GiB veritabanı. [HTML sürücüsü](../wbs6-current-latest/html.js) yeni kopya adresi, Ö çözümlemesi ve p99 ile kullanıldı. Sistemler sırayla yeni, eski. Her sistemde 15 s ısınma, 5 s ara, 180 s yük, 45 s boşta. Eşit süreli kapalı modelde hızlı hedef daha fazla istek alır. Tek çift, tanı koşusu. K10 kabul kararı açık ve önceki RAM başarısızlığı sürüyor.

| Sistem | Başarılı HTML | Hata | p95 / p99 ms | CPU ort / tepe % | RAM ort / tepe MiB |
|---|---:|---:|---:|---:|---:|
| [Moodle](old-180.json) | 700 | 0 | 355,74 / 393,45 | 52,61 / 161,67 | 240,47 / 251,70 |
| [Yeni](new-180.json) | 885 | 0 | 26,05 / 34,42 | 9,76 / 117,84 | 211,76 / 239,10 |

Docker örnekleri uygulama konteynerine ait. Isınma ve bekleme dahil [525 eski](old.csv) ve [507 yeni](new.csv) satırın aritmetik ortalaması ve örnek tepesi. Docker terminali tekrar eden satırlar üretebilir. Sayılar zaman ağırlıklı değildir. Yeni konteynerde dotnet-counters da çalıştı. CPU %100 bir çekirdektir. Zamanlar .times dosyasında ısınma başı/sonu ve asıl koşu başı/sonudur.

[System.Runtime](runtime.csv) 1 s, 9 dakika. Ölçüm öncesi son değer, yük tepesi ve 336 yük sonrası örneğin sonuncusunda çalışma kümesi 267,90 → 280,85 → 244,52 MiB, GC committed 62,32 → 70,12 → 57,51 MiB. LOH son GC ölçümü 1,59 MiB. 782,26 MiB toplam tahsis, 26/1/1 gen0/1/2 koleksiyonu ve 147 ms duraklama kaydedildi. Toplam tahsis süreç genelinde kısa ömürlü nesneleri içerir. Isınma sonrasına göre gözlem sonunda çalışma kümesi ve GC taahhüdü azaldı. Kalıcı sızıntı ya da belirli bir metotta darboğaz saptanmadı.

Aynı dizinde `python3 analyze.py` ile özetler hesaplanır. Sonraki başlık ve arayüz değişiklikleri bu imajda yoktur. Geçerli WBS-6 eşikleri, 5 VU tarayıcı sonuçları ve 50 VU kapasite kararı korunur.
