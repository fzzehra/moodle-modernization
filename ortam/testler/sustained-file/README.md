# FILE yükleme, çalışma kümesi ve GC • 26–27 Aralık 2026

[Önceki yükleme sürücüsü](../upload-comparison/2026-12-26/upload.js) ile eski cfe123f ve yeni 2394487, ASG kısa profilindeki revizyon. Her uygulama 3 CPU ve 1536 MiB, her veritabanı 2 CPU ve 1300 MiB. Aynı özel Docker ağı ve ClamAV. Her iki sistemde aynı tek sentetik öğrenci, 5 oturum, oturuma özel taslak ve aynı 1 MiB dosya. Oturum ve taslak oluşturma ölçüm dışındadır. Her başarılı yükleme geri okunur, boyut ve SHA-256 sınanır. Bekleme 1 saniye. Önce eski sonra yeni. Her çiftte 15 saniye ısınma, 5 saniye ara, 180 saniye yük, 45 saniye dinlenme. Aynı oturumların ısınma verisi korunur.

İlk başlatmada k6 özel oturum dizinini okuyamadı. O deneme yük üretmeden sonlandı. Dizin düzeltildi ve yeni oturumlar hazırlandı. İlk sayaç oturumu açıkken ikinci toplama isteği reddedildi. Yalnız gerçek zaman damgalı örnekler kullanıldı. Bu çalışma tek karşılaştırmadır. Önceki tarihsel WBS-6 serilerine eklenmedi.

Uygulama CPU ve bellek örnekleri Docker stats çıktısından sıralı olarak alınmıştır. Isınma ve dinlenme dahil tekrarlı ekran örnekleri ağırlıklı ortalamayı etkileyebilir. CPU %100 bir mantıksal çekirdeğe karşılık gelir. DB ve üretici hariç, yeni uygulamada .NET sayaç aracı dahildir. System.Runtime süreç ölçümleri ve konteyner RAM verisi farklı kapsamlardadır. Zamanlar UTC, times dosyalarında sırasıyla ısınma ve ölçüm başlangıç/bitişleri yer alır. Çözümleme için bu dizinde `python3 analyze.py` çalıştırılır.

## Sonuçlar

| Uygulama | Yükleme isteği | Başarı | Hata | CPU ort / tepe % | RAM ort / tepe MiB |
|---|---:|---:|---:|---:|---:|
| [Moodle](old-180.json) | 800 | 740 | 60 (%7,50) | 14,67 / 68,96 | 156,84 / 163,50 |
| [Yeni](new-180.json) | 875 | 0 | 875 (%100) | 9,96 / 42,84 | 250,90 / 261,80 |

Her taslakta ısınma adları yeniden kullanıldı. Moodle HTTP 200 ile beklenmeyen gövde, yeni uygulama HTTP 422 döndürdü. Yeni sistemde taslak başına varsayılan 10 dosya sınırı, [yükleme kontrolü](../../../src/Moodle.Infrastructure/Files/DraftUploadService.cs) ve [ayarlar](../../../src/Moodle.Application/Files/UploadValidation.cs) incelendi. Ad çakışmasında yeni ad üretilir. Isınmada kullanılan alanla birlikte bu durum limit reddiyle uyumludur. Hata anahtarı yalnız application_error olarak tutulduğundan bütün retlerin tek sebebi kanıtlanamaz. Başarılı okumalarda özet uyuşmazlığı yok. İki tarafta başarı hacimleri farklı olduğundan 180 saniye RAM ve gecikme değerleri K10 için karşılaştırılabilir kabul verisi sağlamaz.

[Ham sayaçlar](runtime.csv) 20:44:14–20:53:13 UTC. Yeni yük penceresi 20:50:39–20:53:40. Son 27 saniye ve yük sonrası GC örnekleri eksik. Ölçüm öncesi, ölçülen tepe ve son gözlemde süreç çalışma kümesi 289,88 → 295,95 → 288,18 MiB, GC committed 80,57 → 81,07 → 74,50 MiB. 630,40 MiB süreç tahsisi, 25 gen0, sıfır gen1/gen2 ve 64 ms duraklama var. LOH 1,59 MiB. Kapsam ret yanıtları ağırlıklıdır. Başarılı yüklemeye ait kalıcı bellek büyümesini bu verilerle ayırmak mümkün olmadı. Davranış veya kaynak sınırları değiştirilmedi.

Tekrar protokolü her iki sistemde sekiz yüklemede bir taze taslak açar. Isınma ve yük farklı taslaklarla başlar. Hatalar eşik dışındaysa o seri yalnız tanıda tutulur. [Tarihsel kısa yük](../upload-comparison/2026-12-26/README.md) ve [K10 kararı](../../../docs/WBS-6-kalite-olcumu.md) korunur.
