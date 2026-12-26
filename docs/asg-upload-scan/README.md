# Oturumlu ASG ve FILE denetimi

26.12.2026. Yeni sistem `2394487`, Moodle `cfe123f`, izole kopyalar. [ZAP 2.17.0 pasif gözlemleri](passive.json) için öğrenci ve öğretmen ayrı oturumlarla normal GET istekleri yaptı. Yanıt satırları sistem, rol, yol, HTTP kodu, gövde bayt sayısı ve ilk 500 baytta giriş yolu bulunup bulunmadığını gösterir. Tüm 14 yanıt HTTP 200, tarama kuyruğu sıfır. Moodle ilk denemede ana makine adı nedeniyle 303 döndürdü. Yalnız yerel iki sayfayı gerçek Host başlığıyla ileten ara sunucuyla tekrar edildi. 303 yanıtlarına ait sekiz uyarı sonuçtan ayrıldı. Oturumlar, ham başlıklar ve gövdeler yayımlanmadı.

- Moodle ödev ve kişisel dosya HTML sayfalarında 58 uyarı örneği görüldü. İki yüksek uyarı 20020 kuralının PHP ve Apache sürüm bildirimlerine dayanıyor. Dağıtımın yama durumu bilinmeden doğrulanmış açık sayılmaz. Yönlendirme uyarıları da veri sızıntısı kanıtlamıyor.
- Yeni sistemde beş JSON yolunda 10021 uyarısı görüldü. X-Content-Type-Options başlığı eksikti. Bu bir savunma eksikliğidir. İçerik yürütüldüğüne dair kanıt yok. ASG ve taslak yükleme grupları ayrı düzeltme kapsamındadır. /users/me/quota ortak FILE uç noktası olarak sahibine bırakıldı.
- Kapsamlar farklıdır. ZAP uyarıları iki sistem için güvenlik puanına dönüştürülemez. Aktif tarama, form gönderimi veya dosya içeriği denemesi yapılmadı.

## Bağımlılıklar

[Trivy paket eşleşmeleri](dependencies.json), veritabanı şema 2, 26.12.2026 07:15 UTC. Yerel kaynaklar salt okunur bağlandı. Veritabanı güncellemesinden sonra çevrimdışı `trivy fs --skip-db-update --offline-scan --scanners vuln` çalıştırıldı.

Moodle kaynağındaki Composer ve npm kilit dosyalarında 1 kritik, 3 yüksek, 18 orta, 3 düşük ve 4 bilinmeyen eşleşme var. Kurulu sürüm ve çalışma anındaki erişilebilirlik ayrıca incelenmeli. Yeni sistemin temiz kaynak ağacında Trivy desteklenen manifest bulamadı. Derlemeden sonra bulunan 12 manifestten yalnız Debug kümesi raporlandı. Üç orta kayıt aynı Identity.EntityFrameworkCore 10.0.0 bağımlılığı ve aynı CVE ile ilişkili. Ortak kimlik yönetimi paketine müdahale edilmedi. Önceki [imaj denetimi](../asg-file-security-local.md) ayrı kapsamda korunuyor.
