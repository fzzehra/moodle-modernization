# WBS-6 K8/K9/K10 — Aslı Ceren performans ölçüm bölümü

**Durum:** 02–03.12.2026 gerçek ölçümleri ve ham veri denetimi tamamlandı. 160 ölçüm koşusu kaydedildi; ürünün tüm performans kriterleri geçtiği iddia edilmez. HTML K8/K9 geçti; K10 bütünüyle geçmedi. Tarayıcı ek ölçümleri ayrı değerlendirilir.

## Amaç ve ölçüm sınırı

[WBS-1 §6 ve §8](WBS-1-analiz.md) içindeki K8 (medyan/p95/istek-sn), K9 (yük altında hata < %1) ve K10 (ortalama/tepe CPU ve RAM ≤ eski) yeni sistemde değerlendirilir. K8 hem eski p95'ini aşmamayı hem 50 VU'da ≤ 1.000 ms olmayı ister. Bu rapor yalnız Aslı Ceren'in performans bölümüdür; ölçüm tarihinde ortak WBS-6 iskeleti bulunmadığı için bağımsız hazırlanmıştır; 05.12.2026 tesliminde ortak WBS-6 §2 ile bağlantı kurulmuştur.

Uygulama tabanı `9b99f11`, Moodle kaynağı `cfe123f26fc7071981fe949cb16cd5a08a8234f1`; çalışma dalı `ceren/wbs6-k8-k9-k10`. Önceki açık PR #59/#60 değişiklikleri bu dala taşınmadı. Üretim kodu performans amacıyla değiştirilmedi.

## Ortam ve veri

[Ortam kaydı](../ortam/testler/wbs6/evidence/environment.json), [fixture sayımları](../ortam/testler/wbs6/evidence/fixture.json), [hedef eşlemeleri](../ortam/testler/wbs6/evidence/targets.json).

Intel i7-1165G7, 8 mantıksal CPU, WSL2 Linux ve Docker'a yaklaşık 7,66 GiB RAM. İki sisteme aynı kotalar verildi: uygulama 4 CPU/2 GiB, PostgreSQL 2 CPU/1 GiB. Yük üreticisi 2 CPU/3 GiB ve 1 GiB shm ile aynı hostta çalışır. Karşı sistem ölçüm sırasında durdurulur. Bunlar tarihsel WBS-1 ölçümünde olmayan sınırlardır; eski tablodaki mutlak değerlerle aynı ortam iddiası yapılmaz. Mevcut çift kendi içinde eşit kotalıdır.

Moodle kaynak DB volume'u durdurulmuşken salt okunur cold-copy ile ayrı volume'a kopyalandı. Dataroot da ayrı kopyadır. Kaynak kod bind'i salt okunurdur; konfigürasyon yalnız kopyada override edildi. Yeni sistem ayrı DB ve Release imajı kullanır; Development/debug yapılandırması açıkça kaydedilmiştir. Mevcut proje volume'ları silinmedi.

Her iki tarafta 15 sentetik kullanıcı, 3 ders, 4 ödev, 10 içerikli teslim ve 5 dolu sayısal not doğrulandı. Eski tarafta ayrıca 4 içeriksiz `new` teslim satırı bulunur; yeni ASG'de eşdeğeri yoktur. Yeni genel seed GRD notlarını üretmediğinden SampleDataset'teki aynı beş not yalnız izole DB'ye test fixture'ı olarak yazıldı. Bu işlem WBS-4 veri aktarımı veya üretim seed düzeltmesi değildir. Eski ve yeni SENG101 Ödev 1 puanları ogrenci1–4 için 85/72/90/55 olarak karşılaştırıldı.

Doğrulanan sürümler: PHP 8.3.36, ASP.NET Core/.NET 10.0.15, iki DB'de PostgreSQL 17.12; k6 2.4.0; Node 22.20.0, Playwright 1.56.1, Chromium 141.0.7390.37. [Rol/sürüm denetimi](../ortam/testler/wbs6/evidence/roles-and-versions.json) iki kopyada SENG101'e aktif kayıtlı on Student/student hesabını doğrular. DB fiziksel boyutları Moodle 92.509.875 bayt, yeni sistem 10.188.467 bayttır; ortak iş verisi sayıları eşit olsa da şema/kapsam ve altyapı verisi miktarı eşit değildir. [İmaj kimlikleri ve kaynak kotaları](../ortam/testler/wbs6/evidence/runtime-manifest.json) ayrıca saklanır.

## Korunan protokol ve ek tarayıcı ölçümü

Orijinal [benchmark.sh](../ortam/testler/asg-grd/benchmark.sh), [pages.js](../ortam/testler/asg-grd/pages.js) ve [ham başlangıç kanıtları](../ortam/testler/asg-grd/evidence/k6/results.md) incelendi. 5 ve 50 VU, 10 sn ısınma, beşer 15 sn ölçüm, koşu aralarında 5 sn, her VU hedef isteğinden sonra 1 sn bekleme korundu. Her VU ayrı oturum taşır; 5 VU ilk beş, 50 VU on öğrencinin beşer bağımsız oturumudur. Giriş ve ön kontroller ölçüm dışındadır.

| Senaryo | Moodle | Yeni sistem | İçerik kontrolü |
| --- | --- | --- | --- |
| Katalog | `/course/index.php` | `/courses` | Eski kategori ağacı, yeni ders tablosu; ikisi aynı DOM/bilgi yoğunluğunda değildir |
| SENG101 | `/course/view.php?id=…` | `/courses/{id}` | Doğru ders / eski tarafta ödev bağlantısı, yeni tarafta ders verisi |
| Ödev 1 | `/mod/assign/view.php?id=…` | `/assignments/{id}` | SENG101 Ödev 1 başlığı |
| Not raporu | `/grade/report/user/index.php?id=…` | `/courses/{id}/my-grades` | Kendi oturumu ve beklenen puan/puan yok durumu |

**HTML katmanı:** Hedef metrikleri `page_response_ms`, `page_requests` ve `page_failure_rate` üzerinden hesaplanır; yerleşik `http_*` metrikleri login/setup isteklerini de içerdiği için sonuç tablosuna alınmaz. HTTP 200, son URL ve beklenen sayfa işareti doğrulanır. Yeni oturumlar gerçek kişisel teslim/not API'leriyle ayrıca denetlenir. Ödev başlığı HTML entity'leriyle kodlanabildiğinden Unicode ham dize eşleşmesi yerine sabit başlık kimliği kullanılır. Moodle `new` satırları ortak veri sayısına katılmaz.

**Tarayıcı katmanı:** Ayrı Playwright/Chromium ölçümü, navigasyon başlangıcından DOMContentLoaded ve beklenen görünür içeriğe kadar sürer; login/setup dışarıdadır. Yeni CRS ve GRD `OnAfterRenderAsync` içinde gerçek veriyi yükler; HTML kabuğunun süresi veri-hazır süresi değildir. Tarayıcı ve k6 HTML örnekleri bir havuzda toplanmaz. K8'in orijinal tanımı HTML katmanında uygulanır; tarayıcıya aynı eşikler ek gösterge olarak ayrıca yazılır. İşlevsel eşdeğerlik veya WBS-5 kabulü bu performans sonuçlarından çıkarılmaz.

**K10:** Docker CPU %100 bir mantıksal CPU'yu temsil eder. Uygulama ve DB ayrı karşılaştırılır. Ortalama örnek sayısıyla ağırlıklı, tepe örneklenen en büyük değerdir; sürekli gerçek tepe garantisi değildir. HTML kaynak örnekleri ilk/son hedef istek tamamlanma aralığına süzülür; bu WBS-1 betiğiyle aynıdır. Tarayıcıda ölçüm başlangıcı ile son navigasyon tamamlanması arası kullanılır: toplu zaman aşımı halinde bütün sonuçlar aynı anda gelebilir ve ilk/son sonuç aralığı gerçek yükü dışarıda bırakabilir. Login/context hazırlığı iki katmanda da dışarıda tutulur. Generator kaynakları ayrıca kaydedilir, backend tüketimine eklenmez; aynı hostta yarattığı rekabet sınırlılıktır.

İstek/sn orijinal yöntemdeki gibi tamamlanan hedef sayısı / nominal 15 sn'dir. Pencere sonunda tamamlanan yavaş istekler graceful-stop kapsamında kalabilir; özellikle timeout durumlarında gerçek duvar saati throughput'uyla aynı değildir.

## İstatistik ve kabul yöntemi

Ortalama koşu ortalamalarının ortalaması; medyan ve p95 beş koşunun ilgili istatistiğinin medyanıdır. Hata oranı istek sayısıyla ağırlıklıdır. Değişim `(yeni/eski - 1) × 100` olarak hesaplanır; eski sıfırsa oran tanımsızdır, sıfıra bölünmez.

Mann–Whitney U her senaryo/yük/katmanda yalnız beş yeni ve beş eski koşunun p95 değeriyle hesaplanır (n=5+5). Hatasız ve sansürsüz gecikme serileri için tam permütasyon iki yönlü p ve planlanan 16 karşılaştırma ailesi üzerinde Holm düzeltmesi verilir. Zaman aşımı/işlevsel hata olan tarayıcı serisinde deneme süresi gösterilir; gerçek veri-hazır p95 ve hızlanma yüzdesi çıkarılmaz, U testi yapılmaz. Başarılı navigasyon sayısı ve başarılı throughput ayrıca verilir. Binlerce isteği bağımsız gözlem sayan sahte örnek büyütme yapılmaz. Aynı host, ısınmış cache, ardışık ölçümler ve sabit eski-sonra-yeni sıra bağımsızlık/değiştirilebilirlik varsayımlarını sınırlar. Küçük n düşük güç verir; anlamlı olmayan p eşdeğerlik kanıtı değildir. Sıralama/arka plan yükü etkisini ayrıştırmak için başka günlerde AB/BA tekrarları gerekir.

K8, K9 ve K10 ayrı hesaplanır. K10'da uygulama ve DB'nin CPU ortalama/tepe ve RAM ortalama/tepe koşullarının hepsi denetlenir; bir boyuttaki artış başka boyuttaki azalışla gizlenmez. Tamamlanmamış beşli seriler geçer/kalır diye sonuçlandırılmaz.

## Çalıştırma, sorunlar ve kanıt

[Yeniden üretim rehberi](../ortam/testler/wbs6/README.md), [ham/özet tablolar](../ortam/testler/wbs6/evidence/TABLES.md), [sayısal karşılaştırma](../ortam/testler/wbs6/evidence/comparison.json).

İlk kurulumda CLI'nin `public/admin` yerine kök `admin` yolunda olduğu ve kopya dataroot'un www-data için yazılabilir olması gerektiği görüldü; yalnız kopya düzeltildi. Yeni FILE seed gerçek ClamAV olmadan uygulamayı başlatmadı. Ayrı imza kopyalı gerçek ClamAV ile seed tamamlandı; ölçüm runtime'ında yeniden seed kapatıldı, ClamAV konteyneri ölçümden çıkarıldı. İlk yeni HTML pilotu bu yeniden seed nedeniyle bağlantı reddi aldı. Sonraki pilotta Moodle katalog/ders seçicileri gizli DOM düğümlerini eşledi; görünür veri seçicileriyle düzeltildi. Yeni ödev başlığındaki HTML entity farkı test betiğinde düzeltildi. Bunlar hazırlık/pilot hatalarıdır; başarılı ölçüm gibi yazılmadı ve hata kayıtları saklandı.

## Tekrarların geçerliliği ve zaman ayrımı

Moodle not raporundaki `Actions` menü metninin nota katılması ve yeni ders detayındaki iki SENG101 alanının Playwright strict-mode hatası üretmesi, ölçüm aracının hatalarıdır. Etkilenen koşular [ayrı arşivde](../ortam/testler/wbs6/evidence/failures/README.md) tutuldu; seçiciler düzeltildi ve etkilenen iki yükün beşer ölçümü yeniden alındı. Nihai tablolara katılmazlar. Ürün zaman aşımı sonuçları ise atılmadı. Aracın dönüş kodu 0 olması hedef navigasyonların hatasız olduğu anlamına gelmez.

02.12.2026 tarihindeki otomatik onay incelemesi kullanım sınırı nedeniyle kalan koşular başlatılamadı. Kullanıcının devam talimatıyla 03.12.2026'da düzeltme pilotu ve kalan yeni sistem tarayıcı serileri sürdürüldü. HTML çiftleri 02.12 tarihinde, eski tarayıcı ve yeni katalog serileri 02.12, yeni ders/ödev/not tarayıcı serileri 03.12 tarihinde alındı. Her koşunun UTC zamanları ham kayıtlardadır; Türkiye saati UTC+3'tür. Bu kesinti ve sabit eski-sonra-yeni sıra, özellikle tarayıcı katmanında gün/host yükü etkisini sistem etkisinden ayırmayı engeller.

Her tekrar yeni tarayıcı/context ile başlar; ısınma sunucu tarafını hazırlar, ilk navigasyon istemci cache'i soğuktur. Aynı koşunun sonraki navigasyonları cache kullanabilir. İki sistemde de aynı model uygulanır. Tarayıcı üreticisi aynı hostta ve 2 CPU kotasındadır; 50 context açılması istemci kaynak rekabeti yaratabilir. Ölçülen zamanlar bu sınırlarla birlikte değerlendirilir; uygulama/DB profiling'i veya ayrı yük üretici hostu olmadan gecikme tek bir bileşene atfedilmez.

## Mimari yorum sınırı

Kestrel/ASP.NET Core, modüler servis sınırları, CRS sorgu cache'i, ASG projeksiyonları, Moodle PHP/Apache yaşam döngüsü ve oturum modelleri olası açıklama kaynaklarıdır. Profiling/izleme ile ayrıştırılmadıkça bir farkın ne kadarını hangi kararın oluşturduğu kanıtlanmış sayılmaz. Özellikle Blazor HTML kabuğu ile Moodle'ın dolu yanıtını tek başına karşılaştırmak ürünün aynı oranda hızlandığı anlamına gelmez. Örnek veri küçüktür; grup teslimi, çoklu deneme, büyük dosya aktarımı ve yazma yükü bu dört okuma senaryosunun dışında kalır. Moodle not raporu ders/kategori toplamları ve daha geniş eklenti çerçevesi içerir; yeni GRD çekirdeği bu toplamları hesaplamaz. Aynı beş ödev puanının bulunması, raporların aynı iş yükünü veya tüm Moodle kapsamını taşıdığı anlamına gelmez. Katalogda da eski kategori ağacı ile yeni doğrudan ders listesi farklı sunum/iş yükleridir.

### Mimari kararlarla izlenebilir ilişki

| Karar / gerçek uygulama | Ölçümde neyi değiştirir? | Bu çalışmanın kanıt sınırı |
| --- | --- | --- |
| [WBS-2 §1.3–2.1: .NET/Blazor, REST, modüler monolit](WBS-2-tasarim.md) | PHP/Apache sayfa yaşam döngüsünden Kestrel ve API tabanlı sunuma geçiş | Ölçümler bütün yığını karşılaştırır; dilin tek başına etkisi ayrıştırılmadı |
| [CrsPageBase.OnAfterRenderAsync](../src/Moodle.Web/Crs/CrsPageBase.cs#L30), [GrdPageBase.OnAfterRenderAsync](../src/Moodle.Web/Grd/GrdPageBase.cs#L36), [MyGrades.LoadAsync](../src/Moodle.Web/Pages/MyGrades.razor#L52) | İlk HTML'den sonra interaktif devre ve veri yükleme gerekir | HTML p95'i içerik-hazır p95'i yerine kullanılamaz; ayrı Chromium kanıtı vardır |
| [AssignmentPage.OnParametersSetAsync](../src/Moodle.Web/Pages/AssignmentPage.razor#L25) ve [AssignmentService.GetAsync](../src/Moodle.Application/Assignments/AssignmentService.cs#L61) | Ödev verisi SSR aşamasında gelir | Ödev HTML'si CRS/GRD kabuğuyla aynı iş yükü değildir |
| [CrsQueryCache.ReadAsync](../src/Moodle.Infrastructure/Courses/CrsQueryCache.cs#L18) | Yerel, revizyon damgalı sorgu verisi cache'i; yetki kararı cache'lenmez | Cache kodda vardır; hit/miss/SQL süresi ölçülmedi, hız farkının nedeni olduğu kanıtlanmadı |
| Daha dar GRD/katalog işlev kapsamı | Eski not raporundaki toplamlar/eklenti çerçevesi ve kategori görünümü aynı kapsamda değildir | Aynı hedef/puan kontrolleri tam işlev veya hesaplama yükü eşitliği sağlamaz |

## Nihai sonuç

### HTML: WBS-1 protokolüne göre K8/K9

| Hedef | VU | Eski p95 ms | Yeni p95 ms | Değişim % | Yeni hata % | K8 |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| Katalog | 5 | 201.29 | 3.72 | -98.15 | 0.00 | Geçti |
| Katalog | 50 | 3894.40 | 10.22 | -99.74 | 0.00 | Geçti |
| SENG101 | 5 | 199.87 | 5.60 | -97.20 | 0.00 | Geçti |
| SENG101 | 50 | 3286.82 | 10.44 | -99.68 | 0.00 | Geçti |
| Ödev 1 | 5 | 211.84 | 18.09 | -91.46 | 0.00 | Geçti |
| Ödev 1 | 50 | 3207.08 | 61.68 | -98.08 | 0.00 | Geçti |
| Not raporu | 5 | 182.43 | 3.54 | -98.06 | 0.00 | Geçti |
| Not raporu | 50 | 2791.40 | 9.58 | -99.66 | 0.00 | Geçti |

Eski 6.826 ve yeni 16.500 hedef HTML isteğinin tamamı doğrulama kontrollerini geçti; sekiz eşleşmede K8 ve K9 sağlandı. Ortalama, medyan, istek sayısı/throughput ve bunların yüzdesel değişimleri [tam tablolarda](../ortam/testler/wbs6/evidence/TABLES.md); beş tekrar ayrı ayrı [comparison.json](../ortam/testler/wbs6/evidence/comparison.json) içinde bulunur. Tarihsel WBS-1 50 VU p95 başlangıcı (katalog/ders/ödev/not: 1.249,16 / 1.523,29 / 1.615,23 / 1.469,89 ms) korunur; yeni eşit-kotalı eski ölçümleri bu tabloyla aynı kabul edilmez. Mutlak farkın nedenini tek başına kota veya dil değişimi olarak açıklamak ölçülmemiş bir çıkarım olur.

### Tarayıcı: gerçek içerik hazır olma

| Hedef | VU | Eski p95 ms | Yeni p95 ms | p95 değişim % | Eski / yeni hata % |
| --- | ---: | ---: | ---: | ---: | ---: |
| Katalog | 5 | 3160.04 | 1099.63 | -65.20 | 0.00 / 0.00 |
| Katalog | 50 | Sansürlü | Sansürlü | — | 98.01 / 2.49 |
| SENG101 | 5 | 3695.89 | 586.61 | -84.13 | 0.00 / 0.00 |
| SENG101 | 50 | Sansürlü | 8666.38 | — | 100.00 / 0.00 |
| Ödev 1 | 5 | 3783.00 | 378.07 | -90.01 | 0.00 / 0.00 |
| Ödev 1 | 50 | Sansürlü | 4418.29 | — | 100.00 / 0.00 |
| Not raporu | 5 | 3402.19 | 691.61 | -79.67 | 0.00 / 0.00 |
| Not raporu | 50 | Sansürlü | 9976.10 | — | 100.00 / 0.00 |

Eski tarayıcı: 1.507 deneme, 511 başarı, 996 hata (%66,09). Yeni: 3.972 deneme, 3.961 başarı, 11 hata (%0,28). Yeni hataların tamamı katalog 50 VU serisindeki 441 denemenin 11'idir (%2,49); dolayısıyla toplam oran %1 altında olsa da **bu senaryoda K9 geçmedi**. Eski 50 VU kataloğu 251 denemede yalnız beş başarı verdi; diğer üç 50 VU hedefinde 250'şer denemede başarı yoktur. Hatalar eski tarafta 995 navigasyon + 1 görünürlük, yeni tarafta 11 görünürlük zaman aşımıdır. Geçersiz strict-mode/menü seçici koşuları bu sayılara dahil değildir.

Beş kullanıcıda dört gecikme karşılaştırması hatasızdır ve yeni p95 eskiden düşüktür. Elli kullanıcıda yeni ders 8.666,38, ödev 4.418,29, not raporu 9.976,10 ms p95 ile 1.000 ms ek eşiğini geçemez; eski taraf sansürlü olduğu için hızlanma yüzdesi hesaplanmaz. Katalogda iki taraf da hatalıdır; gerçek veri-hazır p95/K8 kabulü sonuçlandırılmaz. Hatalı serilerin gözlenen deneme süreleri tam tabloda gösterilir, başarılı veri-hazır p95'i diye sunulmaz. **HTML K8 kabulü, tarayıcıda 50 kullanıcı deneyiminin kabul edildiği anlamına gelmez.**

### K10: kaynak sınırı ve kötüleşen alanlar

HTML katmanında sekiz eşleşmenin beşi tüm kaynak boyutlarında ≤ eski koşulunu sağladı. Üçünde artış var; bu nedenle K10 genel kabulü verilmedi. Browser ek katmanında yalnız not raporu 5 VU tüm boyutlarda koşulu sağladı (1/8). CPU ortalama/tepe boyutları bu ölçümlerde eski değerleri aşmadı; RAM artışları aşağıdadır.

| Katman | Hedef/VU | Bileşen/ölçüt | Eski | Yeni | Artış % |
| --- | --- | --- | ---: | ---: | ---: |
| html | Katalog/5 | app/ram_mean (MiB) | 138.72 | 142.97 | 3.07 |
| html | Katalog/5 | app/ram_peak (MiB) | 140.40 | 149.50 | 6.48 |
| html | Ödev 1/50 | db/ram_mean (MiB) | 105.73 | 126.05 | 19.22 |
| html | Not raporu/5 | app/ram_mean (MiB) | 202.07 | 207.36 | 2.62 |
| html | Not raporu/5 | db/ram_mean (MiB) | 40.44 | 83.39 | 106.21 |
| html | Not raporu/5 | db/ram_peak (MiB) | 55.59 | 130.40 | 134.57 |
| browser | Katalog/5 | db/ram_mean (MiB) | 29.71 | 45.35 | 52.64 |
| browser | Katalog/5 | db/ram_peak (MiB) | 36.46 | 46.21 | 26.74 |
| browser | Katalog/50 | db/ram_mean (MiB) | 47.87 | 93.52 | 95.36 |
| browser | Katalog/50 | db/ram_peak (MiB) | 93.71 | 98.22 | 4.81 |
| browser | SENG101/5 | db/ram_mean (MiB) | 36.47 | 41.20 | 12.98 |
| browser | SENG101/50 | db/ram_mean (MiB) | 64.95 | 126.45 | 94.69 |
| browser | Ödev 1/5 | db/ram_mean (MiB) | 40.06 | 94.69 | 136.38 |
| browser | Ödev 1/5 | db/ram_peak (MiB) | 50.41 | 95.25 | 88.95 |
| browser | Ödev 1/50 | db/ram_mean (MiB) | 75.59 | 97.58 | 29.09 |
| browser | Not raporu/50 | db/ram_mean (MiB) | 69.97 | 86.00 | 22.92 |

Tüm ortalama/tepe CPU ve RAM değerleri ile değişim yüzdeleri tam tablolarda bulunur. Daha az HTML gecikmesi daha düşük her kaynak boyutu anlamına gelmedi. DB RAM artışının cache, sorgu veya runtime bileşenlerinden hangisine ait olduğu profiling yapılmadan kanıtlanmış sayılmaz. Sabit senaryo sırası önceki sayfaların bellek/cache durumunu sonraki ölçümlere taşıyabilir; yeni sistemde görülen artış bir bellek sızıntısı kanıtı değildir.

Yük üreticisi ölçüm örneklerinde browser eski/yeni ortalama CPU %128,84/%127,39, örneklenen tepe %210,56/%216,18; örneklenen RAM tepe 1.668,10/1.417,22 MiB. HTML üreticisinde ortalama CPU %3,84/%2,60 ve tepe %10,44/%8,95. Browser üreticisinin 2 CPU kotası civarında çalışması, aynı host ve tek Chromium sürecinin elli context taşıması önemli sınırlılıktır. Sunucu, istemci ve host rekabeti ayrıştırılmadı; zaman aşımlarının tek nedeni olarak ileri sürülmez. İmaj/kota metaverisi ve ham generator örnekleri korunur.

### İstatistiksel değerlendirme ve doğrulama

Hatasız 12 eşleşmede (8 HTML + 4 browser 5 VU) U_new=0; n_new=n_old=5; tam iki yönlü p=0,0079365, planlanan 16 test ailesinde Holm p=0,126984. α=0,05 düzeyinde düzeltilmiş anlamlılık bulunmadı. Gözlenen p95 düşüşleri raporlanır; istatistiksel üstünlük, eşdeğerlik veya nedensellik kanıtı ileri sürülmez. Dört browser 50 VU çifti hata/sansür nedeniyle U değerlendirmesine alınmadı. K8/K9/K10 mühendislik eşikleri ile hipotez testi farklı kararlardır.

[Ham veri denetimi](../ortam/testler/wbs6/evidence/verification.json): 160/160 ölçüm koşusunun summary/execution/ham hedef sayısı ve hata oranı eşleşti. Python betiklerinin sözdizimi ve U fonksiyonunun ayrık/bağlı iki referans örneği doğrulandı. Son JavaScript dosyaları Node sözdizimi ve k6 `inspect --include-system-env-vars` ile denetlendi; [teslim denetimi](../ortam/testler/wbs6/evidence/delivery-checks.json) kaydedildi. İlk `inspect` çağrısında ortam değişkenleri aktarılmadığından hazırlık hatası alındı; açık bayrakla düzeltildi, bu yük testi değildir. Bu, 160 koşunun ürün açısından başarılı olduğu anlamına gelmez. Üretim kodu değişmediğinden bu görevde .NET birim/entegrasyon regresyonu veya WBS-5 karşılaştırmalı testleri çalıştırılmadı; onların geçmiş sonuçları bu ölçümlere eklenmedi.

### Kapanış ve ek doğrulama

| Kriter | Orijinal HTML protokolü | Ayrı browser göstergesi |
| --- | --- | --- |
| K8 | 8/8 eşleşme geçti | 5 VU 4/4 göreli koşul geçti; 50 VU üç hedef mutlak 1 sn eşiğini geçmedi, katalog sansürlü |
| K9 | 8/8 geçti, %0 hata | Yeni katalog 50 VU %2,49 ile geçmedi; diğer yeni senaryolar %0 |
| K10 | 5/8 geçti; genel kabul yok | 1/8 geçti; yedi eşleşmede DB RAM artışı |

Performans **ölçüm teslimi tamamlandı**, sistemin bütün performans kabulü tamamlanmadı. Açık doğrulama: ayrı yük üretici hostu/kapasite kalibrasyonu, farklı günlerde sırası değiştirilmiş AB/BA tekrarları, daha uzun kararlı yük ve temsil gücü yüksek veri seti; daralan işlev kapsamının etkisi ve gerekirse profiling ile neden ayrıştırması. Bunlar üretim optimizasyonu yapılmadan raporlanan sınırlılıklardır. Bu tur WBS-4/5/7, arayüz, ekip dosyaları veya üretim koduna geçmez. Commit/push/PR/merge yapılmadı.

Paylaşılan k6 özetlerinden otomatik `setup_data` oturum alanı çıkarıldı; performans metrikleri değişmedi. Önce/sonra metrik SHA-256 değerleri [redaksiyon denetiminde](../ortam/testler/wbs6/evidence/redaction-audit.json) bulunur. Özgün oturumlu özetler yalnız Git dışında özel çalışma dizininde korunur.

## Güncel main ile uyum ve tekrar ölçüm kararı — 05.12.2026

Ortak rapor: [WBS-6 §2](WBS-6-kalite-olcumu.md#2-performans-k8-k9-k10-aslı-ceren). İncelenen güncel uygulama `10d1b1994bf9e39a8ff3ce59ac5036d062e3afee`. Dalın main ile birleşmesi ölçülen uygulamayı değiştirmez: 160 koşunun tabanı hâlâ `9b99f11a91f2d48601e374cb73ac44d7f6a6e108`.

| Değişiklik | Dört senaryoya etkisi | Gereken doğrulama |
| --- | --- | --- |
| PLAN, DI, menü | Dört hedef PLAN uçlarını çağırmaz. Yeni servis kayıtları ve ortak menü render/süreç belleğini etkileyebilir | Dört hedefte işaret/oturum smoke; yeni imajda K10 yeniden ölçümü |
| CRS EnrolledBy/EnrolledAt | Katalog/ders ve kayda bağlı erişimin şeması/JSON yükü değişir; nullable alanlar geçmiş fixture sayısını değiştirmemeli | Yeni migration ayrı DB kopyasında; kullanıcı/rol/kayıt/sayı ve yanıt doğrulaması |
| GRD etkin öğrenci filtresi | Ölçülen kişisel not yolu öğretmen gradebook yolundan farklıdır; doğrudan filtre çağrısı değişmedi. Ortak CRS/DI etkisi ve puansız ödev kalemi farkı korunur | Aynı beş puan ve kişisel erişim doğrulaması; not sayfası için HTML ve içerik-hazır tekrar |
| Moodle parola doğrulayıcı | Giriş/setup ölçüm dışı; Identity biçimindeki fixture eski crypt doğrulamasına girmez. İçe aktarılmış eski hash ilk girişte yeniden yazılır | Oturumlar yük öncesinde doğrulanmalı; ilk giriş/rehash yük penceresine karıştırılmamalı |
| FILE silme advisory kilidi | Dört senaryo okuma; silme/replace/cleanup yükü yok. Bu ölçümler kilit yarışının performansını temsil etmez | Cleanup kapalı ve seed donmuş olmalı; dosya/kayıt fixture kontrolü. Kilit stres testi bu dört hedefe eklenmez |

**Tekrar kararı:** Tarihsel veri yeniden toplanmadı ve üzerine yazılmadı. Docker çalışır durumda; 8 CPU ve 8.222.576.640 bayt RAM görüldü (tarihsel 8.222.568.448 bayt); eski yeni-sistem konteyneri 4 CPU/2 GiB kotasında fakat hâlâ eski imajdadır. Durdurulmuş konteyneri başlatmak güncel main'i doğrulamaz. Çalıştırıcı `wbs6-*` adlarını, tek evidence dizinini ve eski imajı sabit kullanıyor; mevcut çıktıları bulunca atlıyor. Aynı komutu tekrar çalıştırıp güncel ölçüm denemez.

Bu teslimde eşdeğer **geçerli karşılaştırma** koşulları doğrulanmadı: güncel imajın yeni CRS migration'ıyla ayrı fixture kopyası henüz doğrulanmış değil; önceki 50 VU tarayıcı üreticisi 2 CPU sınırında ve eski taraf sansürlü. Aynı sınırı tekrar kullanmak önceki hatayı yeni sürümün performans değişiminden ayıramaz. Bu yüzden yeni p95/CPU/RAM sonucu üretilmedi ve güncel main kabulü verilmedi. Kotaların bulunması tek başına eşdeğerlik kanıtı değildir.

**Güncel sürüm kabulü için gerekli ayrı kampanya:**

1. `evidence/current-10d1b19-<UTC>/` gibi yeni çıktı alanı ve farklı container/volume/network adları kullan; tarihsel 950 dosyayı değiştirme. İmajı tam commit, digest ve Release yapılandırmasıyla kaydet.
2. DB/dataroot'un yeni izole kopyalarında migration uygula; 15 kullanıcı/3 ders/4 ödev/10 içerikli teslim/5 not ve roller ile içerik işaretlerini doğrula. Eski hash rehash ve seed işlemleri yük öncesinde bitsin. Eski kopyayı aynı fixture koşulunda tut.
3. İki tarafta dört hedefin HTML ve görünür içerik pilotlarını çalıştır. 50 VU üretici kapasitesini ayrı hostta veya kalibrasyonla doğrula. Üretici/DB/app kaynaklarını ayrı kaydet.
4. Güncel main için dört hedef × 5/50 VU × 5 tekrar × HTML/browser alınmalı (80 yeni koşu). RAM/sıra/gün etkisi nedeniyle aynı kampanyada eşlenmiş 80 eski koşu AB/BA düzeniyle alınmalı. Bu tarihsel 160 koşunun tekrarı değil, güncel sürüm için ayrı karşılaştırmadır; tarihsel veriler referans kalır.
5. Kalibrasyon ya da kotalar değişirse yeni çifti kendi içinde karşılaştır; 02–03.12 sonuçlarıyla doğrudan yüzde hızlanma üretme. Ürün timeout'larını sakla; yalnız ölçüm aracı hataları gerekçesiyle arşivlenir.

Bu açık doğrulama nedeniyle teslimin nihai kararı: **tarihsel ölçüm paketi tamam; güncel sürüm performans kabulü bekliyor.** Aktif YZ eforu ölçülmedi. Bu teslimde yeni yük testi, ürün optimizasyonu veya başka WBS görevi yapılmadı.

### Push öncesi main kontrolü

05.12.2026 son fetch: `8f2502322bfa473f168e70599eefdefa12e7bc20`. `10d1b19` sonrası CRS bölüm okuması `course.content.view` yeteneğine bağlandı; etkin ders kaydı gerektiriyor (site yöneticisi istisna). Dört ölçüm senaryosundaki öğrenciler etkin kayıtlıdır; beklenen erişim aynı kalır, ancak güncel imaj smoke kontrolünde ders/bölüm erişimi de doğrulanmalıdır. Bu kod için yeni yük ölçümü yapılmadı. Tarihsel K8/K9/K10 kararları değiştirilmedi; güncel sürüm kabulü açık kalır.
