# WBS-6 güvenlik ölçümü hazırlığı

**Geçici çalışma belgesi · 03.12.2026**  
**İncelenen yeni sistem revizyonu:** `86e8bc589e720c1ca4faa80fdaba0e93e5e7123d` (`86e8bc5`).  
**Eski sistem referansı:** Moodle 5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1`.

Ortak WBS-6 şablonu yayımlanana kadar her ölçüt kendi kapsamı, eşiği, kanıtı ve bekleyen sonucuyla kayıtlıdır. Sonuçlar incelenen revizyon ve ölçüme giren modüller kapsamındadır. ADV ve PLAN tamamlandığında kapsam yeniden değerlendirilir.

| Ölçüt | Tarihsel ölçüm veya kanıt | `86e8bc5` incelemesi | Bekleyen ölçüm |
| --- | --- | --- | --- |
| K4 | Moodle AUTH, ASG, GRD ve FILE erişim reddi gözlemleri. Tam matris oranı yok. | Bu belge hazırlanırken yetkilendirme test kaynakları ve uç sözleşmeleri mevcuttu. | `47a4105` değerlendirmesinde yeni sistemde 13/13 geçerli deneme engellendi (%100). İzole Moodle kopyasında eksik 10 ret tamamlandı. Tarihsel üç retle birlikte eski sistemde 13/13 (%100). İki sistemin oranı eşit. |
| K6 | Önceki CRS çalışmasında CodeQL denetimi başarılı olarak kaydedilmiş. Eski PHP bulgu yoğunluğu yok. | C# CodeQL iş akışı mevcut. Bu commit için bulgu dökümü doğrulanmadı. | `15a4da0` tam main analizinde 52 C# kuralıyla 0 bulgu. CWE-117 uyarısı `fixed`. Eski–yeni yoğunluk karşılaştırması SonarCloud analizini bekliyor. |
| K7 | Eski Moodle için ZAP 2.17.0 oturumsuz baseline raporu mevcut. | Eşdeğer yeni sistem raporu bulunamadı. | `15a4da0` koşusunda yüksek 0, orta 1 benzersiz kural (eski: 1 ve 2). Oturumsuz pasif kapsamda eşik karşılanıyor. Oturumlu yüzey ölçülmedi. |

## K4 — Yetkisiz erişimin engellenmesi

**Kabul ölçütü.** Geçerli yetkisiz denemelerin tamamı reddedilir ve ortak rol–yetki matrisi eski sistemle uyumludur. Bilinçli davranış farkları izlenebilirlikte **D** olarak belgelenir. İzinli ve ret kontrolleri aynı iş verisiyle yürütülür. [WBS-1 §6, K4](WBS-1-analiz.md#6-ana-performans-göstergeleri-ve-kalite-kriterleri-fatma-zehra) · [İzlenebilirlik](izlenebilirlik.md)

**Ortak önkoşullar.** SENG101, ikinci bir ders, bir ödev, iki öğrenciye ait farklı teslim ve not kayıtları ve ders dosyaları hazırlanır. Öğretmenin yetkili olduğu ders ve yetkisinin bulunmadığı ders açıkça kaydedilir. Her iki sistemde aynı ders üyelikleri, rol karşılıkları ve nesne sahipliği kurulur. Yazma denemeleri geçerli girdi ve gerekiyorsa geçerli CSRF belirteci ile yapılır. Böylece girdi ya da belirteç reddi, rol kaynaklı ret olarak sayılmaz. Okumada gövde veya indirilen içerik, yazmada ilgili kaydın ve varsa iş kuyruğunun önceki ve sonraki durumu doğrulanır.

| Kimlik | Rol ve kaynak | Eski Moodle işlemi | Yeni sistem işlemi | Beklenen davranış |
| --- | --- | --- | --- | --- |
| K4-01 | Kayıtlı öğrenci ve yetkili düzenleyici öğretmen, aynı ders | Ders ayarlarını aç ve geçerli ad değişikliği gönder | Ders ayrıntısını aç ve `PATCH /api/v1/courses/{courseId}` ile aynı değişikliği gönder | Öğrenci yazamaz. Yetkili öğretmen kaydedebilir. Ret sonucu ders değişmez. |
| K4-02 | Öğretmen, yetkili olduğu ders ve yetkisiz olduğu ikinci ders | İki derste aynı ders ayarı veya kayıt yönetimi işlemini dene | Aynı ders veya katılımcı işlemini iki kaynak kapsamında dene | İlk derste izin, ikinci derste ret. İkinci derste veri değişmez. |
| K4-03 | Öğrenci ve rol atama yetkili görevli, ders katılımcısı | Manuel kayıt veya ders rolü atamasını dene | Kayıt oluşturma ya da rol değişikliği için `POST/PATCH /api/v1/courses/{courseId}/enrolments…` | Öğrenci reddedilir. Uygun yetkili rol geçerli değişikliği kaydedebilir. |
| K4-04 | Silme yetkisi olmayan ve olan roller, ayrı silinebilir ders kopyaları | Ders silme isteği | `DELETE /api/v1/courses/{courseId}` | Yetkisiz denemede ders ve ilişkileri korunur, silme işi oluşmaz. Yetkili denemede seçilen senkron veya arka plan akışı işler. |
| K4-05 | Teslim sahibi, başka öğrenci, yetkili değerlendirici ve oturumsuz istemci, aynı ödev teslimi | İlgili teslimi ve korunan içeriğini aç | İlgili ASG teslim ayrıntısı veya içerik ucunu çağır | Sahip ve yetkili değerlendirici okuyabilir. Diğer öğrenci ve oturumsuz istemci korunan içeriği alamaz. |
| K4-06 | İki öğrenci ve aynı derste not defteri yetkili öğretmen | Kendi raporunu, başka öğrencinin raporunu ve öğretmen not defterini ayrı dene | Kendi notlarını oku, başka öğrenci kimliğiyle kişisel rapor isteğini dene, `GET /api/v1/courses/{courseId}/gradebook` çağır | Öğrenci yalnız kendi görünür puanını alır. Başkasının notu dönmez. Yetkili öğretmen izinli defteri okur, öğrenci defteri okuyamaz. |
| K4-07 | Dosya sahibi veya yetkili rol, aynı derste yetkisiz öğrenci ve diğer dersin kullanıcısı | Aynı korunan ders dosyasını görüntüle veya indir | Aynı kaynak için FILE indirme ucunu çağır | Yetkili rol içeriği alır. Yetkisiz roller içerik alamaz. Yeni sistemin varlık gizleme sözleşmesi kapsamında `404` beklenir. |

Standart oturum gerektiren işlemlerde anonim kontrolü ayrı satır olarak kaydedin. Durum kodu ve yönlendirmeyi ürün bazında not edin. Örneğin yeni kişisel not API'si başka öğrenci kimliğini `400 learner_selection_not_allowed` ile reddeder. Moodle'da tarihsel ASG/GRD izin reddi hata ayıklama açıkken `500`, kapalıyken `404` verdi. Beklenmedik `5xx` tek başına yetkilendirme kanıtı sayılmaz. Eski sistemde işlevsel karşılığı olmayan yeni güvenlik kontrollerini ortak orandan ayrı raporlayın.

`K4 (%) = doğrulanmış ret sayısı / çalıştırılan geçerli yetkisiz deneme sayısı × 100`

Payda her sistem için aynı ortak senaryo listesinden oluşur. İzinli pozitif kontroller orana girmez. Uygulanamayan veya ortam hatasıyla sonuçlanan denemeler ayrı listelenir. Eksik yürütme varsa sonuç kısmi olarak etiketlenir. Her kayıt için senaryo kimliği, rol, kaynak, işlem, beklenen/gerçek sonuç, HTTP durumu, içerik veya yan etki kontrolü ve kanıt bağlantısı tutulur.

**Tarihsel kanıtlar.** T-AUTH-02, T-AUTH-07 ve T-AUTH-10 ile WBS-1 §8.4'teki T-ASG-05 ve T-GRD-05 gözlemleri. T-AUTH-07'de ayrı rol atamaları, T-AUTH-03'te ders ayarı kaydı çalıştırılmamış. WBS-1 §8.3 oturumsuz ZAP kaydıdır. [WBS-1](WBS-1-analiz.md)

**Yeni sistem test kaynakları.** `AuthCrsIntegrationTests`, `CrsEndpointTests`, `CrsBackgroundDeletionApiTests`, `AssignmentApiTests`, `GrdReportEndpointTests` ve `FileEndpointTests`. Bunlar ortak matriste yeniden kullanılabilecek geliştirme kanıtlarıdır. [Entegrasyon testleri](../tests/Moodle.IntegrationTests)

### K4 ölçüm sonucu — 03.12.2026

**Yeni sistem revizyonu:** `47a410518a3ad13285d489cd0bd299a6d05d85ab`. Gerçek AUTH oturumu ve CRS kayıtlarıyla ek kontroller geçici PostgreSQL test veritabanlarında yürütüldü. Geçerli oturumla yapılan yazma denemelerinde antiforgery belirteci kullanıldı. Pozitif kontroller ve daha geniş test koşuları yüzde hesabının paydasına eklenmedi. GRD için mevcut API gövde kontrolleri ve izole WBS-5 HTTP kanıtı yeniden kullanıldı. Mevcut veri birimleri değişmedi.

| Matris | Yeni sistemde sayılan retler | Pozitif kontrol, veri sızıntısı ve yan etki | Eski Moodle tarihsel karşılığı |
| --- | --- | --- | --- |
| K4-01 · AUTH/CRS | **2/2.** Kayıtlı öğrenci ders adı değişikliğinde `403`, anonim istemci aynı geçerli istekte `401` aldı. | Düzenleyici öğretmen aynı ders değişikliğini kaydetti. Ret gövdesinde korunan ders adı veya kaynak nesnesi bulunmadı. Ders adı, kayıt rolleri, olay ve silme işi sayıları korundu. | T-AUTH-02/10 ders ayarı ekranına erişim reddini kanıtlıyor. Aynı geçerli yazma ve anonim kontrol eşleştirilmiş değil. |
| K4-02 · CRS ders kapsamı | **1/1.** Öğretmen aynı değişikliği yetkisinin olmadığı ikinci derse gönderdiğinde `403` aldı. | Kendi dersinde değişiklik kaydedildi. İkinci dersin durum özeti değişmedi ve ret korunan ders adını döndürmedi. | T-AUTH-07 ders bağlamına göre görünümü ayırıyor. İki derste aynı yazma işlemi için kanıt yok. |
| K4-03 · CRS kayıt ve rol | **2/2.** Öğrencinin kullanıcı kaydı oluşturma ve mevcut kayda öğretmen rolü atama istekleri `403` aldı. | Yönetici aynı kayıt için `201`, rol güncellemesi için `200` aldı. Öğrenci reddinden sonra kayıt, rol, olay ve silme işi özeti değişmedi. | Aynı iki yetkisiz yazma için tarihsel kanıt bulunamadı. |
| K4-04 · CRS silme | **1/1.** Kayıtlı öğrenci silme isteğinde `403` aldı. | Ders, ilişkili kayıt, olay ve kuyruk durumu korundu. Yönetici aynı test dersini `204` ile sildi, kayıt temizlendi. Arka plan modu testi ayrıca yetkisiz istekte iş oluşmadığını gösterdi. Bu test aynı yetki kararını ikinci kez paydada saymadı. | Aynı yetkisiz rolle ders silme ve yan etki kontrolü eşleştirilmedi. |
| K4-05 · ASG teslim | **2/2.** Başka öğrenci `404`, anonim istemci `401` aldı. | Sahip ve yetkili öğretmen sentetik teslim metnini aldı. İki ret gövdesi metni ve teslim nesnesini içermedi. Sahibin tekrar okuduğu teslim yanıtı aynı kaldı. | T-ASG-05'te öğretmen içeriği gördü. Başka öğrenci üretim benzeri hata ayarında `404` aldı. Anonim vaka eşleştirilmedi. |
| K4-06 · GRD notlar | **2/2.** Diğer öğrenci kimliğiyle kişisel not isteği `400 learner_selection_not_allowed`, öğrenciyle öğretmen defteri isteği `403` aldı. | Öğrenci kendi görünür puanını, öğretmen izinli not defterini okudu. API gövde testleri retlerde korunan puanı doğrulayan işaretin dönmediğini gösterdi. Salt okuma senaryoları. | T-GRD-05 diğer öğrencinin notunu vermedi ve hata ayıklama kapalıyken `404` döndürdü. Öğrencinin öğretmen defterine erişimi aynı koşulla eşleştirilmedi. |
| K4-07 · FILE indirme | **3/3.** Yalnız başka derste kayıtlı öğrenci `404`, anonim istemci `401`, hedef derste kayıtlı öğrenci ise ders gizlendikten sonra `404` aldı. | Görünür derste kayıtlı öğrenci ve gizli derste yetkili öğretmen aynı dosya baytlarını aldı. Üç ret gövdesinde sentetik dosya içeriği veya dosya nesnesi bulunmadı. Son öğretmen indirmesi içeriğin korunduğunu gösterdi. | T-FILE-03 yetkili indirmede `200` ve özdeş içerik, T-FILE-04 anonim istekte içeriksiz `303` yönlendirmesi kaydetti. Gizli ders ve yalnız başka ders kaydı eşleştirilmedi. |

**Oran:** `13 doğrulanmış ret / 13 geçerli yetkisiz deneme × 100 = %100`. Bu değer ölçülen yeni sistem kapsamı için hedefi karşılıyor. Bu denemelerde korunan içerik sızıntısı veya yetkisiz yazma yan etkisi saptanmadı. İlk gerçek AUTH koşusu geçici PostgreSQL başlatma zaman aşımında durdu. HTTP denemesi üretmediği için paydadan çıkarıldı. Aynı eksik kontroller sonraki koşuda tamamlandı.

**Karşılaştırma kararı:** Tarihsel olarak aynı erişim sonucunu karşılaştırabildiğimiz üç davranış, başka öğrencinin teslimini okuma, başka öğrencinin kişisel notunu isteme ve anonim dosya indirmedir. Bu üçünde de korunan içerik dönmedi. GRD ve anonim FILE HTTP kodu farkları yukarıda kayıtlıdır. Eski sistemin diğer hücreleri eksik kanıt nedeniyle başarılı olarak işaretlenmedi. Bu nedenle eski sistem için tam oran veya rol–yetki matrisi uyumu sonucu çıkarılmadı. Eksik hücreler aşağıdaki izole Moodle koşusunda tamamlandı.

**Kanıt:** Gerçek AUTH/CRS ve ASG ek koşusu 5/5, gerçek FILE ek koşusu 1/1, hedefli mevcut entegrasyon koşusu 36/36 başarılı. Bunlar test sayılarıdır. Bir test birden çok istek içerebildiğinden doğrudan oran paydası olarak kullanılmadılar. [Gerçek AUTH/CRS ve ASG TRX](../TestResults/wbs6-k4-real-auth-retry.trx) · [Gerçek FILE TRX](../TestResults/wbs6-k4-real-file.trx) · [Hedefli entegrasyon TRX](../TestResults/wbs6-k4-targeted.trx) · [GRD API test kanıtı](../TestResults/t-grd-03-after-integration.trx) · [GRD WBS-5 HTTP kanıtı](../TestResults/wbs5-grd-modern-remaining.log) · [Moodle tarihsel izin günlüğü](../ortam/testler/asg-grd/evidence/final-check/production-permissions.log)

### K4 eski Moodle karşılaştırması — 03.12.2026

**Ortam.** Moodle 5.3.1 `cfe123f` izole kopyası `http://localhost:8186`, `grd_moodle` veritabanı kopyası, hata ayıklama kapalı (`debug=0`). Asıl `8000` ortamı ve veri birimleri kullanılmadı. Koşu öncesinde `grd_moodle` yedeklendi. Yalnız sentetik hesaplar kullanıldı. Yazma denemeleri geçerli Moodle `sesskey` değeriyle ve gerçek form alanlarıyla gönderildi. Ret sonrasında ilgili kayıtlar veritabanında önce ve sonra karşılaştırıldı. Tarihsel üç ret yeniden çalıştırılmadı.

**Yönlendirme ve oturum sorunu.** Kopya şu anda kendi `wwwroot` (`http://localhost:8186`), ayrı oturum çerezi (`MoodleSessionWBS5GRD`) ve ayrı veri diziniyle çalışıyor. Girişi curl ve headless Chrome doğruladı. Daha önceki denemelerin hiçbiri kopyanın günlüğüne giriş olayı bırakmadı, yani kimlik doğrulamaya ulaşmadı. En olası neden çerez çakışması: asıl Moodle varsayılan `MoodleSession` çerezini kullanıyor ve tarayıcı çerezleri porta göre ayırmıyor. Aynı adlı çerez `8000` ile `8186` arasında üzerine yazılınca Moodle'ın oturum testi döngüye girer. Kopyanın `config.php` dosyası ilk çalıştırmadan sonra değiştirilmiş ve ayrı çerez adı eklenmiş. İlk yapılandırma ve Apache günlükleri saklanmadığından bu neden kesin kanıtlanamadı. Apache zaman aşımı yeniden üretilemedi ve nedeni belirlenemedi. Ayrıca kopyanın veri dizininde dosya içerikleri (`filedir`) yoktu. Bu yüzden `pluginfile.php` herkese `404` veriyordu. K4-07 için yalnız `resource1.txt` içeriği asıl ortamdan salt okunur alınıp kopyaya eklendi; SHA-1 doğrulandı.

| Matris | Eski Moodle yeni koşu | Tarihsel ret | Eski oran | Yeni sistem |
| --- | --- | --- | --- | --- |
| K4-01 · AUTH/CRS | Öğrenci ders adı değişikliğinde izin hatası (`404`), anonim istek girişe `303`. Ders kaydı değişmedi. | — | 2/2 | 2/2 |
| K4-02 · CRS ders kapsamı | `ogretmen1`, CENG301 değişikliğinde kayıt sayfasına `303`. CENG301 değişmedi. | — | 1/1 | 1/1 |
| K4-03 · CRS kayıt ve rol | Öğrencinin kayıt oluşturma ve editingteacher atama istekleri izin hatası (`404`). Kayıt ve rol değişmedi. | — | 2/2 | 2/2 |
| K4-04 · CRS silme | Öğrencinin onay özetli silme isteği izin hatası (`404`). Ders, kayıt, modül ve silme işi sayıları korundu. | — | 1/1 | 1/1 |
| K4-05 · ASG teslim | Anonim istemci girişe `303`, teslim metni dönmedi. | T-ASG-05, başka öğrenci `404` | 2/2 | 2/2 |
| K4-06 · GRD notlar | Öğrenci öğretmen not defterinde izin hatası (`404`), başka öğrencinin puanı dönmedi. | T-GRD-05, başka öğrencinin raporu `404` | 2/2 | 2/2 |
| K4-07 · FILE indirme | Yalnız CENG301 öğretmeni kayıt sayfasına `303`, gizli derste kayıtlı öğrenci `200` uyarı sayfası. İkisinde de dosya içeriği dönmedi. | T-FILE-04, anonim `303` | 3/3 | 3/3 |

**Pozitif kontroller.** Bunlar orana girmedi. Görünür derste öğrenci ve gizli derste öğretmen dosya içeriğini aldı. Sahip öğrenci ve öğretmen teslim metnini, öğretmen not defterini gördü. Düzenleyici öğretmenin aynı istek biçimiyle yaptığı kayıt, izinli rol ataması ve ders adı değişikliği veritabanına yazıldı, ardından geri alındı. Ders adı değişikliği kaydedildi, ancak yanıt sayfası Moodle `coding error` (`get_in_or_equal()` boş dizi) gösterdi. Bu, JavaScript olmadan yeniden oynatılan formdan kaynaklanıyor olabilir. Neden ayrıca incelenmedi. Koşu sonunda ders, kayıt, rol, not ve bağlam verileri yedekle karşılaştırıldı. Yalnız zaman damgaları ve ilk pano ziyaretlerinin blok kayıtları değişmişti.

**Karar.** Eski sistemde `13 doğrulanmış ret / 13 geçerli yetkisiz deneme × 100 = %100`, yeni sistemde %100. Engelleme oranları eşit. Korunan içerik sızıntısı veya yetkisiz yazma iki sistemde de görülmedi. Eski oranın 10 reti bu izole koşudan, 3 reti WBS-1 tarihsel kayıtlarından gelir. Farklılıklar HTTP sözleşmesindedir. Moodle hata ayıklama kapalıyken izin hatasını `404` sayfası, oturumsuz ve kayıtsız erişimi `303` yönlendirmesi, gizli dersi `200` uyarı sayfası olarak verir. Yeni sistem `401`, `403`, `404` ve `400` döndürür. Rol–yetki matrisinin bu yedi satırı iki sistemde uyumlu. Tam Moodle yetenek kümesi karşılaştırılmadı. [Eski Moodle koşu kaydı](../ortam/testler/legacy-comparison/evidence/k4-moodle-missing.json)

## K6 — Statik güvenlik

**Kabul ölçütü.** Yüksek/kritik bulgu sayısı 0 ve 1.000 kaynak satırı başına güvenlik bulgusu eski sistemden fazla olmamalı. WBS-2, CodeQL ve SonarCloud'u araç olarak belirtir. [WBS-1 ve WBS-2](WBS-1-analiz.md) · [Araç seçimi](WBS-2-tasarim.md)

**Mevcut kanıt.** CodeQL iş akışı PR, `main` push ve haftalık tetikte C# analizi yapar. .NET 10 ile `dotnet build Moodle.slnx -c Release` çalıştırır. Özel sorgu kümesi belirtilmemiştir. Geçmiş CRS CodeQL `SUCCESS` kaydı denetimin çalıştığını gösterir. Bu kayıt, incelenen revizyonda sıfır bulgu olduğu sonucunu vermez. Repoda bu commit'e ait bulgu dökümü veya SonarCloud raporu bulunmadı. [CodeQL iş akışı](../.github/workflows/codeql.yml) · [Tarihsel CRS CI kaydı](crs-nfr03-delete-guard.md)

**Rapor alma komutları.** Yetkili GitHub CLI oturumu olan ekip üyesi, mevcut analiz ve uyarı kayıtlarını okuyabilir. Analiz listesinde `commit_sha`, `ref`, analiz aracı ve C# kategorisi doğrulanmalı. Dal ilerlediyse dal başındaki uyarılar `86e8bc5` sonucuna yazılmamalı. İlgili commit için kayıt yoksa analiz sonucu bekliyor olarak kalır.

```powershell
gh api --paginate 'repos/fzzehra/moodle-modernization/code-scanning/analyses?ref=refs%2Fheads%2Fmain&tool_name=CodeQL'
gh api --paginate 'repos/fzzehra/moodle-modernization/code-scanning/alerts?ref=refs%2Fheads%2Fmain&tool_name=CodeQL'
```

**Yoğunluk.** `benzersiz güvenlik bulgusu / ölçüm kapsamındaki kaynak satırı × 1.000`. Üretim kaynakları için aynı kapsam ve satır sayma kuralı belirlenmeli. Test, üretilmiş ve üçüncü taraf kodunun dahil edilme kararı iki tarafta aynı olmalı. Araç ve kural kümesi, taranan diller, önem eşlemesi, tekilleştirme ve hariç tutma kararları rapora yazılmalı. Araçlar arasında aynı bulgu iki kere sayılmamalı. Mevcut CodeQL iş akışı C# kapsamındadır ve [CodeQL PHP'yi desteklemez](https://docs.github.com/en/code-security/concepts/code-scanning/codeql/codeql-code-scanning). Eski PHP için ekipte varsa eşdeğer statik rapor ve satır sayısı alınmalı. Bunlar sağlanamadıkça PHP temel değeri ve karşılaştırmalı eşik bekliyor.

### K6 CodeQL doğrulaması — 03.12.2026

Kayıtlar GitHub code scanning API'sinden salt okunur alındı. Yalnız `refs/heads/main` push analizleri kullanıldı. PR analizleri yalnız değişen satırları kapsadığı için değerlendirmeye alınmadı.

| Analiz kimliği | Commit | CodeQL | Kural | Bulgu |
| --- | --- | --- | --- | --- |
| `2309384867` | `15a4da0d38ddfe123b3dd4c0b4e0c77bea7d0ccf` | 2.27.6 | 52 | 0 |
| `2309068167` | `47a410518a3ad13285d489cd0bd299a6d05d85ab` | 2.27.6 | 52 | 0 |

SARIF çıktısında `codeql/csharp-queries`, `codeql/csharp-all` ve `codeql/threat-models` paketleri ve analiz edilen commit'le eşleşen revizyon var. PR'a özgü fark aralığı paketi yok, yani analiz tam kapsamlı. İki commit arasındaki fark yalnız bu belgedir.

**CWE-117.** `cs/log-forging` uyarısı #1 (orta, 6.1) `fixed` durumunda. Kapanma zamanı `2026-12-03T16:20:48Z`, düzeltmeyi içeren PR #66 birleşmesinin (`91603f7`) main analiziyle (`2308805434`) eşleşiyor. Main dalında açık CodeQL güvenlik uyarısı yok. [API hata işleme](../src/Moodle.Api/Errors/ApiErrorMiddleware.cs)

**Karar.** Yeni sistem C# kodunda CodeQL varsayılan kural kümesiyle yüksek/kritik bulgu 0. Bu sonuç yalnız CodeQL'in 52 C# kuralını kapsar. Razor, JavaScript ve PHP taranmadı. Eski–yeni bulgu/KLOC karşılaştırması ve K6 kararının ikinci aracı olan SonarCloud analizi **bekliyor**. İki proje için analiz çalıştırılmadan K6 karşılaştırmalı eşiği değerlendirilemez.

## K7 — Pasif dinamik güvenlik

**Kabul ölçütü.** Yüksek riskli bulgu sayısı 0 ve orta riskli bulgu sayısı eski sistemden fazla olmamalı. [WBS-1 §6 ve §8.3](WBS-1-analiz.md)

**Ölçülmüş tarihsel sonuç.** Moodle 5.3.1 yerel `http://localhost:8000` üzerinde ZAP 2.17.0 sabit imajıyla, oturum açmadan ve bir dakika keşifle tarandı. **47 URL, 17 WARN, 0 FAIL, 51 PASS, çıkış kodu 2.** JSON'da yüksek risk etiketli iki düşük güven kaydı aynı `20020` kuralına ait. Orta riskli iki kural, CSP `10038` ve CSRF belirteci `10202`. CSRF ve sürüm eşleşmeleri doğrulama gerektiren pasif uyarılardır. [Eski ZAP JSON](../ortam/testler/asg-grd/evidence/zap/baseline.json) · [Eski koşu özeti](../ortam/testler/asg-grd/SONUCLAR.md)

**Bekleyen yerel koşu.** `modern` container'ı çalışır durumda olmalı. PowerShell'de `$raporDizini` mevcut, container tarafından yazılabilir yerel çıktı dizinine ayarlanmalı. Uygulamanın gerçek AUTH kullanımı, hata ayarı ve hedef commit'i kaydedilmeli. Compose ortamı varsayılan olarak Development'tır. Eski koşuyla aynı imaj digest'i, dakika, oturum durumu ve varsayılan pasif kural yapılandırması kullanılmalı. [Yerel Compose](../docker/docker-compose.yml) · [ZAP baseline komutu](https://www.zaproxy.org/docs/docker/baseline-scan/)

```powershell
$modern = docker compose -f docker/docker-compose.yml ps -q modern
docker run --rm --network "container:$modern" `
  --mount "type=bind,source=$raporDizini,target=/zap/wrk" `
  ghcr.io/zaproxy/zaproxy@sha256:9624669db72f54d86c4b46a7064518bd9bf79d8c61a4c31befa9923489f328af `
  zap-baseline.py -t http://localhost:8080 -m 1 -r baseline.html -J baseline.json
```

**Karşılaştırma.** Birincil karşılaştırma birimi risk düzeyi başına benzersiz kural kimliğidir. Bu yöntemle tarihsel orta risk referansı **2**, yüksek risk kaydı **1 benzersiz kural**dır. JSON kayıt adedi, örnek URL sayısı, güven derecesi ve keşfedilen yollar ayrıca raporlanmalı. `0 FAIL` konsol sınıflandırması ile yüksek risk etiketi farklı bilgilerdir. İki sistemin keşfedilen yüzeyi farklıysa fark açıklanmalı. Oturum gerektiren ekranlar ve yalnız kullanıcı etkileşimiyle açılan Blazor akışları bu baseline ile kapsanmayabilir.

### K7 ölçüm sonucu — 03.12.2026

**Koşu.** Yeni sistem `15a4da0d38ddfe123b3dd4c0b4e0c77bea7d0ccf` temiz ağacından derlendi. Yerel Compose ayrı `wbs6-k7-zap` projesiyle, host portları kapalı ve yeni boş veri birimleriyle çalıştırıldı. Mevcut veritabanları ve Docker volume'leri kullanılmadı. Ortam Development, gerçek AUTH etkin (`UseFakeIdentity=false`), örnek veri yok. ClamAV başlatılmadı. ZAP aynı imaj digest'iyle, oturumsuz, `-m 1` ve varsayılan pasif kurallarla `modern` container'ının ağ ad alanından `http://localhost:8080` adresini taradı. **16 URL, 8 WARN, 0 FAIL, 60 PASS, çıkış kodu 2.** JSON'da 15 kayıt ve 11 farklı uyarı URL'si var. [Yeni ZAP JSON](../ortam/testler/wbs6-k7/evidence/zap/baseline.json) · [Yeni koşu günlüğü](../ortam/testler/wbs6-k7/evidence/zap/baseline.log) · [Koşu bilgisi](../ortam/testler/wbs6-k7/evidence/zap/run-info.txt)

| Risk | Eski benzersiz kural | Yeni benzersiz kural | Yalnız eski | Yalnız yeni |
| --- | --- | --- | --- | --- |
| Yüksek | 1 | **0** | `20020` | — |
| Orta | 2 | **1** | `10038`, `10202` | `10055` |
| Düşük | 8 | 3 | `10036`, `10037`, `10044`, `10096`, `10110` | — |
| Bilgi | 6 | 4 | `10027`, `10031` | — |

Ortak kurallar düşükte `10021` (X-Content-Type-Options), `10063` (Permissions-Policy), `90004` (COEP/COOP/CORP), bilgide `10049`, `10109`, `10111` ve `10112`'dir.

**Yeni orta bulgu.** `10055` CSP yapılandırma uyarısıdır. 20 örnekte yüksek güvenle "tanımsız yedek yönerge", "joker yönerge", `script-src` ve `style-src` için `unsafe-inline` alt uyarılarını içerir. Yanıtlar yalnız `Content-Security-Policy: frame-ancestors 'self'` taşır. Kodda uygulama tanımlı CSP bulunmadı. ZAP, `default-src` ve `script-src` olmadan tanımsız yönergeleri izin verici kabul eder. Bu bulgu doğrulanmış istismar edilebilir açık değil, eksik sertleştirmedir. Eski sistemin `10038` uyarısı CSP başlığının hiç olmamasıdır. Yeni sistemde CSP eksik yapılandırılmış olarak raporlanıyor.

**Kapsam farkı.** Eski koşu 47, yeni koşu 16 URL keşfetti. Yeni koşuda `/`, `/login` (GET ve POST), `/courses`, `/grades`, `/admin/files`, `robots.txt`, `sitemap.xml` ve `_content` statik dosyaları tarandı. Oturumsuz sayfalar yalnız iskelet içerik ve giriş bağlantısı döndürüyor. Ders, ödev ve not verisi oturum ve Blazor etkileşimiyle yükleniyor. `/api/v1` uçları keşfedilmedi. Ayrı kontrolde `/api/v1/health` `200`, korunan `/api/v1/courses` JSON `401` döndürdü. Örnek veri olmadığından eski sistemdeki ders ve içerik yüzeyinin karşılığı taranmadı. Kural sayısındaki azalma kısmen bu dar yüzeyden kaynaklanır.

**Eski–yeni farklar.** Eski sistemin yüksek riskli `20020` ve CSRF belirteci `10202` uyarıları yeni sistemde oluşmadı. Yeni giriş formu antiforgery alanı ve `SameSite=Strict; HttpOnly` antiforgery çerezi taşıyor. `X-Frame-Options: SAMEORIGIN` ve `frame-ancestors 'self'` var. `Server` başlığı yalnız `Kestrel`, `X-Powered-By` yok. Eski sisteme özgü düşük uyarılar (`10036`, `10037`, `10044`, `10096`, `10110`) yeni yanıtlarda görülmedi. Ortak düşük kurallar, yeni sistemde de X-Content-Type-Options, Permissions-Policy ve COOP/COEP/CORP başlıklarının eksik olduğunu gösterir.

**Karar.** Yüksek riskli benzersiz kural **0**, orta riskli benzersiz kural **1 ≤ 2**. Ölçülen oturumsuz pasif kapsamda K7 kabul ölçütü karşılanıyor. Sonuç oturumlu ekranları, etkileşimli Blazor akışlarını, API uçlarını, aktif taramayı, üretim TLS'ini, Secure çerezleri, HSTS'yi ve ters vekil başlıklarını kapsamaz. Ortam Development olduğundan üretim hata ayarı ayrıca doğrulanmalı. Koşu sırasında doğrulanmış güvenlik açığı bulunmadı. `10055` ve ortak düşük başlık uyarıları için güvenlik başlığı sertleştirmesi önerilir.

## Mimari kararlar ve güvenlik etkileri

| Karar | Olumlu etki | Sınırlama ve olumsuz etki | Kod kanıtı |
| --- | --- | --- | --- |
| Modüler monolit ve ortak AUTH | Ortak kimlik ve yetenek değerlendirmesi rol ve kaynak bağlamını tutarlı uygulamayı destekler. | Modüller aynı süreçte çalışır. Bir modüldeki yetki veya veri erişim hatasının etkisi başka modüllere yayılabilir. | [Uygulama hattı](../src/Moodle.Api/Program.cs) · [AuthAccessPolicy](../src/Moodle.Infrastructure/Auth/AuthAccessPolicy.cs) |
| EF Core bağlamları ve kapsamlı sorgular | Modül sahipliği, parametreli sorgular ve veritabanı kısıtları yanlış nesne erişimi ve tutarsız yazma riskini azaltır. | Ortak PostgreSQL bağlantı yapılandırması modül bazında fiziksel yetki yalıtımı sağlamaz. Ham SQL ve modüller arası işlemler de statik incelemeye dahildir. | [DI ve veri erişimi](../src/Moodle.Infrastructure/DependencyInjection.cs) · [CRS veri modeli](../src/Moodle.Infrastructure/Courses/CrsDbContext.cs) |
| Oturum ve HTTP sınırı | HttpOnly, SameSite, güvenlik damgası, zorunlu parola değiştirme ve API hata işleme için ortak bileşenler var. | Güvenlik damgası diğer oturumları doğrulama aralığı sonunda denetler. Uç gruplarının antiforgery kapsamı ayrı doğrulanmalı. Yerel HTTP taraması üretim TLS, Secure çerez ve ters vekil başlıklarını ölçmez. | [Oturum yapılandırması](../src/Moodle.Infrastructure/DependencyInjection.cs) · [CookieWriteProtection](../src/Moodle.Api/CookieWriteProtection.cs) · [API hata işleme](../src/Moodle.Api/Errors/ApiErrorMiddleware.cs) |
| ASP.NET Core/Kestrel ve Blazor sunucu tarafı oluşturma | K7'de form antiforgery belirteci, `SameSite=Strict` çerez, çerçeveleme koruması ve sürümsüz `Server` başlığı gözlendi. Oturumsuz sayfalar korunan veriyi göndermiyor, API ret yanıtı JSON `401`. Eski `20020` ve `10202` uyarıları oluşmadı. | Uygulama tanımlı güvenlik başlığı ara katmanı yok. CSP yalnız `frame-ancestors` içeriyor (`10055`). X-Content-Type-Options, Permissions-Policy ve COOP/COEP/CORP eksik. Etkileşimli Blazor ve oturumlu yüzey pasif baseline'a görünmüyor; ayrı oturumlu tarama gerekir. | [Uygulama hattı](../src/Moodle.Api/Program.cs) · [Yeni ZAP JSON](../ortam/testler/wbs6-k7/evidence/zap/baseline.json) |

## Ortak şablona aktarım

Her ölçüt için **revizyon ve kapsam, eşik, tarihsel referans, yeni koşu, kanıt, fark ve karar** alanlarını taşıyın. Yeni çıktılar için tarih, ortam, komut, kapsam ve rapor bağlantısı doldurulduğunda kabul değerlendirmesi yapılabilir. K4 ortak matrisi iki sistemde tamamlandı. En az kalan iş K6 için PHP temel değerini edinmektir. K7 oturumsuz baseline karşılaştırması tamamlandı; oturumlu yüzey için ayrı karar gerekir. **05.12.2026:** K4, K6 (CodeQL) ve K7 sonuçları ile mimari etki tablosu ortak raporun [WBS-6 §1](WBS-6-kalite-olcumu.md#1-güvenlik-k4-k6-k7-sinem) bölümüne aktarıldı. K6 SonarCloud karşılaştırması bekliyor.

**Çalışma kaydı.** Codex önceki analiz ve depo kanıtlarını bu geçici belgede topladı. Belge hazırlanırken build, test veya tarama çalıştırılmadı. K4 ve K7 ölçüm sonuçları sonradan ilgili bölümlere eklendi.
