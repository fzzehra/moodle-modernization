# Oturumlu ASG ve FILE denetimi

26.12.2026. Yeni sistem `2394487`, Moodle `cfe123f`, izole kopyalar. [ZAP 2.17.0 pasif gözlemleri](passive.json) için öğrenci ve öğretmen ayrı oturumlarla normal GET istekleri yaptı. Yanıt satırları sistem, rol, yol, HTTP kodu, gövde bayt sayısı ve ilk 500 baytta giriş yolu bulunup bulunmadığını gösterir. Tüm 14 yanıt HTTP 200, tarama kuyruğu sıfır. Moodle ilk denemede ana makine adı nedeniyle 303 döndürdü. Yalnız yerel iki sayfayı gerçek Host başlığıyla ileten ara sunucuyla tekrar edildi. 303 yanıtlarına ait sekiz uyarı sonuçtan ayrıldı. Oturumlar, ham başlıklar ve gövdeler yayımlanmadı.

- Moodle ödev ve kişisel dosya HTML sayfalarında 58 uyarı örneği görüldü. İki yüksek uyarı 20020 kuralının PHP ve Apache sürüm bildirimlerine dayanıyor. Dağıtımın yama durumu bilinmeden doğrulanmış açık sayılmaz. Yönlendirme uyarıları da veri sızıntısı kanıtlamıyor.
- Yeni sistemde beş JSON yolunda 10021 uyarısı görüldü. X-Content-Type-Options başlığı eksikti. Bu bir savunma eksikliğidir. İçerik yürütüldüğüne dair kanıt yok. ASG ve taslak yükleme grupları ayrı düzeltme kapsamındadır. /users/me/quota ortak FILE uç noktası olarak sahibine bırakıldı.
- Kapsamlar farklıdır. ZAP uyarıları iki sistem için güvenlik puanına dönüştürülemez. Aktif tarama, form gönderimi veya dosya içeriği denemesi yapılmadı.

## Bağımlılıklar

[Trivy paket eşleşmeleri](dependencies.json), veritabanı şema 2, 26.12.2026 07:15 UTC. Yerel kaynaklar salt okunur bağlandı. Veritabanı güncellemesinden sonra çevrimdışı `trivy fs --skip-db-update --offline-scan --scanners vuln` çalıştırıldı.

Moodle kaynağındaki Composer ve npm kilit dosyalarında 1 kritik, 3 yüksek, 18 orta, 3 düşük ve 4 bilinmeyen eşleşme var. Kurulu sürüm ve çalışma anındaki erişilebilirlik ayrıca incelenmeli. Yeni sistemin temiz kaynak ağacında Trivy desteklenen manifest bulamadı. Derlemeden sonra bulunan 12 manifestten yalnız Debug kümesi raporlandı. Üç orta kayıt aynı Identity.EntityFrameworkCore 10.0.0 bağımlılığı ve aynı CVE ile ilişkili. Ortak kimlik yönetimi paketine müdahale edilmedi. Önceki [imaj denetimi](../asg-file-security-local.md) ayrı kapsamda korunuyor.

## 26.12.2026 takip kontrolü

[Başlık düzeltmesi #256](https://github.com/fzzehra/moodle-modernization/pull/256) ASG ve taslak gruplarında etkin. [#265](https://github.com/fzzehra/moodle-modernization/pull/265) kaynaklarında PostgreSQL üzerinde birlikte koşulan [AssignmentApiTests](../../tests/Moodle.IntegrationTests/AssignmentApiTests.cs) ve [FileUploadV2Tests](../../tests/Moodle.IntegrationTests/FileUploadV2Tests.cs) 56/56 geçti. İki Json_response_disables_content_type_sniffing testi, oturumlu can-create ve file-drafts/limits JSON yanıtlarında tek bir X-Content-Type-Options değeri ve nosniff bekliyor. Bu iki kontrol bütün uçların yeniden tarandığı anlamına gelmez. Ortak kota ucu ayrı değerlendirilmelidir.

Trivy’nin yeni sistemdeki üç eşleşmesi aynı [ortak Infrastructure paketine](../../src/Moodle.Infrastructure/Moodle.Infrastructure.csproj) dayanıyor. NuGet restore da NU1902 ile Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.0 için [GHSA-47j5-f64q-w7xc / CVE-2026-136581](https://github.com/advisories/GHSA-47j5-f64q-w7xc) uyarısını üretti. Etkilenen sürüm doğrulandı. ASG veya FILE içinde ayrı bir açık gösterilmedi. AUTH ve ortak altyapı sahipleri .NET 10 hattında en az 10.0.16 ile paket uyumunu, kimlik doğrulama ve yetki regresyonlarını kontrol edip yayımlanan imajın bağımlılıklarını yeniden taramalı. Moodle kilit dosyası eşleşmeleri kurulu ve çalışan bileşenler doğrulanmadan açık sayısına çevrilmedi. Aktif ZAP sonucu yok.

### 27.12.2026 • İki rol için yeniden doğrulama

[Oturumlu API regresyonu](../../tests/Moodle.IntegrationTests/FileUploadV2Tests.cs) izole PostgreSQL ve gerçek HTTP uygulama test sunucusu ile öğrenci ve öğretmen oturumları açtı. Her iki rol için ödev listesi, oluşturma yetkisi, ödev ayrıntısı ve dosya taslağı sınırlarında sekiz GET yanıtının her biri HTTP 200, application/json ve tek nosniff değeri döndürdü. İki test geçti, sıfır hata ve atlama. Tekrar filtresi: `FullyQualifiedName~Assignment_and_upload_json_responses`.

Bu doğrulama #256 başlık düzeltmesinin kapsamındadır. Ortak /users/me/quota İrem'in incelemesine açık. Önceki pasif ZAP kaydı tarihsel gözlemdir. Aktif ZAP için sonuç yok.
