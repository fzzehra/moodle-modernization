# ASG / GRD / FILE gerçek altyapı adaptörü — 06.12.2026

Seray'ın ortak `IMigrationStep`, `MigrationContext`, `MigrationRunner`, `NpgsqlIdMap` ve rapor sözleşmeleri kullanıldı; alternatif yürütücü kurulmadı. [40 eşlemenin köprüsü](mapping-bridge.json) ve [özgün 19 tasarım fixture'ı](../aktarim-hazirlik/fixtures.json) ayrı tutulur. Özgün beklenen değerler ve 13 karar onaylanmış gibi değiştirilmedi.

**Sonuç:** 55 entegrasyon ve 8 ortak yürütücü birim testi geçti, 0 başarısız / 0 atlanan. [Test listesi ve kaynak hashleri](evidence/test-results.json), [hazırlık denetimi](evidence/preparation-current-validation.json). PostgreSQL 17, gerçek EF şemaları, ayrı kaynak/hedef veritabanları ve mevcut `LocalDiskFileStore` kullanıldı. Test ön koşulundaki AUTH/CRS varlıkları/eşlemeleri fixture verisidir; AUTH/CRS'nin gerçek Moodle importu yapılmış sayılmaz. Deterministik testler kontrollü scanner kullanır; ayrıca [gerçek ClamAV temiz dosya ve EICAR](evidence/real-clamav.json) uçtan uca doğrulandı. EICAR payload ve bağlantı sırları pakette bulunmaz.

## 19 fixture'ın gerçek durumu

| Fixture | Sonuç |
| --- | --- |
| F01/F02/F03/F04/F05/F06/F09/F10/F18 | Gerçek import, birebir metadata/sayı/hash mutabakatı ve ikinci koşuda 0 yeni satır doğrulandı. |
| F07 | `-1` sentinel onaysız null yapılmadı; birim yazılmadan engellendi. Ayrı null/0/5 basamaklı pozitif puan testi geçti. |
| F08 | Sıra ve lock/override zaman damgalarının hedefte karşılığı yok; özgün fixture engellendi. Ayrı temsil edilebilir görünürlük ve ham/final puan testi, yeniden hesaplamadan geçti. |
| F11/F12 | Eksik/bozuk içerik reddedildi. Ayrıca aynı boyutta bozuk byte SHA-1 negatif kontrolü geçti. |
| F13/F14/F15/F16/F17 | Eksik ilişki, çoklu deneme, grup, kapsam dışı alan ve nested yol kararları gerekçeli engel olarak kaldı; ürün satırı/dosya kabulü yok. |
| F19 | Fiziksel yazımdan sonraki kontrollü hatada ürün DB işlemi geri alındı; yeni fiziksel dosya kaldırıldı. Sonraki koşu başarıyla tamamlandı. Eski hazırlık beklentisi değiştirilmedi; bu sonuç yalnız adaptörün yerel kesinti sözleşmesini doğrular. |

Özgün 19'un 10'u destekli import/yeniden başlama yolunda, 9'u güvenli engel yolunda doğrulandı. Bu, 19 kayıpsız üretim aktarımı veya tam CLI kabulü değildir. Her vakanın [ayrı gerçek çıktısı](evidence/F01.json) `evidence/Fxx.json` altındadır.

## Kimlik, metadata ve fiziksel bütünlük

Ödev/teslim/not/dosya sayısal kimlikleri korunur; kullanıcı/ders/bölüm kimlikleri ortak ID map'ten çözülür ve gerçek hedef varlıkları kontrol edilir. Bölümün ders aidiyeti, grade category/item ilişkileri ve dosyanın kaynak bağlamı/sahibi doğrulanır. Bölüm sıra numarası kimlik sayılmaz. Bileşik anahtarlı `SubmissionRules` için yeni sahte sayısal ID üretilmez; iki bileşenin gerçek eşlemeleri ve kaynak flag kaydı snapshot'ta korunur. Sayısal PK'lerin sequence'ları ileri alınır. Var olan farklı hedef içerik veya tutarsız ID map yazılmadan engellenir; sabit snapshot tekrarında güncelleme/clamp/yuvarlama yapılmaz.

Kaynak dosya SHA-1 + boyut kontrolünden geçer; hedef adres SHA-256'dır. Aynı içerik tek blob, farklı metadata ayrı entry olur. Root path/ad, MIME, sahip, kaynak/author/license, sıralama ve zamanlar korunur. Kaynak bytes ve hedef bytes tekrar hashlenir; antivirüs hatası temiz sayılmaz. Nested yol, dış referans ve bilinmeyen alan sessizce dönüştürülmez.

Gönderilmiş teslimin zamanı `timemodified` veya bugünden üretilmez. Yalnız benzersiz `mod_assign/event/assessable_submitted` olayı, aynı object ID, kullanıcı, ders ve course-module context ile eşleşirse `SubmittedAt` alınır. Eksik/çift/yanlış kullanıcı olayları engellenir. [Üç olay testi](evidence/submission-event-single.json) gerçek SQL'den okuma ve hedef zamanı doğrular; bu tüm D05 belirsizliklerini kapatmaz.

## Atomiklik, journal ve gerçek süreç kesintileri

Kaynak okuması repeatable-read / read-only transaction içindedir. Hedef açıkça offline olmalıdır. Bu modülün ASG/GRD/FILE satırları tek Npgsql transaction'ında yazılır; Seray'ın ortak runner veya transaction mimarisi değiştirilmedi. Mevcut FILE protokolündeki SHA-256 ilk 8 byte big-endian danışma kilidi, fiziksel yazımdan DB commit'ine kadar tutulur.

`migration_asg_batches` kaynak snapshot'ı, hash/size manifesti ve `staging/committed` durumunu kalıcı tutar. Kaynak snapshot özel hedef DB'dedir; public kanıta kişi/oturum verisi aktarılmaz. Desteklenmeyen kaynak davranışı preflight'ta engellenir. Hedef çakışması/sonraki hata için journal kalabilir; ürün kaydı başarı sayılmaz. Bilinen commit öncesi hata yeni blobu temizler. Belirsiz commit sonrasında dosya silinmez; journal ve korunmuş ID'ler yeniden koşuda uzlaştırılır.

İki ayrı gerçek child process, `after-staging` ve `after-commit-before-map` noktalarında öldürüldü. İlkinde ürün satırı 0; ikincisinde committed satır vardı. İkisinde de içerik journal tarafından tanındı; tekrar koşu map/metadata'yı tamamladı ve duplicate üretmedi. [Stage kill](evidence/kill-after-staging.json), [commit sonrası kill](evidence/kill-after-commit-before-map.json). İstisna enjeksiyonu bu iki süreç öldürme testinin yerine sunulmadı.

## Tam aktarımı engelleyen konular

[Gerçek eski kopyanın salt okunur envanteri](evidence/legacy-inventory.json): 4 ödev, 14 teslim (9 submitted / 1 draft / 4 new); 9 gerçek teslim olayı. Hedefe karşılığı olmayan dolu alanlar tablolar bazında listelenir. Bunlar fixtures'ın tamamının gerçek Moodle kurulumu olduğu anlamına gelmez; kaynak fixture tabloları yalnız ilgili Moodle kolonlarını temsil eder.

Main'de AUTH/CRS import adımları henüz CLI'ye kayıtlı değil. `auth.users`, `crs.courses` ve `crs.sections` eşlemelerinin gerçek üretimi/nihai bölüm sözleşmesi tamamlanmalı. Kayıt uzantısı `AddAsgGrdFileMigration` hazırdır; eksik öncüller varmış gibi CLI'ye sahte üretim adımı eklenmedi. Ortak CLI'nin boş adım listesiyle çıkması import kanıtı değildir. Dolayısıyla **#105 Draft / tam WBS-4 kabulü açık**; sebep insan incelemesi beklemek değildir.

D01–D13'te temsil edilemeyen gerçek kayıtlar için model genişlemesi veya açık arşiv/kapsam kararı gerekir. Özellikle 4 `new` satırı, rich text/gömülü referans, kaynak ayarları, tarihçe/grup ve not flag zamanları kendiliğinden atılmaz. Bu çalışma bu kararları onaylamaz. Genel aktarım/cutover/geri dönüş ve tüm veri kümesinin mutabakatı tamamlandı diye WBS-7 kutuları kapatılmaz.

## Yeniden üretim

Docker ve .NET 10 SDK gerekir; CI'nin mevcut PostgreSQL/Testcontainers altyapısı kullanılır:

```sh
dotnet test tests/Moodle.IntegrationTests -c Release --filter 'FullyQualifiedName~AsgMigrationTests|FullyQualifiedName~CourseCompletionsMigrationTests|FullyQualifiedName~NpgsqlIdMapTests|FullyQualifiedName~FileCrossProcessTests|FullyQualifiedName~VirusScannerTests'
dotnet test tests/Moodle.UnitTests -c Release --filter FullyQualifiedName~MigrationRunnerTests
python3 -B ortam/testler/asg-grd/aktarim-hazirlik/verify.py --document-base-ref origin/main
```

Gerçek scanner testi için `CLAMAV_TEST_HOST` bir clamd göstermeli; tanımlı değilse gerçek scanner vakaları atlanır, başarı iddia edilmez. Son yerel koşuda değişken sağlandı; 0 skip. Docker Desktop'ta test hostu `TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal` idi. Yeni kanıtlar için `ASG_MIGRATION_EVIDENCE_DIR` **ayrı** bir dizine verilmelidir. Tam TRX, ilk derleme/bağlantı hataları ve özel loglar ignored coverage alanında saklanır.

Üretim adaptörü kaydı, gerçek öncüller yayımlandıktan sonra hedef NpgsqlDataSource, mevcut IFileStore ve gerçek IVirusScanner ile `services.AddAsgGrdFileMigration(new AsgMigrationOptions(sourceFiledir, OfflineTarget: true))` biçimindedir. Aktif uygulama/cleanup durdurulmalı; kaynak filedir değişmez kopya, hedef ayrı/seed kapalı olmalıdır. Yerel veriyle importun tamamlandığı bu paket tarafından varsayılmaz. SHA-256 envanteri [manifest.json](manifest.json) içindedir.

## YZ kaydı

**Model/sürüm:** Codex, GPT-6 tabanlı; kesin alt sürüm görünür değil.
**Adımlar ve bağlam:** kullanıcının tamamlama/merge talimatı; Seray'ın main sözleşmeleri; 40 eşleme, 13 karar, 19 fixture; gerçek şemalar ve FILE kilit/store/scanner kodu.
**Yapılan iş:** ortak step adaptörü, fail-closed eşleme, source-event zamanı, journal, PostgreSQL/store/scanner ve süreç kesintisi testleri, gerçek envanter ve kayıtlar.
**Düzeltmeler:** Npgsql bağlantı bilgisinin testte yeniden kullanımı; nullable kaynak ID tipi; field/ID/score guards; rollback/map recovery ve scanner'ın açık uygulanması.
**Efor:** insan ve aktif YZ süresi ölçülmedi; test/işlem süreleri aktif efor sayılmadı.
**İnsan incelemesi:** yapılmış sayılmadı; kullanıcı yeniden onay beklenmemesini yetkilendirdi. Teknik/veri kaybı engelleri bu yetkiyle kapatılmadı.

## Statik analiz bağlamı

İlk SonarCloud kapısı SHA-1 S4790 nedeniyle D güvenlik derecesi verdi. Moodle kaynak filedir adresi SHA-1 olduğu için bu kontrolü SHA-256 diye değiştirmek kaynak adres doğrulamasını kaldırır. Yalnız LegacyMoodleAddressAsync yardımcısında gerekçeli SuppressMessage(S4790) vardır: bu checksum kimlik doğrulama/imza/hedef adresi değildir; kaynak değişmez offline kopyadır, hedef ve aktarılan bytes SHA-256 ile doğrulanır ve taranır. Kriptografik kaynak özgünlüğünün SHA-1 ile kanıtlandığı iddia edilmez.

S2077 yalnız SelectSql identifier yardımcısında gerekçelendirilir: prefix sınırlı ASCII regex'inden geçer, tablo adları sabit listeden ve NpgsqlCommandBuilder.QuoteIdentifier ile oluşturulur; veri değerleri parametredir. İki identifier enjeksiyon girdisi engellendi; SQL metakarakterli başlık değer olarak birebir korundu. Global quality gate/eşik/exclusion değiştirilmedi; bulguların bağlamı gizlenmedi. Time nullable DateTimeOffset olarak türlendirildi, TheoryData ve paylaşılan JsonSerializerOptions kullanıldı. Bu değişikliklerden sonra55 entegrasyon +8 runner birim tekrar geçti.


## Güncel gerçek AUTH/CRS ve CLI doğrulaması — 06.12.2026

Önceki55+8 koşu ve özgün kanıtlar yukarıda tarihsel olarak korunur. Son kaynak sürümünde **78 entegrasyon +8 runner birim,0fail/0skip** geçti. Buna19 fixture'ın gerçek AddAuthCrsMigration adımlarıyla dry-run/import/tekrar doğrulaması ve gerçek ortak CLI süreci dahildir. CLI eksik/çakışan dizinleri DB yazımından önce reddeder. Auth/roles/categories/courses/sections/enrolments gerçek öncüllerdir; test-only hazır ID stub'ı bu19 bütünleşik vakada kullanılmaz. Destekli10/beklenen engelli9 sınıflaması değiştirilmedi. Yeni kayıtlar evidence/upstream-20261206 ve [kaynak hashli sonuç](evidence/current-test-results.json) içindedir. Eski55 koşunun hashleri yeni kaynak için kullanılmaz.

İlk genişleyen koşuda64pass/13fail SQLSTATE53300 oldu: her geçici DB için EF havuzu birikip PostgreSQL istemci sınırına ulaştı. Yalnız test DB bağlantılarında Pooling=false ile izolasyon düzeltildi; üretim/performans pooling ayarı değişmedi. Özgün başarısız TRX/loglar ignored coverage/wbs4-session2-private içinde korundu. Sonar S3903 için kendi probe tipleri namespace'e taşındı; yeni suppress/gate/exclusion eklenmedi.

Gerçek CLI örneği (ayrı/boş/seed kapalı hedefte bütün EF şemaları önceden migrate edilmelidir):

```sh
dotnet run --project src/Moodle.Migration -- --source '<salt-okunur kaynak bağlantısı>' --target '<izole hedef bağlantısı>' --only asg.grd_file --source-filedir /legacy/filedir --target-filedir /isolated/files --offline-target --clamav-host clamav --clamav-port 3310 --report-dir /private/report --dry-run
```

Kaynak DB/filedir değişmez kopya ve mümkünse OS read-only mount olmalı. Source/target dizinleri ayrı ve iç içe olmayan konumda olmalı; gerçek IVirusScanner kullanılır. `--dry-run` fiziksel olarak henüz yazılmamış planlanan AUTH/CRS IDlerini kullanır; gerçek yazımda fiziksel kullanıcı/ders/bölüm aidiyeti zorunlu kontrol edilir. `--dry-run` kaldırılarak ilk koşu/tekrar yapılır; kaynak ve hedef sırları yalnız özel ortamda kalır.

### Özgün Moodle'ın tamamıyla gerçek deneme

Özgün kapalı Moodle veritabanı hacmi read-only bağlanarak yeni hacme soğuk kopyalandı; benchmark parola değişiklikleri olan DB kullanılmadı. Yeni boş hedefte gerçek EF şemaları oluşturuldu. Kaynak bağlantısı default_transaction_read_only=on;499m_ tablosunun tamamı önce/dry/ilk/tekrar hashleriyle değişmez bulundu. [Gerçek CLI raporu](evidence/live-moodle-20261206.json), [62 gerçek ID eşlemesi](evidence/identity-maps-live-20261206.json), [13 kararın gerçek envanteri](evidence/decisions-live-20261206.json).

AUTH/CRS ilk gerçek koşuda16 kullanıcı,4 kategori,3 ders,15 bölüm,24 kayıt ve2 sistem rolünü başarıyla işledi.62kimlik eşlemesinde source ID korundu; ikinci koşu bu altı adımda0insert/0update. Buna rağmen **ASG dry/ilk/tekrar exit1**, D09 dolu eşlenmeyen assign alanları nedeniyle başarısız. ASG/GRD/FILE hedef tablolarının dokuzunda0satır; dosya/mutabakat başarısı uydurulmadı. Gerçek kaynakta4new ve10HTML biçimli teslim,7sıra bilgili not kalemi ve desteklenmeyen dolu alanlar var. Bunlar onaysız atılmadı/dönüştürülmedi.

Altı gerçek fiziksel dosyanın SHA-1, boyut ve SHA-256 envanteri geçti; gerçek ASG submission_files alanında0kaynak kayıt var. Stamps/resource/draft alanları teslim alanı diye yeniden etiketlenmedi. Hedefe başarılı FILE transferi19 fixture içindeki destekli dosyalı örneklerle kanıtlanır; gerçek tam kaynak için hedef kabulü verilmez.9submitted kaydın9gerçek eşleşen gönderim olayı var. D01/D02/D07/D08/D10/D11 koşulları bu kaynakta oluşmadı; bu, genel özellik desteği değildir. Kalan gerçek temsil/kapsam engelleri D03/D04/D09 ve ilgili D13'tür; AUTH/CRS altyapısı artık engel değildir.

Yeni izole ortamda tekrar için prepare-schema test-only probe'u ve publish edilmiş CLI kullanılabilir. `live_validate.py --private-root coverage/<yeni-özel-ortam> --tools-root coverage/<publish-çıktısı> --output <yeni-json>` tam kaynak hashlerini/dry/ilk/tekrar kanıtını üretir. Private root altında source.env/target.env, ayrı PostgreSQL konteynerleri ceren-wbs4-real-source/target ve filedir kopyası gerekir; özgün konteynerleri çalıştırmaz. `inventory_live.py --snapshot <özel-source-before.jsonl> --filedir <özel-filedir> --output <yeni-json>` yalnız sayılar/alan adları/hashes yayımlar. Çıktılar üzerine yazılmaz. Raw source/rapor/.env/loglar Git dışında kalır. **#105 Draft; tam aktarım/kesme-geçiş kabulü açık.** Aktif YZ/insan eforu ölçülmedi; ek insan incelemesi beklenmiyor.

## Son uyumluluk tekrarı

[92+8 test ve güncel gerçek engeller](COMPATIBLE-RETRY.md): literal D04 ve mevcut sırayla aynı7not kalemi için temsil çözüldü. Önceki format etiketli10satır,10gerçek HTML içerik anlamına gelmiyordu. Yeni tam kaynak yine D09 aktif bildirimde durdu; D03/D09/D13 açık. Önceki tarihsel kanıtlar korunur.

## Sonar takip doğrulaması

Main belge PR134 `6834921` normal merge ile korundu; yalnız kendi ek kayıtlarındaki çakışmalarda iki tam blok birlikte saklandı. ec204a8 CI SonarCloud reliability C bulgusunun kendi alanındaki döngü tanısı, nullable tarih dönüş tipi ve test dizi ayırması düzeltildi; suppress/eşik değişmedi. İlk yeniden derlemede test sabiti yanlış fixture sınıfına konduğu için CS0103 oluştu; başarısız log korundu, doğru test sınıfına taşındı. Sonra **92 entegrasyon+8 birim tekrar geçti,0fail/skip**. [Ayrı kaynak hashli kayıt](evidence/sonar-fix-test-results.json), ayrı70vaka evidence/sonar-fix altında. Eski92/78/55 kanıtları değişmedi. Bu davranış eşdeğer statik analiz düzeltmesi için tam Moodle tekrar çalıştırılmadı; gerçek tam kaynak raporu ec204a8 ikililerine aittir. D03/D09/D13 kabulü değişmedi; #105 Draft. Aktif YZ/insan eforu ölçülmedi. Son uzak CI sonucu ayrıca denetlenir.

## 08.12.2026 güncel onaylı arşiv ve kabul

[Onaylı arşiv, gerçek aktarım sayıları ve tekrar/kesinti](APPROVED-ARCHIVE.md). Önceki bölümler tarihsel kohortlardır;D03/D09/D13 artık bu özgün izole kaynakta uygulandı ve doğrulandı. Canlı58satır +arşiv4new/9dosya-dizin metadata=71kaynak satırı;D09bildirim4,toplammetadata199.6dosyaSHA1/SHA256/size eşleşti;backfill7gerçek kalemin sınırlarını değiştirmedi. Üretimcutover/eksikdavranışların yeniüründeetkinleşmesi iddia edilmez.
