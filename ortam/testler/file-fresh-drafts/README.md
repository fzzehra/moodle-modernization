# FILE • Her yüklemeye ayrı taslak

27.12.2026 UTC. **K10 RAM eşiği karşılanmadı.** [Ölçüm özeti](#sonuçlar). [Önceki hata serisi](../sustained-file/README.md) aynı taslağa art arda dosya ekliyordu. Bu deneyde her dosyaya yeni taslak açıldı. [Sınır denetimi](../../../src/Moodle.Infrastructure/Files/DraftUploadService.cs) ve on dosya sınırı korundu.

## Yöntem ve oturum denetimi

- Özel Docker ağındaki Moodle cfe123f ve yeni 2394487 laboratuvar kopyaları. Önceki belleği incelemek için aynı imajlar kullanıldı. Ana dalda sonradan eklenen nosniff filtresi bu imajda yok. Uygulamalar 3 CPU/1,5 GiB, DB 2 CPU/1300 MiB. Aynı ClamAV. WSL Python requests doğrudan localhost üzerinden, önce eski sistem sonra yeni.
- Her sistemde sadece deney için açılan beş ayrı öğrenci hesabı, beş bellek içi oturum, her biri 5 saniyede bir işlem. Pilot 5, ısınma 15, ölçüm 36 × 5 = 180 istek. Isınma ayrı 15 saniye sürdü. Her defasında aynı 1 MiB metin dosyası. Her oturum bir turda tek işlem yürüttü. Veri üretimi için k6 konteyneri kullanılmadı.
- Moodle özel dosyalar formunun ürettiği taslak alanı, yeni sistemde POST /api/v1/file-drafts/ kullanıldı. Oturum sahibi ve taslak numarası daha önce görülürse işlem hata sayıldı. Başarı için yükleme sonucunun doğrulanması ve dosyanın geri okunup bayt sayısı ile SHA-256 değerinin eşleşmesi zorunluydu. Gecikme yalnız yükleme POST süresidir. Hatalar tüm zincir üzerinden sayılır.
- Koşu sonunda Moodle hesapları silindi, kişi başına sıfır sunucu oturumu ve eski çerezle 303 yönlendirmesi doğrulandı. Yeni sistemde çıkış, hesap askıya alma, silindi işareti, parola özetini kaldırma ve güvenlik damgası yenileme uygulandı. Geçici API kapanınca bellekteki ayrı anahtar deposu kaldırıldı. Önceki oturumların asıl laboratuvar API'sine erişiminde 401 doğrulandı. Oturum doğrulaması pilot ön kontrollerinden sonra ölçüme katılan beşer hesap için yapıldı.

## Ölçüm sınırı

[Eski](old.csv) ve [yeni](new.csv) Docker stats örnekleri yalnız uygulama konteynerini kapsar. CPU %100 bir çekirdek, RAM MiB. 180 saniye istek zamanları UTC olarak kaydedildi. Docker stats satırlarında ayrı zaman damgası bulunmadığından seri boyunca eşit örnekleme varsayımıyla yük penceresi yaklaşık olarak 20/202 ile 200/202 arasından kesildi. Kurulum ve boşta dönemi dahil tüm seri de JSON içinde bulunur. Tekrarlı terminal satırları ve örnekler arasındaki kısa tepeler kesinliği sınırlar. Sonuçlar tek eşlenik çalışma ve beş hesap içindir.


## Sonuçlar

| Uygulama | Doğrulanan / denenen | Hata | POST p50 / p95 / p99 ms | CPU ort / tepe % (yaklaşık) | RAM ort / tepe MiB (yaklaşık) |
|---|---:|---:|---:|---:|---:|
| [Moodle](old.json) | 180/180 | %0 | 76,24 / 115,59 / 149,50 | 12,31 / 122,39 | 134,23 / 174,50 |
| [Yeni](new.json) | 180/180 | %0 | 48,94 / 71,09 / 91,48 | 4,95 / 55,54 | 178,60 / 187,80 |

Her iki tarafta 1 doğrulanmış yükleme/s. İki pilotta toplam 10 ve ısınmada toplam 30 ek işlem başarılı. Moodle ölçümü 10:49:28–10:52:28, yeni 10:53:20–10:56:20 UTC. Tam seride eski ve yeni sistem CPU ortalama/tepe %12,34/122,39 ve %6,77/104,18, RAM 134,15/174,50 ve 175,03/188,90 MiB. Yeni sistem kapandıktan sonraki üç boş satır dışlandı. İki hesaplama da aynı K10 kararını veriyor. Yeni sistemde tahmini ortalama RAM +44,37 MiB, tepe +13,30 MiB. PostgreSQL, dış tarayıcı ve yük üreticisi uygulama konteyneri değerlerine dahil edilmedi.

Ön pilotta doğrulama aralığı 30 dakika olan oturum çerezinin damga değişiminden hemen sonra reddi doğrulanamadı. Bu ön pilotun beş hesabı devre dışı, parola özetleri kaldırıldı ve damgaları yenilendi. Ölçümden önce 30 dakikalık aralık doldu. İkinci ön kontrolde konteynerin kaldırılmasını bekleyen kontrol erken çalıştı. Son seride konteynerin gerçekten kalkması beklendi ve oturum reddi beş hesapta da denetlendi. Laboratuvarda toplam 15 geçici yeni hesap kapalı ve parolasız, Moodle tarafında etkin test hesabı kalmadı. Ön kontroller performans hesabının dışında tutuldu.

Aynı dizinde `python3 check.py` ham istek durumlarını, kayıtlı doğrulama işaretlerini, gecikmeleri, kaynak istatistiklerini ve kapatılan oturum sayılarını kontrol eder. CSV ve JSON çıktılarında kimlik belirteci bulunmaz. Bu koşu önceki taslak hatalarının hangi durumda giderildiğini belgeler. 50 VU tarayıcı kabulü ayrıca kapasite doğrulaması gerektirir.
