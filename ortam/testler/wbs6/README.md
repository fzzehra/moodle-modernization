# WBS-6 K8/K9/K10 ölçüm çalıştırıcıları

Bu dizin Aslı Ceren'in performans ölçüm bölümüdür. Üretim kodunu değiştirmez. Moodle kaynağı ve mevcut test verileri silinmez; `wbs6-*` adlarıyla ayrı Docker kopyaları kullanılır. Ölçüm tarihinde ortak WBS-6 iskeleti bulunmadığından sonuçlar bağımsız raporlanmıştır; teslim özeti artık docs/WBS-6-kalite-olcumu.md §2 içindedir.

## Ön koşullar

- WSL Ubuntu, Docker Desktop Linux motoru, 8 mantıksal CPU ve yaklaşık 7,66 GiB Docker RAM.
- Repo ve Moodle kaynağı Linux dosya sisteminde olmalı. Bu ölçümde `/home/asl_ceren_can/moodle-modernization` ve kardeş `moodle-lab/moodle` kullanıldı.
- Moodle `cfe123f26fc7071981fe949cb16cd5a08a8234f1`, yeni uygulama `9b99f11`; aynı `ortam/ornek-veri.feature` verisi.
- k6 2.4.0: `/home/asl_ceren_can/moodle-lab/bin/k6`. Playwright 1.56.1 (`tests/e2e/node_modules`) ve mevcut `mcr.microsoft.com/playwright:v1.56.1-noble` Chromium imajı.
- Kaynak `moodle-docker-db-1` durdurulmuş olmalı. Cold-copy kaynağının adı bu kurulumda Docker inspect ile belirlenir. Başka kurulumda setup.py içindeki açık ortam isimleri incelenmelidir.

## İzole kurulum

Komutlar WSL içinde repo kökünden çalıştırılır. `setup.py` var olan WBS-6 konteyner/volume adlarında üzerine yazmayı reddeder. İsimler daha önce oluşturulduysa yeni bir proje öneki seçilmeden yeniden sıfırdan çalıştırılmaz. `--resume` yalnız bu çalışmanın kurulumu yarıda kaldığında kullanılır; kaynak veriyi yeniden kopyalamaz. Hazırlık komutları ham örnek veriyi coverage içinde tutar; bu dizin Git'e eklenmez.

```bash
python3 ortam/testler/wbs6/setup.py
python3 ortam/testler/wbs6/preflight.py
python3 ortam/testler/wbs6/freeze.py
docker stop wbs6-clamav
python3 ortam/testler/wbs6/run.py --pilot
python3 ortam/testler/wbs6/run.py
python3 ortam/testler/wbs6/audit.py
python3 ortam/testler/wbs6/manifest.py
python3 ortam/testler/wbs6/summarize.py
python3 ortam/testler/wbs6/verify.py
```

`freeze.py`, seed tamamlandıktan sonra dosya deposunu koruyarak yalnız ölçüm konteynerinde yeniden seed'i kapatır. Mevcut FILE seed her başlangıçta tarama gerektirdiğinden ClamAV'sız yeniden başlatma öncesinde gereklidir. Gerçek ClamAV yalnız hazırlıkta kullanılır; dört okuma senaryosunda tarama yükü ölçülmez. Başlangıç hataları ayrıca raporlanır. Test kullanıcılarının parolaları kullanıcı adlarıyla aynıdır; bunlar ortak sentetik fixture hesaplarıdır. `setup.py` parola sıfırlamasını yalnız kopya Moodle DB'sinde yapar.

## Protokol

- Dört hedef: katalog, SENG101 ders sayfası, SENG101 Ödev 1 ve kişisel not raporu.
- HTML: orijinal `constant-vus`, bağımsız cookie jar, 5/50 VU, hedef başına 1 sn bekleme, 10 sn ısınma + beşer 15 sn ölçüm, her koşu sonrası 5 sn ara. Login/setup dışarıda; 50 VU on öğrencinin beşer bağımsız oturumudur. Başarı HTTP 200 + aynı URL + beklenen sayfa işaretidir; yeni sistem oturumları gerçek API ile kendi teslim/notunu ayrıca doğrular. Eski not raporunda kayıtlı puanı olan öğrencilerin beklenen puanı da aranır.
- Tarayıcı: ayrı Playwright/Chromium ölçümü, bağımsız context/cookie jar, aynı VU/süre/tekrar/bekleme düzeni. Başlangıç boş sayfadan `goto` ile başlar, DOMContentLoaded ve beklenen gerçek içeriğin görünür olmasıyla biter. Oturum kurulumu dışarıdadır. Katalogda Moodle kategorileri, yeni sistemde ders tablosu görünürlük ölçütüdür; aynı bilgi yoğunluğu varsayılmaz.
- Yeni CRS/GRD sayfalarında HTML, içeriğin görünür olma ölçümü değildir (`OnAfterRenderAsync`). Browser ve HTML örnekleri birleştirilmez. Başlangıç k6 protokolüyle alınan eski tablo da yeni eşit-kotalı koşuların yerine geçirilmez.
- Ölçüm yükleri sırayla çalışır. Karşı sistem/app DB durdurulur. App: 4 CPU/2 GiB; PostgreSQL: 2 CPU/1 GiB; generator: 2 CPU/3 GiB, 1 GiB shm. Bunlar önceki WBS-1 ölçümünde olmayan eşit kotalardır; yeni çiftin karşılaştırılabilirliğini sağlar, tarihsel mutlak değer eşitliği sağlamaz.
- K10: HTML için `docker stats` örnekleri ilk/son hedef istek tamamlanma aralığına; browser için ölçüm başlangıcı/son navigasyon tamamlanması aralığına süzülür. Toplu timeout halinde dar sonuç zaman aralığı gerçek browser yükünü dışlamaz. CPU %100 bir mantıksal CPU'dur; toplam CPU ortalaması/tepe ve RAM MiB aynı bileşenler için karşılaştırılır. Başlangıç/login örnekleri dışarıda tutulur. Generator ayrıca örneklenir; backend K10'a eklenmez.
- Kısa/uzun isteklerin 15 sn pencere sonrası tamamlanması orijinal k6 graceful-stop yaklaşımıyla korunur. İstek/sn, tamamlanan hedef sayısı / nominal 15 saniyedir; uzun kuyrukta gerçek duvar saati throughput'u ile aynı değildir. Browser ölçümünde en çok 15 sn navigasyon zaman aşımı + 1 sn bekleme kuyruğu olabilir.

## Kanıt ve tekrar güvenliği

`evidence/` altında environment/fixture/targets JSON, her koşunun summary, ham points ve resource örnekleri, execution durumları ve üretilmiş tablolar bulunur. Çerezler, auth cevapları, DB/dataroot kopyaları ve ayrıntılı çalışma günlükleri `coverage/wbs6-private` içinde kalır. Hatalı pilotlar `evidence/failures` altında saklanır; ısınma/pilot kayıtları beş ölçüm tekrarına eklenmez. `run.py` tamamlanmış başarılı çalışmaları tekrar yazmaz; eksik/başarısız koşuların dosyalarını arşivleyip yeniden deneyebilir. Browser hatalı navigasyon sayıları başarısız sonuç olarak korunur.

Mann–Whitney U yalnız beş koşunun p95 değerleriyle hesaplanır (n=5+5); binlerce isteği bağımsız örnek saymaz. Hatasız/sansürsüz serilerde tam permütasyon iki yönlü p ve planlanan 16 karşılaştırma ailesi üzerinde Holm düzeltmesi raporlanır. Hata/timeout olan browser serisinde gerçek veri-hazır gecikme oranı ve U testi üretilmez; gözlenen deneme süreleri ile başarılı throughput ayrı tutulur. Aynı host/cache, sabit eski-sonra-yeni sıra ve kısa pencere bağımsızlık/değiştirilebilirlik varsayımını sınırlar. Sonuçlar nedensellik veya bütün üretim ölçekleri için kanıt değildir.

## Kesinti sonrası devam ve değerlendirme

```bash
python3 ortam/testler/wbs6/run.py --mode browser
```

Tamamlanmış gruplar tekrar ölçülmez. Hatalı seçici koşuları önce `evidence/failures/` altına arşivlenir; dosyası bulunan gerçek ürün hataları sonucu iyileştirmek için yeniden seçilmez. Pilotlar içerik hatasında da durur. Aracın dönüş kodu sıfırsa ham veri toplanmıştır; hedef hata oranı ayrıca okunmalıdır. Seçici düzeltmelerinin gerekçeleri [arşiv açıklamasındadır](evidence/failures/README.md).

Bu çalışmanın kalan yeni sistem tarayıcı koşuları kullanım sınırı kesintisinden sonra ertesi gün tamamlandı. Sabit sıra ve gün farkı ek confounder'dır. Yeni tarayıcı/context her tekrarda sıfırlanır; ısınma sunucu cache'ini hazırlar, istemcinin ilk navigasyonu soğuktur. Aynı hosttaki 50 context/2 CPU yük üreticisi gecikmeyi etkileyebilir. Bu veri tek başına sunucu ölçeklenebilirliği veya dilin performansı için nedensel kanıt değildir. Bağımsız yük üretici hostuyla AB/BA tekrarları daha güçlü doğrulama sağlar.

`verify.py`, 160 ölçümün summary/execution/ham hedef sayıları ve hata oranlarının tutarlılığını, Python sözdizimini ve U fonksiyonunun iki bilinen uç/bağlı örneğini denetler. Yük veya üretim birim testi değildir. `audit.py` ölçüm bittikten sonra yalnız izole DB'leri başlatır. İş bitiminde yalnız `wbs6-*` uygulama/DB/tarama konteynerlerini durdurmak mümkündür; volume'lar ve kaynak konteynerler korunur.

Paylaşılan k6 özetlerinden otomatik `setup_data` oturum alanı çıkarıldı; performans metrikleri değişmedi. Önce/sonra metrik SHA-256 değerleri [redaksiyon denetiminde](evidence/redaction-audit.json) bulunur. Özgün oturumlu özetler yalnız Git dışında özel çalışma dizininde korunur.

Hedef performans tabloları yalnız `page_response_ms`, `page_requests` ve `page_failure_rate` metriklerinden üretilir. Yerleşik k6 `http_*` serileri login/setup API isteklerini de içerir; hedef p95/throughput/hata hesabında kullanılmaz.

## Teslim doğrulaması

`python3 ortam/testler/wbs6/verify_delivery.py` mevcut ham veriyi ve tabloları bellekte yeniden hesaplar; kanıtları yazmaz. `inventory.json` özgün 950 dosyayı sınıflandırır. [Teslim kontrolü](delivery-validation.json) ve [envanter](INVENTORY.md) teslim kapsamını gösterir. Güncel sürüm tekrar planı ayrıntılı performans raporundadır. Yeni kampanya için mevcut `run.py` doğrudan kullanılmamalıdır: çıktı dizini ve konteyner adları sabittir.
