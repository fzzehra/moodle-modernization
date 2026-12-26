# FILE dönüşüm kaydı

**Tarih:** 06.12.2026 · **Sorumlu:** Zeynep Seray Uğur (altyapı); bölümlerin kod sahipleri her bölümde yazılıdır  
**İnceleme tabanı:** Moodle 5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1` · Yeni sistem main, `fd142c7` (#127; dosya geri alma #126 ile eklendi).

Kayıt [WBS-1 §4.6](../WBS-1-analiz.md) (FILE analizi ve T-FILE-01–16), [WBS-2 §3.6](../WBS-2-tasarim.md) (veri ve API tasarımı), [WBS-3 §2.1–2.5](../WBS-3-gelistirme.md) (geliştirme ve YZ kayıtları), [WBS-5 §6](../WBS-5-karsilastirmali-test.md#6-file-karşılaştırmalı-testleri-aslı-ceren) (iki sistem karşılaştırması) ve [izlenebilirlik](../izlenebilirlik.md#dosya-yönetimi--file-seray) belgelerine dayanır. Moodle tablo adları kurulum öneki olmadan yazılmıştır. Moodle satır numaraları bu kayıt hazırlanırken sabit revizyondan yeniden okunmuştur.

FILE'da iş paylaşılmıştır: altyapı ve depolama Seray, kaydetme/indirme/silme/kota İrem, yükleme ve antivirüs Aslı Ceren, temizlik görevi ve ders dosyaları Fatma Zehra.

## Dönüşümün kapsamı

İşlevsel dönüşüm; dosya yükleme (taslak alanı), kalıcı alana kaydetme, yetkili indirme, silme, kullanıcı kotası, ders dosyaları ve arka plan temizliğini kapsar. Korunan kurallar: aynı içerik tek kez saklanır, paylaşılan içerik son kayıt silinmeden diskten silinmez, aynı alanda aynı yol ve ad tekildir, aynı adlı yükleme benzersiz adla kabul edilir, boyut sınırı ve antivirüs taraması yüklemeden önce uygulanır, başkasının taslağı açılamaz. Bilinçli değişiklikler: Moodle'da doğrulanan üç hata (FILE-BUG-01, 02, 03) düzeltildi, silme yumuşak silmeye (çöp) çevrildi, yetkisiz erişimde dosyanın varlığı sızdırılmadan `404` döner. Dışarıda bırakılanlar: başka depo eklentileri (yalnız bilgisayardan yükleme), dosya takma adları (reference/alias), önizleme. Moodle'da olmayan dosya geri alma (çöp kutusu) yeni işlev olarak eklendi (WBS-4 §6).

Teknolojik dönüşümde Moodle File API (`file_storage`, `stored_file`, `file_system_filedir`), `pluginfile.php`/`draftfile.php` ile dosya sunma, `repository_upload` ve cron görevleri; C# ve .NET 10'da modüler monolite taşındı. Domain varlıkları (`FileBlob`, `FileEntry`, `FileDraft`, `FileSetting`) veri modelini, Application arayüzleri (`IFileStore`, `IFileService`, `IFilePolicy`, `IVirusScanner`) ve `UploadValidation` iş kurallarını, Infrastructure içerik adresli disk deposunu, EF Core PostgreSQL erişimini, ClamAV istemcisini ve `BackgroundService` temizlik görevini taşır. Minimal API uçları HTTP sözleşmesini, Blazor dosya yöneticisi bileşeni ders ve yönetici sayfalarını sunar. Yetki, bileşene göre kaydedilen dosya politikalarıyla (`UserFilePolicy`, `CourseFilePolicy`, ASG ödev politikası) verilir. Moodle'daki SHA-1 içerik özeti yerine SHA-256 kullanılır.

### Kanıtların okunması

- **Tarihsel:** Daha önce kaydedilmiş koşu. Tarih ve kaynakla yazılır; bu kayıt için yeniden koşulmuş sayılmaz.
- **Yeni koşu:** Bu kayıt hazırlanırken çalıştırılan koşu.
- **Kaynak testi:** Testin depoda bulunması. Başarılı koşu kanıtı sayılmaz.
- **WBS-5:** Eski ve yeni sistemde aynı senaryoyla yapılan karşılaştırma.

Bu kayıt hazırlanırken FILE testleri yeniden koşulmadı; aşağıdaki sonuçların hepsi **Tarihsel** veya **WBS-5**'tir.

## 1. İçerik adresli depolama

### Eskide

`files` tablosu her dosya kaydını tutar, içerik `contenthash` (SHA-1, 40 karakter) ile adreslenir ([`install.xml:2656`][m-files]). İçerik `filedir` altında özetin ilk dört karakterinden türetilen iki seviyeli klasörde bir kez saklanır ([`file_system_filedir.php:185-190`][m-contentdir]). Aynı içerikli iki kayıt aynı fiziksel dosyayı paylaşır. İçerik, başka kayıt kullanmıyorsa silinebilir ([`file_system.php:226-243`][m-removable]); bu denetim ile içeriğin yeniden kullanımı arasında kilit yoktur, kod yorumu yarışı kabul eder ve kurtarmayı çöp klasörüne bırakır (FILE-BUG-04, kod incelemesi).

### Yolu

Seray, WBS-2 §3.6 tasarımından veri modelini, arayüzleri ve sahte gerçeklemeleri (PR #27), ardından yerel disk deposunu ve tutarlılık denetimini (PR #35) Claude Code ile üretti. Tasarım kararı: yazma sırası "önce depo, sonra veritabanı"; çökmede en kötü sonuç sahipsiz dosyadır, kaydı olup içeriği olmayan dosya oluşmaz. PR #39'da eşzamanlı aynı içerik yazımında birden çok çağrının "yeni" sonucu alabildiği bulundu (Unix'te `File.Move(overwrite: false)` önce var mı diye bakıp sonra taşır); özete göre şeritlenmiş süreç içi kilit eklendi. Süreçler arası koruma İrem'in PR #74'ündeki içerik özeti anahtarlı `pg_advisory_xact_lock` ile sağlanır. Özet SHA-256 olarak seçildi (ekip kararı, WBS-4 §0); aktarımda her dosya okunup yeniden özetlenir (Aslı Ceren, WBS-4 §5).

### Yenide

`LocalDiskFileStore` içeriği geçici dosyaya yazarken SHA-256 hesaplar, `ab/cd/<özet>` yoluna tek adımda taşır, içerik zaten varsa geçici dosyayı siler ve `AlreadyExisted` döner. `file_blob` (`ContentHash` anahtar, `SizeBytes`, `StorageKey`, `OrphanedAt`) içeriği, `file_entry` kayıtları tutar; kullanılan içerik `FK Restrict` ile silinemez. `FileConsistencyChecker` veritabanı ile diski karşılaştırır. [Depo][n-store] · [Varlıklar][n-entities] · [Tutarlılık][n-consistency]

### Kanıt

FILE-FR-06, FILE-BR-01, 03, FILE-NFR-02. `LocalDiskFileStoreTests` (`Eszamanli_ayni_icerik_yazimi_tek_kopya_birakir` dahil), `FileConsistencyTests`, `FilesPostgresTests`, `FileDeleteBlobLockTests` (Kaynak testi; geçmiş koşular izlenebilirlikte, Tarihsel). **WBS-5 (05.12.2026, `558a2ff`):** T-FILE-07 Aynı, T-FILE-16 Aynı (kesilen yüklemede veritabanı ve depoda kalıntı yok). [Test][t-store]

## 2. Taslak alanı ve yükleme

### Eskide

`repository_upload::process_upload()` yüklemeyi kullanıcının taslak alanına alır ([`repository/upload/lib.php:81`][m-upload]). Adı `PARAM_FILE` ile temizler ([`:148-152`][m-upload-name]), antivirüs taramasını yapar ([`:202`][m-upload-av]), aynı adlı dosya varsa benzersiz ad üretir ([`:237-245`][m-upload-unused]). `draftfile.php` oturum ister ve başka kullanıcının taslağını reddeder ([`draftfile.php:33-36, 69-72`][m-draftfile]).

### Yolu

İrem, `IFileService` tabanında taslak işlemlerini yazdı (PR #29). Aslı Ceren ad, boyut, tür ve antivirüs kurallarını ekleyip HTTP yüzeyini açtı (PR #42, #51, #52). Moodle’dan gözlenen fark: geçersiz karakterli ad temizlenmez, reddedilir (T-FILE-12). Zehra’nın kullanıcı tarafından iletilen yazılı kesin kabulüyle bilinçli tasarım farkıdır (08.12.2026); gerekçe ve davranış sınırları aşağıdadır.

### Yenide

`/api/v1/file-drafts` uçları: `GET /limits`, `POST /` (taslak oluşturma), `POST /{draftId}/files` (yükleme), `GET /{draftId}/files`, `DELETE /{draftId}/files/{fileId}`. `DraftUploadService` akışı: `UploadValidation` (ad, boyut, boş dosya), `ClamAvVirusScanner` (bulunursa `422 virus_detected`, tarayıcı yoksa yükleme reddedilir), depoya yazma ve aynı adda benzersiz ad. Taslak sahibine aittir (`UserFilePolicy`); başkasının taslağı `404`. [Uçlar][n-draft-api] · [Yükleme][n-upload]

### Kanıt

FILE-FR-01, 07, 08, 10, 11; FILE-BR-06–09, 12. `UploadValidationTests`, `FileUploadV2Tests`, `VirusScannerTests`, `FileMimeIntegrationTests`, `FileCrossProcessTests` (Kaynak testi). **WBS-5:** T-FILE-01, 09, 11, 13, 14 Aynı; T-FILE-12 **Fark** (256 karakter ad iki sistemde reddedildi; geçersiz karakteri Moodle temizledi, yeni sistem reddetti).

## 3. Kaydetme, indirme ve erişim

### Eskide

`file_save_draft_area_files()` taslağı kalıcı alana kopyalar ([`filelib.php:1066`][m-savedraft]); taslak alanı silinmez, cron 4 gün sonra siler. `file_pluginfile()` dosyayı sahip bileşenin geri çağrısıyla yetkilendirip sunar ([`filelib.php:4443`][m-pluginfile]).

### Yolu

İrem, `FileService` ile kaydetme, okuma ve indirmeyi yazdı (PR #29). WBS-2 §3.6.4 kararı: yetkisiz erişimde `403` yerine `404`, dosyanın varlığı sızdırılmaz. İndirme bellek yerine akışla ve Range desteğiyle yapılır; k6 ölçümü PR #54'te.

### Yenide

`POST /api/v1/file-areas/{contextId}/{component}/{area}/{itemId}/commit` taslağı kalıcı alana taşır ve taslağı tüketir. `GET .../files` listeler, `GET /api/v1/files/{id}` üst veri, `GET /api/v1/files/{id}/content` içerik döner (`Results.File`, `enableRangeProcessing`). Okuma `IFilePolicyRegistry` üzerinden bileşenin politikasına sorulur, reddedilirse `404`. [Uçlar][n-file-api] · [Servis][n-service]

### Kanıt

FILE-FR-02, 03, 04; FILE-BR-11, 12; FILE-NFR-01. `FileEndpointTests` (Kaynak testi). **WBS-5:** T-FILE-03, 04 Aynı; T-FILE-02 **Fark** (Moodle taslağı tuttu, yeni sistem tüketti); T-FILE-15 Aynı (50 bağımsız oturum, p95 medyanı eski 90,57 ms / yeni 42,57 ms, hata %0). T-FILE-04/05'te Moodle lab ortamı hata ayıklama açıkken reddi HTTP 500 gösterir; WBS-5 koşusu debug kapalı yapıldı.

## 4. Silme, çöp ve temizlik

### Eskide

`stored_file::delete()` kaydı veritabanından kalıcı siler, ardından içerik başka kayıtça kullanılmıyorsa `filedir`'den `trashdir`'e taşır ([`stored_file.php:364-404`][m-delete]). Geri alma yoktur. Cron taslak alanlarını oluşturulma zamanına göre 4 gün sonra siler ([`file_storage.php:2261-2278`][m-draftcron]); son etkinlik dikkate alınmaz (FILE-BUG-02). `file_system_filedir::cron()` çöp klasörünü dosyaların yaşına bakmadan toptan boşaltır ([`file_system_filedir.php:326-333`][m-trashcron]) (FILE-BUG-03).

**FILE-BUG-03 ve 04, 26.12.2026.** [Ek saklama ve yeniden kullanım deneyi](../../ortam/testler/karsilastirma/evidence/file-retention-reuse/README.md) eski dosya sistemi temizliğini ve kontrollü yeniden kullanım sırasını gösterir. Yeni sistemde dört PostgreSQL testi geçti.

**T-FILE-08, 26.12.2026.** [Yeni koşu ve önceki kayıtla farkı](../../ortam/testler/karsilastirma/evidence/t-file-08/2026-12-26/tablo.md) kök oluşturma zamanı ile son etkinlik ayrımını doğruladı. Geçici dizin temizliği üç taslağı da bıraktı. Gerçek Moodle taslak temizliği beş günlük aktif taslağı da kaldırdı. Yeni sistemde aktif taslak korundu, yalnız 96 saatten uzun süredir etkin olmayan taslak silindi.

### Yolu

İrem silmeyi yumuşak silme olarak yazdı (PR #29): kayıt `DeletedAt` ile çöpe düşer, son kayıt silinince içerik `OrphanedAt` ile işaretlenir. Fatma Zehra temizlik görevini ve BUG-02/03/04 düzeltmelerini yazdı (PR #40). İrem silme yolunu içerik özeti kilidine bağladı (PR #74). Seray `course.deleted` olayında dersin dosyalarını çöpe taşıyan uzantıyı yazdı (PR #50); kalıcı silme temizlik görevinde kalır. Seray çöp kutusu ve geri alma uçlarını yazdı (PR #126, WBS-4 §6): Moodle'da kullanıcının çöpteki dosyayı geri alacağı yol yoktu, WBS-2 §3.6.4'teki `restore` ve `410 restore_expired` tasarımına göre eklendi. Seray çöp kutusu sayfasını (`/courses/{id}/files/trash`, PR #166) ve iki ucun CSRF korumasını doğrulayan testleri (PR #192) ekledi.

### Yenide

`DELETE /api/v1/files/{id}` → `FileService.SoftDeleteAsync`. `FileMaintenanceService.RunAsync` sırası taslak → çöp → içerik; tek çalıştırma `pg_try_advisory_lock` ile sağlanır. Taslak süresi son etkinlikten (`LastActivityAt`, varsayılan 96 saat), çöp süresi çöpe atılma anından (`DeletedAt`, varsayılan 24 saat) sayılır. Sahipsiz içerik silinmeden önce `file_blob` satırı `FOR UPDATE` ile kilitlenip kullanım yeniden denetlenir, disk silmesi commit sonrasıdır. `FileCleanupWorker` görevi aralıklı çalıştırır, `POST /api/v1/admin/file-maintenance/run` elle tetikler. `FileCourseDeletedExtension` silinen dersin `course` bileşeni dosyalarını çöpe taşır; tekrar iletimde yalnız `DeletedAt = null` kayıtları işler. `GET /api/v1/file-areas/{contextId}/{component}/{area}/{itemId}/trash` bekleme süresi dolmamış çöpü listeler (aynı ad etkinse önerilen yeni ad döner); `POST /api/v1/files/{id}/restore` kaydı geri alır. Aynı adda etkin dosya varsa `409 file_name_conflict` (istekte yeni ad verilebilir), süre dolmuşsa `410 restore_expired`, kota aşılıyorsa `quota_exceeded`, yetkisiz kullanıcıya `404` döner. Geri alma kayıt satırını `FOR UPDATE` ile, içeriği yükleme ve silmeyle aynı içerik özeti kilidiyle kilitler ve `file_blob.OrphanedAt`'i temizler. [Bakım][n-maint] · [Geri alma][n-trash] · [Kurallar][n-retention] · [Ders silme][n-coursedeleted]

### Kanıt

FILE-FR-05, 12; FILE-BR-04, 05, 13, 14; FILE-BUG-02, 03, 04; CRS-FR-05. `FileMaintenanceTests`, `FileRetentionRulesTests`, `FileDeleteBlobLockTests`, `FileCourseDeletedTests`, `FileCourseCleanupTransactionTests`, `FileTrashRulesTests` (13), `FileTrashEndpointTests` (7), `FileTrashBlazorTests` (17), `FileCsrfProtectionTests` (4), Playwright çöp kutusu senaryosu (CI `e2e`) (Kaynak testi; geri alma testlerinin 06.12.2026 koşusu WBS-4 §6.4'te, Tarihsel). Geri alma için WBS-5 karşılaştırması yok (Moodle'da karşılığı yok). **WBS-5:** T-FILE-06, 07 Aynı; T-FILE-08 **Düzeldi** (Moodle 5 günlük ama yeni kullanılmış taslağı sildi, yeni sistem korudu). T-FILE-07'nin "Aynı" kararı paylaşılan içerik içindir; çöp saklama süresi farkı ayrıca açıktır.

## 5. Kullanıcı kotası

### Eskide

`file_get_user_used_space()` kullanıcının taslak dışı dosyalarını `(contenthash, filename)` çiftine göre tekilleştirerek toplar ([`filelib.php:639-651`][m-quota]); aynı dosya iki klasörde bir kez sayılır (FILE-BUG-01). Sınır `userquota` site ayarıdır.

### Yolu

İrem kota hesabını `IFileService`'e ekledi (PR #29). Tekilleştirme bilinçli olarak kaldırıldı: her kayıt sayılır.

### Yenide

`GET /api/v1/users/me/quota` → `FileService.GetQuotaAsync`. Sınır `FileSetting.UserQuotaBytes` (varsayılan 100 MiB, 0 = sınırsız). Aşan yükleme reddedilir, veritabanı ve disk değişmez.

### Kanıt

FILE-FR-09, FILE-BR-10, FILE-BUG-01. **WBS-5:** [T-FILE-10, 26.12 tekrarı](../../ortam/testler/karsilastirma/evidence/t-file-10/2026-12-26/tablo.md) **Düzeldi** (iki klasörde aynı 600 KiB dosya: Moodle 614.400, yeni sistem 1.228.800 bayt saydı).

## 6. Ders dosyaları ve yönetici ayarları

### Eskide

Ders dosya alanı ders bağlamında yönetilir; okuma ve yönetim farklı yetkilerdir (`files/index.php`, WBS-1 §4.6). Boyut ve kota site ayarlarıdır.

### Yolu

Fatma Zehra ders dosya politikası, dosya yöneticisi bileşeni, ders dosyaları ve yönetici ayarları sayfalarını yazdı (PR #40).

### Yenide

`CourseFilePolicy` alan `(courseId, "course", "files", 0)` için okumayı EditingTeacher, Teacher ve görünür derste Student'a, yazmayı yalnız EditingTeacher'a verir. Sayfalar: `/courses/{courseId}/files` (`CourseFiles.razor`), `/admin/files` (`AdminFileSettings.razor`). `GET/PUT /api/v1/admin/file-settings` en büyük dosya, kota, taslak ve çöp sürelerini yönetir. [Politika][n-coursepolicy]

### Kanıt

FILE-FR-13. **WBS-5:** T-FILE-05 Aynı (öğretmen yönetebildi, öğrenci yönetemedi).

## Kapsam sınırları ve açık değerlendirmeler

| Moodle davranışı | Yeni sistem karşılığı / sınır |
| --- | --- |
| Silinen dosya kaydı geri gelmez; içerik `trashdir`'den elle kurtarılabilir | Kayıt çöpte `TrashRetentionHours` boyunca durur; kullanıcı çöpü listeleyip geri alabilir (PR #126). Aynı ad çakışmasında `409`, süre dolunca `410`. Yeni işlev (Y), WBS-5'te karşılaştırılamaz |
| Taslak kaydetmeden sonra kalır, 4 gün sonra cron siler | Kaydetme taslaktaki dosya kayıtlarını hedefe taşır (T-FILE-02 Fark); Zehra tarafından yazılı olarak **bilinçli tasarım farkı kabul edildi** (08.12.2026) |
| Geçersiz karakterli ad temizlenip kaydedilir | Reddedilir (T-FILE-12 Fark) |
| Çok sayıda depo eklentisi (sunucu dosyaları, URL, bulut) | Yalnız bilgisayardan yükleme |
| Takma ad (reference/alias), `files_reference` | Yok; `FileEntry.ReferenceId` yer tutucu |
| `after_file_deleted` eklenti geri çağrısı | Karşılığı yok; modüller arası temizlik CRS olaylarıyla (`course.deleted`) yapılır |
| Önizleme, küçük resim | Yok |
| SHA-1 içerik özeti | SHA-256; Moodle dosyalarının aktarımı Aslı Ceren'in kapsamında (WBS-4 §5, PR #105 taslak), aktarımda yeniden özetleme |
| Yükleme ile temizlik yarışı (FILE-BUG-04) | Yükleme ve silme içerik özeti anahtarlı `pg_advisory_xact_lock`, temizlik aynı anahtarda kilit ve `file_blob` `FOR UPDATE` kullanır ([izlenebilirlik](../izlenebilirlik.md), ASG/FILE ortak kilit takibi). **Ekip kabul kararı (26.12.2026):** İrem Nur Yavuz ve Aslı Ceren Can bu protokolü mevcut hâliyle kabul etti; yüklemede ek `file_blob` `FOR UPDATE` gerekmez. Gerekçe: yükleme, silme ve temizlik aynı içerik anahtarını kilitler; `file_blob` satırı henüz yokken satır kilidi alınamaz, danışma kilidi alınabilir. Aslı Ceren Can yarış ve bakım testlerinin 19/19 geçtiğini bildirdi. Kaynak: ekip sohbeti, Seray aktardı; GitHub incelemesi değildir |
| Moodle lab'ında yetki reddi HTTP 500 (debug açık) | Ortam ayarıdır; WBS-5'te debug kapalı koşuldu |

## YZ kullanımı ve doğrulanabilir insan katkısı

Tüm FILE kodu YZ ile üretildi (hoca kararı, 18.11.2026: elle yazım yok). Seray'ın işleri Claude Code (Sonnet 5.5 ve Opus 5.5) ile: veri modeli ve arayüzler (PR #27), depo (PR #35), eşzamanlı yazım düzeltmesi (PR #39), `course.deleted` uzantısı (PR #50), çöp kutusu ve geri alma (PR #126), eski Moodle'da T-FILE-01–16 koşuları (PR #36, #37). Ayrıntı ve süreler: [yz-kaydi-seray.md](../yz-kaydi-seray.md) §1, §4, §5, §7, §8; [WBS-3 §2.1](../WBS-3-gelistirme.md). İrem (PR #29, #54, #74), Aslı Ceren (PR #42, #51, #52) ve Fatma Zehra (PR #40) kayıtları WBS-3 §2.2, §2.4, §2.5'tedir. WBS-5 FILE karşılaştırması Codex ile yapıldı (WBS-5 §6).

Doğrulanabilir insan katkıları: commit ve PR'lar ekip üyelerince açıldı ve birleştirildi; T-FILE-02 beklenen sonucunun yanlış olduğu ve sonucun "beklenenden farklı" yazılması kararı (yz-kaydi-seray §4); SHA-256 ve aktarımda yeniden özetleme ekip kararı. Kod satırı düzeyinde insan düzeltmesi kaydı yok. Süreler yalnız YZ kayıtlarındaki kadardır; bu belge için ölçülmedi.

## T-FILE-02 ve T-FILE-12

**08.12.2026 — Aslı Ceren; durum: bilinçli tasarım farkı olarak kesin kabul edildi.** Kullanıcı, Zehra’nın T-FILE-02 ve T-FILE-12 için yazılı kesin kabulünü iletti. Bu kayıt GitHub review’ına veya belge merge’inden türetilen bir kabule dayanmaz; GitHub onay bağlantısı uydurulmaz. 07.12.2026’da `71938ed` tabanında hazırlanan gerekçeler artık kabul edilmiş tasarım farklarını açıklar. WBS-5’in gözlemsel **Fark** sonuçları, ölçüm revizyonları, sayısal oranlar ve ham kanıtları değiştirilmez; davranışlar “Aynı” veya yeni testte “Geçti” yapılmaz.

### T-FILE-02 — Kalıcı kaydetmede taslak dosyalarının taşınması

- **Gereksinim ve fark:** [WBS-1 §4.6](../WBS-1-analiz.md) FILE-FR-02 kalıcı alanda dosyanın bulunmasını ister; T-FILE-02 bekleneni ayrıca taslağın temizlenmesini söyler. Moodle `file_save_draft_area_files()` kalıcı kopya oluştururken taslak dosyayı tutar. [WBS-2 §3.6](../WBS-2-tasarim.md) taslaktan kalıcı alana geçişi tanımlar; kopyala/taşı farkı için açık kabul değildir.
- **Mevcut kod:** [FileService.CommitAsync](../../src/Moodle.Infrastructure/Files/FileService.cs) sahibini ve hedef yazma yetkisini denetler; aynı `FileEntry` kayıtlarının ContextId/Component/Area/ItemId alanlarını hedefe çevirip transaction içinde kaydeder. Taslak dosya listesi boşalır; `FileDraft` metadata satırı silinmez, LastActivityAt güncellenir. İçerik blobunun silindiği veya taslak kimliğinin iptal edildiği ileri sürülmez.
- **Kabul edilen gerekçe:** Tek dosya kaydının kalıcı alana geçirilmesi mevcut sahiplik/politika ve içerik adresli depo mimarisiyle uyumludur; kalıcı kayıt koşulu sağlanır, aynı dosyanın ayrıca taslak kaydı olarak tutulması gerekmez. Bu gerekçe yeni bir API veya depolama özelliği gerektirmez.
- **Bedel ve karar sınırı:** Aynı taslaktan tekrar kopyalama, kayıttan sonra taslak dosyayı düzenleme ve aynı taslakla yeniden commit etme Moodle ile eşdeğer değildir. Boşalan taslağın `replace=true` ile yeniden commit edilmesinin hedefteki eski kayıtları soft-delete edebilmesi mevcut koddaki bir sınırdır; bu not idempotent tekrar garantisi vermez. Zehra’nın yazılı kesin kabulüyle bu sadeleştirme bilinçli tasarım farkı olarak kapatılmıştır. Bu kabul, taslağın yeniden kullanılabildiği veya tekrar commit işleminin idempotent olduğu garantisi vermez.
- **Gerçek kanıt:** [05.12.2026 ham kayıt](../../ortam/testler/karsilastirma/evidence/t-file-02/kayit.json) ve [tablo](../../ortam/testler/karsilastirma/evidence/t-file-02/tablo.md): iki sistemde permanent_exists=true; Moodle draft_retained=true, yeni sistem false. Yeni sistemde gerçek commit HTTP200’dür; dış gözlemdeki HTTP201 temiz yükleme adımına aittir. [Commit_moves_draft_files_to_target_area](../../tests/Moodle.IntegrationTests/FileEndpointTests.cs) mevcut kaynak testidir; tek başına yeni koşu veya tekrar commit kabulü değildir.

### T-FILE-12 — Geçersiz dosya adını temizleme yerine reddetme

- **Gereksinim ve fark:** [WBS-1 §4.6](../WBS-1-analiz.md) FILE-FR-10 anlaşılır ret/5xx olmamasını, FILE-BR-06 ise Moodle `PARAM_FILE` temizliğini tanımlar; T-FILE-12 ad hatası **veya** temizlenmiş ada izin verir. Ret yaklaşımı FR-10 ve senaryo beklenenine uyumludur, fakat BR-06 temizleme davranışını birebir korumaz.
- **Mevcut kod:** [UploadValidation.Name](../../src/Moodle.Application/Files/UploadValidation.cs) geçersiz karakter, kontrol karakteri, yol ve 255 karakter sınırını denetleyip HTTP400/invalid_name verir; adı değiştirmez. [DraftUploadService.AddAsync](../../src/Moodle.Infrastructure/Files/DraftUploadService.cs) bu kontrolü karantina/depo yazımından önce çağırır.
- **Kabul edilen gerekçe:** Kullanıcının verdiği adı sessiz değiştirmemek, yol/işletim sistemi karakterlerini açıkça reddetmek ve düz dosya adı sözleşmesini korumak mevcut mimariye uygundur. Kullanıcı adı düzelterek yeniden gönderebilir. Bu davranış tüm güvenlik risklerinin çözüldüğü veya otomatik ad temizliğinin eşdeğeri olduğu anlamına gelmez.
- **Bedel ve karar sınırı:** Moodle’ın otomatik temizleyerek kabul ettiği bazı adlar artık kullanıcı düzeltmesi gerektirir. BR-06 ile uyumluluk istisnası ve kullanıcı deneyimi Zehra’nın yazılı kesin kabulüyle kabul edilmiştir. Uzun adın iki sistemde de reddedilmesi bu farkı ortadan kaldırmaz.
- **Gerçek kanıt:** [05.12.2026 ham kayıt](../../ortam/testler/karsilastirma/evidence/t-file-12/kayit.json) ve [tablo](../../ortam/testler/karsilastirma/evidence/t-file-12/tablo.md): uzun ad iki tarafta reddedildi; `a<b>:c*|d.txt` Moodle’da `abc*d.txt` oldu, yenide HTTP400/invalid_name ile reddedildi; 5xx yok. Dış kayıttaki HTTP201 ret yanıtı değildir, temiz yükleme adımıdır. [UploadValidationTests](../../tests/Moodle.UnitTests/UploadValidationTests.cs) ad/uzunluk testlerini içerir; burada yeniden çalıştırılmış sayılmaz.

**Tarihsel sonuçlar korunur:** 05.12.2026 WBS-5 uygulama sürümü `558a2ff0b6f8bcd0d652b36177fa0bc4fd9edb35`, Moodle `cfe123f26fc7071981fe949cb16cd5a08a8234f1`; iki senaryo da **Fark**; FILE toplamı12 Aynı/2 Düzeldi/2 Fark. Tarihsel61/61 entegrasyon ve78/78 birim kayıtları yeni main koşusu veya ekip onayı değildir. `FileService.cs` ve `UploadValidation.cs`, ölçülen `558a2ff` ile bu inceleme tabanı arasında byte olarak aynı bulundu; bu, güncel sistemin yeniden test edildiği anlamına gelmez. Bu görevde uygulama/test kodu ve WBS-5 ham veri/sonuçları değiştirilmedi; yalnız belge/bağlantı/bütünlük kontrolleri yapıldı. #105 kapsam dışıdır.

## WBS-5 karşılaştırma durumu

- **Eski sistem gözlemleri:** T-FILE-01–16, 19.11.2026, Moodle 5.3.1 (Tarihsel; WBS-1 §4.6.10). FILE-BUG-01, 02, 03 testle doğrulandı; BUG-04 kod incelemesiyle.
- **Yeni sistem kanıtı:** WBS-3 geliştirme testleri (Tarihsel) ve WBS-5 koşusundaki ek regresyon (61/61 entegrasyon, 78/78 birim; WBS-5 §6.3).
- **WBS-5 tamamlandı (05.12.2026, `558a2ff`):** 16 senaryoda 12 Aynı, 2 Düzeldi etiketi (08, 10), 2 Fark (T-FILE-02, 12), 0 Bekliyor. T-FILE-08 için geçerli kanıt 26.12 tekrarındadır. [WBS-5 §6](../WBS-5-karsilastirmali-test.md#6-file-karşılaştırmalı-testleri-aslı-ceren)

## Gereksinim, kaynak, uygulama ve test eşleme tablosu

| Gereksinim / konu | Eski kaynak ve veri | Yeni uygulama ve veri | Test eşlemesi | Doğrulanmış sonuç / açık nokta |
| --- | --- | --- | --- | --- |
| FILE-FR-06, BR-01, 03, NFR-02; §1 | [[m-contentdir]], [[m-removable]], `files` | [[n-store]], `file_blob` | `LocalDiskFileStoreTests`, `FilesPostgresTests`; T-FILE-07, 16 | WBS-5 Aynı |
| FILE-FR-01, 07, 08, 10, 11; BR-06–09, 12; §2 | [[m-upload]], [[m-draftfile]] | [[n-upload]], [[n-draft-api]] | `FileUploadV2Tests`, `VirusScannerTests`; T-FILE-01, 09, 11–14 | WBS-5 Aynı; T-FILE-12 Fark |
| FILE-FR-02, 03, 04; BR-11, 12; NFR-01; §3 | [[m-savedraft]], [[m-pluginfile]] | [[n-service]], [[n-file-api]] | `FileEndpointTests`; T-FILE-02–04, 15 | WBS-5 Aynı; T-FILE-02 Fark |
| FILE-FR-05, 12; BR-04, 05, 13, 14; BUG-02–04; §4 | [[m-delete]], [[m-draftcron]], [[m-trashcron]] | [[n-maint]], [[n-retention]], [[n-coursedeleted]], [[n-trash]] | `FileMaintenanceTests`, `FileCourseDeletedTests`; T-FILE-06–08 | WBS-5 Aynı; T-FILE-08 Düzeldi; geri alma yeni işlev (`FileTrashEndpointTests`, WBS-5 yok) |
| FILE-FR-09, BR-10, BUG-01; §5 | [[m-quota]] | [[n-service]] (`GetQuotaAsync`) | T-FILE-10 | WBS-5 Düzeldi |
| FILE-FR-13; §6 | `files/index.php` (WBS-1 §4.6) | [[n-coursepolicy]], `CourseFiles.razor` | T-FILE-05 | WBS-5 Aynı |

**YZ çalışma kaydı (06.12.2026):** Claude Code (Claude Opus 5.5) ile izlenebilirlik, WBS-1/3/5 FILE bölümleri ve kod okunarak derlendi; Moodle satırları sabit revizyondan yeniden okundu. Build ve test çalıştırılmadı. Süre ölçülmedi. Aynı gün geri alma (#126) main'e girince ilgili satırlar güncellendi.

[m-files]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/db/install.xml#L2656
[m-contentdir]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/filestorage/file_system_filedir.php#L185-L190
[m-removable]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/filestorage/file_system.php#L226-L243
[m-trashcron]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/filestorage/file_system_filedir.php#L326-L333
[m-draftcron]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/filestorage/file_storage.php#L2261-L2278
[m-delete]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/filestorage/stored_file.php#L364-L404
[m-upload]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/repository/upload/lib.php#L81
[m-upload-name]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/repository/upload/lib.php#L148-L152
[m-upload-av]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/repository/upload/lib.php#L202
[m-upload-unused]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/repository/upload/lib.php#L237-L245
[m-draftfile]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/draftfile.php#L33-L36
[m-savedraft]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/filelib.php#L1066
[m-pluginfile]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/filelib.php#L4443
[m-quota]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/filelib.php#L639-L651
[n-store]: ../../src/Moodle.Infrastructure/Files/LocalDiskFileStore.cs
[n-entities]: ../../src/Moodle.Domain/Files/FileEntities.cs
[n-consistency]: ../../src/Moodle.Infrastructure/Files/FileConsistency.cs
[n-upload]: ../../src/Moodle.Infrastructure/Files/DraftUploadService.cs
[n-draft-api]: ../../src/Moodle.Api/Files/DraftEndpoints.cs
[n-file-api]: ../../src/Moodle.Api/Files/FileEndpoints.cs
[n-service]: ../../src/Moodle.Infrastructure/Files/FileService.cs
[n-maint]: ../../src/Moodle.Infrastructure/Files/FileMaintenanceService.cs
[n-retention]: ../../src/Moodle.Application/Files/FileRetentionRules.cs
[n-coursedeleted]: ../../src/Moodle.Infrastructure/Files/FileCourseDeletedExtension.cs
[n-trash]: ../../src/Moodle.Infrastructure/Files/FileTrashService.cs
[n-coursepolicy]: ../../src/Moodle.Infrastructure/Files/CourseFilePolicy.cs
[t-store]: ../../tests/Moodle.UnitTests/LocalDiskFileStoreTests.cs

## 08.12.2026 — Onaylı WBS-4 kayıpsız arşiv (Aslı Ceren)

D13: yeni sistemde karşılığı olmayan stamps/resource/draft 6 dosya ve 3 dizin metadata arşivlendi. Özgünmetadata+MoodleSHA1 ve içerik korundu; 6 dosyaSHA1/SHA256/size, 5 benzersiz blob mutabakatı geçti. Bunlar canlı teslim alanına çevrilmedi; gerçek ASGsubmission_files 0 ve canlı file_entry/blob 0 doğru sonuçtur. Arşiv özel Linux operatör 0700/0600 erişimlidir, uygulamadan erişim verilmez. #142 T-FILE-02/12 tasarım farkları 08.12.2026’da kullanıcı tarafından iletilen Zehra’nın yazılı kesin kabulüyle kapatıldı; WBS-5 Fark sonuçları değişmedi.

[Gerçek sayı/konum/biçim/erişim ve kesinti kanıtları](../../ortam/testler/asg-grd/aktarim-gercek/APPROVED-ARCHIVE.md). Ana arşiv `coverage/wbs4-approved-archive-accepted-private/archive/1c5d10f3def77f498590208703ef32d7bb7feeb7eb11a41bd9a6a73bd85140b4`; format `ceren-asg-archive-v1`, UTF-8 JSON+SHA256 blobs, 11 dosya/171.614 byte. Zehra/Sinem yazılı ekip kararı kullanıcı tarafından iletildi; GitHub review uydurulmadı. Gerçekdry/ilk/tekrar/backfill-tekrar exit 0; iki gerçek süreç öldürme exit 137 sonrası aynı hedef/arşiv ile devam başarılı; 499 kaynak tablo aynı. Önceki “arşiv uygulanmadı” kayıtları tarihseldir. Bu izole kaynak kabulüdür, kurum üretim cutover veya arşivlenen davranışların ürün desteği değildir. Aktif YZ/insan eforu Ölçülmedi.
