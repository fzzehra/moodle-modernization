# WBS-6 güvenlik ölçümü hazırlığı

**Geçici çalışma belgesi · 03.12.2026**  
**İncelenen yeni sistem revizyonu:** `86e8bc589e720c1ca4faa80fdaba0e93e5e7123d` (`86e8bc5`).  
**Eski sistem referansı:** Moodle 5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1`.

Ortak WBS-6 şablonu yayımlanana kadar her ölçüt kendi kapsamı, eşiği, kanıtı ve bekleyen sonucuyla kayıtlıdır. Sonuçlar incelenen revizyon ve ölçüme giren modüller kapsamındadır. ADV ve PLAN tamamlandığında kapsam yeniden değerlendirilir.

| Ölçüt | Tarihsel ölçüm veya kanıt | `86e8bc5` incelemesi | Bekleyen ölçüm |
| --- | --- | --- | --- |
| K4 | Moodle AUTH, ASG ve GRD erişim reddi gözlemleri. Toplu K4 oranı yayımlanmamış. | Yetkilendirme test kaynakları ve uç sözleşmeleri mevcut. | Ortak rol–işlem–kaynak matrisinin iki sistemde koşulması ve oranların hesaplanması. |
| K6 | Önceki CRS çalışmasında CodeQL denetimi başarılı olarak kaydedilmiş. Eski PHP bulgu yoğunluğu yok. | C# CodeQL iş akışı mevcut. Bu commit için bulgu dökümü doğrulanmadı. | Commit'e bağlı C# analiz çıktısı ve mümkünse karşılaştırılabilir PHP temel değeri. |
| K7 | Eski Moodle için ZAP 2.17.0 oturumsuz baseline raporu mevcut. | Eşdeğer yeni sistem raporu bulunamadı. | Yeni yerel sistemde aynı imaj ve ayarlarla pasif baseline. |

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

## K6 — Statik güvenlik

**Kabul ölçütü.** Yüksek/kritik bulgu sayısı 0 ve 1.000 kaynak satırı başına güvenlik bulgusu eski sistemden fazla olmamalı. WBS-2, CodeQL ve SonarCloud'u araç olarak belirtir. [WBS-1 ve WBS-2](WBS-1-analiz.md) · [Araç seçimi](WBS-2-tasarim.md)

**Mevcut kanıt.** CodeQL iş akışı PR, `main` push ve haftalık tetikte C# analizi yapar. .NET 10 ile `dotnet build Moodle.slnx -c Release` çalıştırır. Özel sorgu kümesi belirtilmemiştir. Geçmiş CRS CodeQL `SUCCESS` kaydı denetimin çalıştığını gösterir. Bu kayıt, incelenen revizyonda sıfır bulgu olduğu sonucunu vermez. Repoda bu commit'e ait bulgu dökümü veya SonarCloud raporu bulunmadı. [CodeQL iş akışı](../.github/workflows/codeql.yml) · [Tarihsel CRS CI kaydı](crs-nfr03-delete-guard.md)

**Rapor alma komutları.** Yetkili GitHub CLI oturumu olan ekip üyesi, mevcut analiz ve uyarı kayıtlarını okuyabilir. Analiz listesinde `commit_sha`, `ref`, analiz aracı ve C# kategorisi doğrulanmalı. Dal ilerlediyse dal başındaki uyarılar `86e8bc5` sonucuna yazılmamalı. İlgili commit için kayıt yoksa analiz sonucu bekliyor olarak kalır.

```powershell
gh api --paginate 'repos/fzzehra/moodle-modernization/code-scanning/analyses?ref=refs%2Fheads%2Fmain&tool_name=CodeQL'
gh api --paginate 'repos/fzzehra/moodle-modernization/code-scanning/alerts?ref=refs%2Fheads%2Fmain&tool_name=CodeQL'
```

**Yoğunluk.** `benzersiz güvenlik bulgusu / ölçüm kapsamındaki kaynak satırı × 1.000`. Üretim kaynakları için aynı kapsam ve satır sayma kuralı belirlenmeli. Test, üretilmiş ve üçüncü taraf kodunun dahil edilme kararı iki tarafta aynı olmalı. Araç ve kural kümesi, taranan diller, önem eşlemesi, tekilleştirme ve hariç tutma kararları rapora yazılmalı. Araçlar arasında aynı bulgu iki kere sayılmamalı. Mevcut CodeQL iş akışı C# kapsamındadır ve [CodeQL PHP'yi desteklemez](https://docs.github.com/en/code-security/concepts/code-scanning/codeql/codeql-code-scanning). Eski PHP için ekipte varsa eşdeğer statik rapor ve satır sayısı alınmalı. Bunlar sağlanamadıkça PHP temel değeri ve karşılaştırmalı eşik bekliyor.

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

## Mimari kararlar ve güvenlik etkileri

| Karar | Olumlu etki | Sınırlama ve olumsuz etki | Kod kanıtı |
| --- | --- | --- | --- |
| Modüler monolit ve ortak AUTH | Ortak kimlik ve yetenek değerlendirmesi rol ve kaynak bağlamını tutarlı uygulamayı destekler. | Modüller aynı süreçte çalışır. Bir modüldeki yetki veya veri erişim hatasının etkisi başka modüllere yayılabilir. | [Uygulama hattı](../src/Moodle.Api/Program.cs) · [AuthAccessPolicy](../src/Moodle.Infrastructure/Auth/AuthAccessPolicy.cs) |
| EF Core bağlamları ve kapsamlı sorgular | Modül sahipliği, parametreli sorgular ve veritabanı kısıtları yanlış nesne erişimi ve tutarsız yazma riskini azaltır. | Ortak PostgreSQL bağlantı yapılandırması modül bazında fiziksel yetki yalıtımı sağlamaz. Ham SQL ve modüller arası işlemler de statik incelemeye dahildir. | [DI ve veri erişimi](../src/Moodle.Infrastructure/DependencyInjection.cs) · [CRS veri modeli](../src/Moodle.Infrastructure/Courses/CrsDbContext.cs) |
| Oturum ve HTTP sınırı | HttpOnly, SameSite, güvenlik damgası, zorunlu parola değiştirme ve API hata işleme için ortak bileşenler var. | Güvenlik damgası diğer oturumları doğrulama aralığı sonunda denetler. Uç gruplarının antiforgery kapsamı ayrı doğrulanmalı. Yerel HTTP taraması üretim TLS, Secure çerez ve ters vekil başlıklarını ölçmez. | [Oturum yapılandırması](../src/Moodle.Infrastructure/DependencyInjection.cs) · [CookieWriteProtection](../src/Moodle.Api/CookieWriteProtection.cs) · [API hata işleme](../src/Moodle.Api/Errors/ApiErrorMiddleware.cs) |

## Ortak şablona aktarım

Her ölçüt için **revizyon ve kapsam, eşik, tarihsel referans, yeni koşu, kanıt, fark ve karar** alanlarını taşıyın. Yeni çıktılar için tarih, ortam, komut, kapsam ve rapor bağlantısı doldurulduğunda kabul değerlendirmesi yapılabilir. En az iş, K4 ortak matristeki eksik denemeleri tamamlamak, K6 mevcut analiz ile PHP temel değerini edinmek ve K7 yalnız yeni sistemin eşdeğer baseline koşusunu almaktır.

**Çalışma kaydı.** Codex önceki analiz ve depo kanıtlarını bu geçici belgede topladı. Belge hazırlanırken build, test veya tarama çalıştırılmadı.
