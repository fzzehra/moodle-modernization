# WBS-4 ASG/GRD/FILE bağımsız aktarım hazırlığı

Bu paket sentetik kaynak girdileri ve önerilen hedef sonuçlarını içerir. **Ortak migration runner değildir; import çalıştırmaz.** Hiçbir veritabanına, ağa veya kullanıcı oturumuna erişmez. Ürün koduna veya WBS-5/6 kanıtlarına yazmaz. [Ortak rapor §5](../../../../docs/WBS-4-yeni-islevler-aktarim.md#5-veri-aktarımı-2-aslı-ceren) kapsamı, yedi eşleme tablosunu, kararları ve kabul ön koşullarını açıklar.

## Dosyalar ve yeniden üretim

- `mappings.json`: A–G için 40 eşleme satırı; rapordaki 12 sütunun yapısal karşılığı.
- `schema-evidence.json`: 15 gerçek Moodle XML tablosunun alan/tip/null/default envanteri; 11 hedef sınıfın özellikleri; incelenen XML/PHP, C#, EF ve migration dosyalarının SHA-256 değerleri ve commit kimlikleri. Çalışan DB şeması keşfi değildir.
- `fixtures.json`: bağımsız F01–F19; kaynak tablo satırları, ön koşullar, beklenen hedef kayıtları/sayıları/hash değerleri, açık karar ve kabul koşulları. Her senaryo boş hedefte ayrı düşünülür; senaryolar ortak IDleri kullandığından topluca aynı DBye yüklenemez. Girdiler extraction adaptörü için asgari tablo biçimli satırlardır; tam SQL dump değildir, ilgisiz zorunlu alanları ileride DB fixture yükleyicisi tamamlamalıdır.
- `manifest.json` ve `filedir/`: iki geçerli metin içeriği, bir kasıtlı bozuk içerik, bir kasıtlı eksik yol. Gerçek kullanıcı/kurum verisi yoktur.
- `verify.py`: yalnız yerel kaynak/fixture/hash/doküman kontrolü; hedef kayıtları hesaplayan importer değildir. JSON hedef tasarımını mekanik olarak denetler; ürün davranışı veya ekip kararının doğruluğunu kanıtlamaz.
- `validation.json`: gerçekten çalıştırılan bu statik kontrollerin sonucu; import/kesinti/rollback/load testi değildir.

Repository kökünden, yalnız Python 3 standart kitaplığıyla:

```bash
python3 -B ortam/testler/asg-grd/aktarim-hazirlik/verify.py
```

Sabitlenen Moodle `public/` checkout'u mevcutsa kaynak dosyalarını da yeniden hash'lemek ve XML snapshot'ını karşılaştırmak için:

```bash
python3 -B ortam/testler/asg-grd/aktarim-hazirlik/verify.py \
  --moodle-root /path/to/pinned/moodle/public \
  --output ortam/testler/asg-grd/aktarim-hazirlik/validation.json
```

`--output` yalnız açıkça belirtilen rapor dosyasını yazar. `-B` cache üretmez. İlk komut kaynak Moodle checkout'unu bağımsız denetlemez; ikinci komut `cfe123f26fc7071981fe949cb16cd5a08a8234f1` içeriğini gerektirir. Hedef şema dosyası değişirse hash kontrolü bilinçli olarak başarısız olur: yeni sürümde eşlemeleri gözden geçirip envanteri yeniden sabitlemek gerekir. Eksik/bozuk sentetik dosyayı tespit etmek testin başarılı negatif kontrolüdür; dosya aktarım başarısı değildir. Üretim kaynak kökünü, parola, bağlantı dizgesi veya kişisel veriyi bu pakete eklemeyin.

## Beklenen sonuçların sınırları

F01–F10 ve F18 destekli altküme için önerilen sonuçlardır; listedeki açık kararlar (özellikle F07 sentinel, F08 not görünürlüğü/sırası) hâlâ onay bekler. F07 gerçek `assign_grades.grade=-1` ungraded sentinelini null hedefe çevirmeyi D07 onayına bağlar; sıfır sıfırdır. F08 gerçek nullable `grade_grades` raw/final değerlerini de içerir. Timestamp fixture'ları taslaktır; geçmiş submitted zamanı uydurulmaz.

F11–F17 engellenmesi gereken girdileri temsil eder. F19 yalnız kesinti tasarımıdır. İzole fixture birimi için önerilen sıfır kabul edilmiş satır, bütün runner'ın transaction/rollback sınırı olarak dayatılmaz. Dosyalı teslim için nonempty CHECK nedeniyle Submissions, file_entry ve FileCount biriminin nasıl commit edileceği ortak sözleşmeyle kararlaştırılmalıdır. Fiziksel staging artığı tanımlı/izlenebilir olmalı; DB ile dosya sistemi arasında dağıtık ACID varsayılmaz.

Onaylanmış ekip kararları yalnız ortak WBS-4 §0'dakilerdir: boş/seed kapalı hedef, kaynak IDlerinin korunması ve SHA1 içeriğinin SHA256 ile yeniden özetlenmesi. D01–D13 kayıp/sadeleştirme seçenekleri öneridir. Hiçbir veri kaybı kabulü bu paketle kesinleşmez.

## Güncellik ve ekip incelemesi

Başlangıç main `d2428d0bf5f787659a733885157b7ee0d227736e`; önceki `122643f` sonrasında #68 SonarCloud workflow/kapsam aracı geldi (6 dosya, aktarım ürünü değişmedi). Hazırlık sırasında #101 Fatma Zehra K16/K18 belge/ölçümleri merge edildi: `61c3bb0efec8ebbf9a64ccbca2cb76a4cd68824f`. Bu tabana fast-forward edildi; Fatma'nın dosyaları değiştirilmedi. Son fetch sırasında #99 main'e alındı: `4dcc3d916410a74d6385b381f00dcc50adea6c4a`. Dal bu tabana ilerletildi; kaynak/şema hash'leri aynı ve kontroller bu tabanda tekrarlandı. Son fetch bilgisi `review-status.json` dosyasındadır.

Yayımlanmış Seray dallarının `src/tools/scripts` içerik araması ve ağaçları, main şema/seed uygulamaları incelendi. IMigrationStep adı dışında alternatif runner/veri okuma yolu da arandı. `SeedRunner` yalnız `ISeedContributor` sırası ve sentetik `SeedDataset` taşır. `AsgSampleSeedContributor`, kullanıcı/ders lookup'u ve örnek bölüm oluşturma kodudur; Moodle SQL okuyucusu değildir. `SeedScannerWait` (#96) antivirüs hazır olma beklemesidir; başarısız scan sonrası seed'in atlanabilmesi, health kontrolünün tam fixture garantisi olmadığını gösterir. EF `Migrations` klasörleri şema yaratır; veri taşımaz. `CompletionSource.MoodleImport` enum dışında Moodle veri bağlantısı/ID-map/checkpoint/yeniden koşu-hata raporu uygulaması bulunamadı. Şu an bu sözleşmelere bağlanacak ürün kodu yazılmadı. Bu bulgu yalnız yayımlanmış ref'ler içindir.

Sinem'in GRD/CRS dallarındaki main'e göre ürün/şema farkları incelendi; `grd-fr04-acceptance` ve `crs-enrolment-audit` main tarafından içeriliyor. Nullable `EnrolledBy/EnrolledAt`, import runner yerine geçmez; `modifierid` son değiştireni gösterebilir. GRD gizlilik/kilit/override davranışına müdahale edilmedi. Çalışma sırasında yayımlanan `sinem/grd-remaining-comparison` dalının gerçek diff'i incelendi: 17 test/kanıt/belge dosyası; `src/` değişikliği yok. T-GRD-01/02/04, izole kopya koruması, puan karşılaştırması ve finally ile geri alma içeriyor; veri aktarım runner'ı değil. Dal alınmadı ve yazan testler çalıştırılmadı.

İrem'in #99 `irem/wbs5-asg-izole-kopya` dalı yalnız karşılaştırma driver/senaryo/kanıt ve belge değişiklikleri getiriyor (11 dosya); ASG şeması/aktarım yazıcısı değil. T-ASG-01/04 ve kopya ortamı tekrar çalıştırılmadı. İnceleme anında merge edilmemiş dal alınmadı; son fetch sırasında #99 main'e merge edilince değişiklikler güncel main üzerinden fast-forward ile geldi. Main'deki #74 FILE ortak blob hash kilidi düzeltmesi upload/delete/cleanup yarışlarını ilgilendirir; gelecekteki importer mevcut store+kilit/temizlik kurallarına uymalı. İrem'in #100 WBS-7 şablon/kontrol belgeleri bu görev kapsamında değiştirilmeyecek.

Fatma Zehra'nın SLOC/COCOMO ve K16/K18 çalışmaları korundu. Kendi #59/#60/#90/#94/#97 teslimleri ve tüm WBS-5/6 kanıtları bu hazırlıktan bağımsızdır; açık PR tamamlanmış ekip kabulü değildir. Yerel stash/backup/ham kanıtlara dokunulmadı.

## Ortak sözleşme hazır olduğunda

1. Seray'ın step/runner kodu ve testlerini incele; yeni framework kurma.
2. Snapshot ve salt okunur kaynak; boş, seed kapalı izole hedef ve doğru bağlantıları doğrula.
3. AUTH/CRS kimlik ve bölüm sonuçlarını al; D01–D13 kaynak envanteriyle ekip kararlarını kesinleştir.
4. Ödev/kural; destekli bireysel teslim; kategori→kalem→öğrenci notu ve ödev puanı adaptörlerini sözleşmeye bağla.
5. Kaynak byte SHA1+size doğrulaması, SHA256/store, metadata ve FileCount için runner'ın tanımlı commit/staging birimini kullan.
6. Gerçek runner ile fixture importu, ikinci koşu ve checkpoint/commit/staging kesinti testlerini çalıştır.
7. Sayı/ID/FK/not/hash/kayıp raporu mutabakatı ve aktarılmış veriyle kabul; insan incelemesinden sonra WBS-7 V maddelerini değerlendir.

Transaction sahibi, checkpoint anı, rollback ve retry yaklaşımı bu paket tarafından belirlenmedi; ihtiyaçlar ortak rapor §5.4'te listelenmiştir. Gerçek import başlamadan bu arayüzler ve kaynak kayıpları hakkında yazılı karar gerekir.


## Taslak PR öncesi son doğrulama

Önceki hazırlığın `validation.json` dosyasındaki 774 statik kontrol sonucu korunmuştur. Yeni sonuç ayrı `validation-prepr-dd8ca18.json` dosyasına yazılır. `target_schema_commit` orijinal `4dcc3d9` şema snapshot'ını, `validated_worktree_base_commit` güncel kontrolün tabanını gösterir; eski ölçüm yeni main'de yapılmış gibi gösterilmez. Güncel taban başlangıcı `dd8ca183294c9498e7234bdf16d19ec8fc163894`: #100 WBS-7 §3, #103 WBS-3/6 belge güncellemeleri ve #104 CI export düzeltmesi incelendi; ASG/GRD/FILE şemaları ve 40 eşleme değişmedi. [Yeni karar/bağımlılık tablosu](decisions-and-contracts.md) genel altyapı eksikliğini yalnız ilgili kayıtları etkileyen D kararlarından ayırır.

Gerçek import ve bütünleşik üretim aktarım kodu hâlâ yapılmadı. Paket taslak PR olarak incelemeye sunulur; WBS-4 tamamlandı veya kabul edildi anlamına gelmez. Aynı dal/PR gerçek ortak sözleşme yayımlandığında devam etmek içindir. YZ ile aktif çalışma süresi ölçülmedi. İnsan incelemesi henüz yapılmadı. PR'a yalnız WBS-4 hazırlık dosyaları alınır; UI/performance analizi ve eski PR incelemeleri yerel ayrı notlardır.

Yeni sonuç üretim komutu (repository kökünden; eski raporun üzerine yazmaz):

```bash
python3 -B ortam/testler/asg-grd/aktarim-hazirlik/verify.py \
  --moodle-root /path/to/pinned/moodle/public \
  --output ortam/testler/asg-grd/aktarim-hazirlik/validation-prepr-dd8ca18.json
```

`mappings.json` ve 19 fixture'ın beklenen sonuçları değiştirilmedi; eski `validation.json`, küçük dosyalar ve manifest korunur. Bilerek eksik ve bozuk girdiler hâlâ kabulü engelleyen negatif örneklerdir. Ortak sözleşmenin yokluğu bütünleşik yazımı engeller; D01–D13 yalnız karşılığı olan altkümeyi ve onun bağlı kayıtlarını etkiler. Alt kümeleri seçmek için envanter ve ekip kararı gerekir, sessiz dışlama izni yoktur.


Son commit öncesi fetch sırasında #102 main'e merge edildi (`45955b2`). Gerçek diff üretim şemasını değiştirmedi; WBS-4 dalı fast-forward edildi. Son taban doğrulaması ayrı [validation-prepr-45955b2.json](validation-prepr-45955b2.json) dosyasında; önceki 774 ve 781 kontrol raporları korunur. T-GRD-03 notsuz ödev/kalem bulgusu açık; D07/D09 planında izlenir. #102'nin yayımladığı test kanıtları gerçek import doğrulaması değildir.

## 06.12.2026 altyapı bağlantısı

Bu dizin tarihsel hazırlığı korur. Gerçek IMigrationStep adaptörü, çalıştırılmış PostgreSQL/store/scanner ve kesinti kanıtları [ayrı pakettedir](../aktarim-gercek/README.md). Buradaki executed_import=false ilk tasarımın durumudur; yeni sonuçlar eski fixture üzerine yazılmadı. Tam CLI/13 kararın kabulü açık. verify.py --document-base-ref origin/main yalnız ortak belge sahiplik kıyasını günceller; şema/source hash snapshot’ları değişmez.
