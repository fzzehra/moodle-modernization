# WBS-3 Aslı Ceren son takip — 02.12.2026

## Kapsam ve taban

Temiz `main` üzerinde `git fetch origin` ve `git pull --ff-only origin main` uygulandı. Taban: `9b99f11a91f2d48601e374cb73ac44d7f6a6e108`. Çalışma branch'i: `ceren/wbs3-final-followup`. Yalnız WBS-3 kayıtları ve doğrudan ASG/FILE takip açıklaması değiştirildi. Üretim kodu, şema, test kodu ve WBS-4–7/arayüz kapsamına geçilmedi. İlk inceleme tesliminde commit/push/PR yapılmadı; sonraki kullanıcı onayıyla bu üç belge ayrı commit ve PR olarak sunulur.

## Kapanan bağımlılıklar

- PR #42: gerçek AUTH, yükleme/doğrulama/tarama ve dosyalı teslim.
- PR #51 (`a28cdb5`): CRS silme olaylarıyla ASG/GRD temizliği ve FILE süreçler arası regresyonları.
- PR #52 (`a7eb58e`, merge `129235f`): `CourseSection`, `ICourseSectionQuery`, `CourseSectionService`, `20261121210130_CourseSections` migration'ı, gerçek bölüm aidiyeti ve seed; `CapabilityRules` dosya yeteneği, yapılandırmalı SiteAdmin ve Playwright A/B kabulü.
- Ortak FILE yöneticisi PR #40 ile mevcut; §2.4'te eski bekleme açıklamaları tarihsel olarak etiketlendi. Diğer üyelerin tarihsel bölümleri değiştirilmedi.
- 22.11.2026 tarihli 1008 .NET / 54 JS / 9 Playwright sonucu tarihsel teslim kanıtıdır; bu takipte tam paket yeniden koşulduğu iddia edilmez.

## YZ eforunun doğrulanabilen sınırı

`docs/asg-wbs3/YZ-SURE-KANITI.json` içindeki ASG/FILE kapsamına ait 26 turn_id, eski yerel `rollout-2026-11-17T13-22-51-01a1e907-e592-7480-acb5-dd8f820e38f8.jsonl` dosyasındaki `event_msg/task_complete` kayıtlarıyla yeniden eşleştirildi. Kimliğe göre tekilleştirilmiş 26 kaydın duration_ms toplamı **19.156.067 ms = 5:19:16.067**; eski JSON ile eşleşir. Yalnız bu kesit incelendi; sonradan büyümüş oturum dosyasının tamamına aynı hash veya eksiksizlik iddiası yapılmaz. Ham konuşmalar/parolalar repository'ye kopyalanmadı.

Bu toplam işlem süresidir: araç/test/onay beklemelerini içerebilir. Aktif model veya insan eforunu ve §1.4 / FILE yükleme §2.4 / ASG dosyalı teslim §2.4 dağılımını doğrulamaz. Bu nedenle üç efor satırı “Doğrulanamadı” olarak açıklandı; ortak toplam hiçbir satıra atanmadı. Kayıt boşluğu sıfır kabul edilmedi; araç dışı süre veya commit aralıklarından saat türetilmedi. Hata ve düzeltme anlatıları YZ-KAYDI'nda mevcut; kapsam bazında tekilleştirilmiş hata/bağımsız insan inceleme sayısı yoktur. 05.12.2026 tarihinde Fatma Zehra ortak SLOC/test satırı/COCOMO hesabını 47a4105 tabanında tamamladı; bu takipte sayısal değerler ve yöntem aynen korundu. Bugünkü test süresi geçmiş geliştirme eforuna eklenmedi.

## Yükleme–temizlik kilidi ve teknik tarif farkı

Kaynaklar: `src/Moodle.Infrastructure/Files/DraftUploadService.cs`, `FileMaintenanceService.cs`, `FileService.cs`; `tests/Moodle.IntegrationTests/FileCrossProcessTests.cs`, `tests/Moodle.FileConcurrencyProbe/Program.cs`.

1. Yükleme SHA-256 baytlarının ilk sekiz baytını `BinaryPrimitives.ReadInt64BigEndian` ile bigint anahtara dönüştürür. `pg_advisory_xact_lock` blob sorgusu ve fiziksel yazmadan önce alınır; işlem sonuna kadar tutulur.
2. Temizlik aynı anahtarda `pg_advisory_lock` alır. Bu oturum kilidi DB transaction'ı onaylandıktan sonraki fiziksel silmeyi de kapsar; finally içinde iptalden bağımsız serbest bırakılır.
3. Temizlik ayrıca `file_blob` satırını `FOR UPDATE` ile kilitler; `OrphanedAt`, bekleme süresi ve etkin/çöpteki bütün referansları aynı transaction içinde yeniden denetler. Yeni blob için henüz satır bulunmadığında ve commit sonrası disk silinirken yalnız satır kilidi yeterli koruma sağlamaz; ortak advisory protokolü bu aralıkları da kapsar.
4. `FileService.AddToDraftAsync` yüklemeyi `DraftUploadService`'e devreder. İrem PR #54 (`f45ec72`) çağrılmayan `EnsureBlobRowAsync` metodunu kaldırmıştır. Eski metoda yeniden kilit eklenmesi gerekmez.
5. Ayrı .NET süreçleri, ayrı Npgsql bağlantıları ve ortak fiziksel depo kullanan testler PostgreSQL kilit beklemesini gözler; son etkin kayıt/blob ve fiziksel byte eşitliğini denetler. Aynı süreçteki SemaphoreSlim bu testi tek başına karşılayamaz.

**Teknik değerlendirme:** Mevcut yükleme–temizlik protokolü incelenen yollar için yeterli; üretim değişikliği yapılmadı. Bu, bütün olası dosya yarışları veya bağlantı kopması/commit belirsizliği için eksiksiz garanti iddiası değildir. Protokole katılan yazıcıların aynı PostgreSQL kilit alanını ve içerik anahtarını kullanması gerekir.

**Kilit kararı kapandı.** [Kabul ve dayanak](#file-kilit-kararı) aşağıdadır. İzlenebilirlikte başkasına ait FILE-BUG-04 satırı değiştirilmedi; ASG kapsamındaki takip notuyla eski açık-yarış ifadesi açıklığa kavuşturuldu.

## Tarihsel testler — 02.12.2026

- Windows .NET SDK 10.0.403 ile Release derlendi; UNC üzerindeki DLL yükleme Windows Uygulama Denetimi (0x800711C7) tarafından engellendi. Test başarı sonucu değildir.
- İlk Windows Docker mount denemesinde kaynak proje bulunamadı (MSB1009); testler başlamadı. WSL mutlak yoluyla tekrarlandı.
- Docker Desktop başlatıldı. Linux SDK 10.0 konteynerine kaynak salt okunur bağlandı; kaynak `/tmp/work` içine kopyalandı. Testcontainers PostgreSQL 17 ve Docker socket kullanıldı; canlı uygulama veritabanına bağlanılmadı.
- `FileCrossProcessTests`: **6 başarılı, 0 başarısız, 0 atlanan**, yaklaşık 18 saniye. Her iki sıra × başarı/hata/iptal, rollback/yeniden deneme ve fiziksel içerik denetimi. TRX: `coverage/wbs3-followup/_ccf49a38a7df_2026-12-02_12_54_04_net10.0.trx` (ignored yerel kanıt).
- `AssignmentServiceTests`, `UploadValidationTests`, `FileRetentionRulesTests`: **63 başarılı, 0 başarısız, 0 atlanan**, 278 ms; `coverage/wbs3-followup/unit-linux.trx`.
- `FileUploadV2Tests`, `CourseSectionIntegrationTests`, `FileMaintenanceTests`: **33 başarılı, 0 başarısız, 0 atlanan**, yaklaşık 8 saniye; `coverage/wbs3-followup/related-linux.trx`.
- Toplam seçili test: **102 başarılı, 0 başarısız, 0 atlanan**. Birim derlemesinde mevcut `LocalDiskFileStoreTests.cs:36` için xUnit2031 uyarısı görüldü; bu takipte test koduna dokunulmadı.
- Yeniden üretim: SDK konteynerinde `dotnet test tests/Moodle.IntegrationTests/Moodle.IntegrationTests.csproj -c Release --filter FullyQualifiedName~FileCrossProcessTests`; diğer iki koşuda yukarıdaki sınıflar `FullyQualifiedName~...` filtreleriyle `|` kullanılarak seçildi. Yerel ignored çalıştırıcı: `coverage/wbs3-followup/related.sh`.

Tam Playwright, gerçek ClamAV ve tam regresyon bu belge takibinde yeniden çalıştırılmadı.

## Son kontrol ve açık işler

`git diff` incelendi; değişiklikler yalnız WBS-3 §1.4/§2.4/§3, ASG izlenebilirlik takip notu ve bu rapordadır. Diğer üyelerin tablo satırları değiştirilmedi. `git diff --check` geçti. Yeni rapor da boşluk/yerel Markdown bağlantıları açısından kontrol edildi.

Aktif YZ eforu ve üç kapsam arasındaki süre dağılımı halen doğrulanamıyor. Ortak satır sayımı/COCOMO #81 ile ve FILE-BUG-04 silme takibi #74 ile güncellendi; bu işleri tekrar yapmak gerekmiyor. Aktif efor kaydı hâlâ eksik.

Önerilen commit: `docs(asg-file): finalize WBS-3 follow-up and verify shared content locking`

## Güncel uzlaştırma — 05.12.2026

İnceleme tabanı: `8f2502322bfa473f168e70599eefdefa12e7bc20`. Yalnız merge edilmiş main çalışmaları alındı; açık #60/#90/#91 dalları birleştirilmedi. Fatma Zehra'nın tablo başlıkları, test satırları, SLOC/COCOMO değerleri ve hesap yöntemi korunur. ASG ödev/teslim 703/1.176 satır ve 252,0 saat tahmin; FILE yükleme/antivirüs 286/1.000 ve 98,0; ASG dosyalı teslim 409/549 ve 142,7. Bunlar geçmiş tabanlı tahminlerdir; aktif efor değildir. Yeni doğrulanabilir aktif süre bulunmadı.

### Güncel yükleme, temizlik ve silme protokolü

- **Yükleme:** `DraftUploadService.AddAsync` taslak satırını `FOR UPDATE` ile kilitler; içerik SHA-256 anahtarında transaction advisory kilidi blob sorgusu/fiziksel yazma öncesinde alınır. Taslak kilidi ile blob satır kilidi aynı şey değildir. İçerik kilidi transaction sonuna kadar tutulur.
- **Temizlik:** `FileMaintenanceService.PurgeOrphanedBlobsAsync` aynı içerik anahtarında session advisory kilidi alır. `TryDeleteBlobRowAsync` blob satırını ayrıca `FOR UPDATE` ile kilitler; zaman/kullanım kontrolünü tekrarlar. Advisory kilit DB commit'inden sonraki fiziksel silmeyi de kapsar ve finally içinde iptalden bağımsız bırakılır.
- **Silme:** İrem'in merge edilmiş [PR #74](https://github.com/fzzehra/moodle-modernization/pull/74), `FileService.SoftDeleteAsync` içine aynı anahtarda `pg_advisory_xact_lock` ekledi. `DeleteAsync`, `DeleteFromDraftAsync` ve `CommitAsync` replace yolu açık transaction içinde SaveChanges/commit yapar. Son etkin referans silinince OrphanedAt işaretlenir; mantıksal silme anında disk silinmez. Bu, 02.12 yükleme/temizlik denetiminden sonra eklenen ayrı korumadır.
- **Yarış sınırı:** Henüz blob satırı yokken veya DB commit'i ile disk silme arasında yalnız `FOR UPDATE` yeterli değildir; aynı anahtardaki advisory protokolü bu aralığı kapsar. Protokole katılmayan yazıcılar için garanti verilmez. Disk silme başarısız olursa DB satırı geri gelmez; kayıtsız fiziksel içerik kalabilir ve hata raporlanır. DB/disk arasında dağıtık ACID iddiası yoktur.

**Ekip kararı:** #74'ün merge edilmesi protokolün başka ekip üyesince kullanıldığının kanıtıdır. #59/#60 incelemelerinde açık insan onayı/karar kaydı bulunmadı. Sonraki kabul beyanları aşağıda kayıtlıdır.

### Yeni hedefli test koşusu — 05.12.2026

Uygulama/test tabanı `8f2502322bfa473f168e70599eefdefa12e7bc20` + yalnız belge uzlaştırması. Linux SDK 10.0 Docker konteynerinde kaynak salt okunur bağlandı ve /tmp/work kopyasında Release derlendi. Docker socket + Testcontainers PostgreSQL 17 kullanıldı; mevcut uygulama DB/ölçüm volume'ları kullanılmadı. Test sonuçları bu koşuya aittir; 02.12 tarihli 102 sonuçla birleştirilmez.

- integration: 40 başarılı, 0 başarısız, 0 çalıştırılmayan. TRX: `coverage/wbs3-reconcile/integration.trx` (ignored). SHA-256: `39d80a4a0dcca6e8f61f92b03208d0105de6764c628d24561088191b0bba61d2`.
- unit: 63 başarılı, 0 başarısız, 0 çalıştırılmayan. TRX: `coverage/wbs3-reconcile/unit.trx` (ignored). SHA-256: `7530106a968303e9955863ef61b7c0527e46dcfa1678c5f41c011e3654cf4b78`.
- `FileUploadV2Tests`: {'Passed': 24}.
- `FileMaintenanceTests`: {'Passed': 8}.
- `CourseSectionIntegrationTests`: {'Passed': 1}.
- `FileCrossProcessTests`: {'Passed': 6}.
- `FileDeleteBlobLockTests`: {'Passed': 1}.

Birim filtresi: AssignmentServiceTests, UploadValidationTests, FileRetentionRulesTests. Entegrasyon filtresi: FileCrossProcessTests, FileDeleteBlobLockTests, FileUploadV2Tests, CourseSectionIntegrationTests, FileMaintenanceTests. Yeniden üretim: yukarıdaki dotnet test komutlarında bu sınıfları FullyQualifiedName filtresiyle seçin; kaynak kopyası/Docker socket/TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal koşullarıyla çalıştırın. Yerel çalıştırıcı coverage/wbs3-reconcile/run.sh; günlük run.log. Mevcut LocalDiskFileStoreTests xUnit2031 uyarısı görüldü; üretim/test kodu değiştirilmedi. Tam regresyon, Playwright, JS, gerçek ClamAV ve WBS-5 karşılaştırmaları bu görevde çalıştırılmadı.

**YZ teslim kaydı:** Codex gpt-6.1-sol; kullanıcı onaylı #59 uzlaştırması, gerçek kaynak incelemesi, hedefli testler ve belge kontrolleri. Aktif YZ/insan eforu ölçülmedi. Kullanıcının uygulama onayı, teknik kilit tasarımının bağımsız ekip kabulü yerine yazılmadı.

### Çalışma sırasında gelen main değişikliği

Fatma Zehra'nın #91 PR'ı çalışma sırasında merge edildi: son taban `558a2ff0b6f8bcd0d652b36177fa0bc4fd9edb35`. AUTH T-AUTH-06/10 geçici ön koşulları, çatı yığın izi deseni ve K1–K3 raporları güncellendi. .NET üretim/test kaynaklarında 8f25023 sonrası fark yok; yukarıdaki 103 test aynı uygulama koduna aittir. Yeni Python çatı birim testleri: **59/59 başarılı**; bu birim/sahte ortam testidir, gerçek Moodle karşılaştırması değildir. Günlük coverage/wbs3-reconcile/comparison-unit.log. #91 yeni olarak merge edilmiş main'den alındı; açık ekip dalları alınmadı.

## FILE kilit kararı

ASG ve FILE yükleme protokolünü Aslı Ceren ve İrem kabul etti. Yüklemede `pg_advisory_xact_lock` yeterli, ek `FOR UPDATE` gerekmiyor. Aslı Ceren kendi kabulünü bildirdi ve İrem’in ekip konuşmasındaki kabulünü aktardı. Karar bu iki kişiyle sınırlıdır.

İlk yazmada henüz kilitlenecek blob satırı olmayabilir. Yükleme ve silme aynı içerik anahtarında işlem kilidi alır. Temizlik aynı anahtarda oturum kilidini fiziksel silme tamamlanana kadar tutar. Mevcut blob satırında `FOR UPDATE` ve referans denetimi sürer. #280 öncesi teknik incelemede 19/19 yarış ve bakım testi geçti. Bu sonuç tarihsel koşulardan ayrı tutulur.
