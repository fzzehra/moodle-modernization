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

Bu toplam işlem süresidir: araç/test/onay beklemelerini içerebilir. Aktif model veya insan eforunu ve §1.4 / FILE yükleme §2.4 / ASG dosyalı teslim §2.4 dağılımını doğrulamaz. Bu nedenle üç efor satırı “Doğrulanamadı” olarak açıklandı; ortak toplam hiçbir satıra atanmadı. Kayıt boşluğu sıfır kabul edilmedi; araç dışı süre veya commit aralıklarından saat türetilmedi. Hata ve düzeltme anlatıları YZ-KAYDI'nda mevcut; kapsam bazında tekilleştirilmiş hata/bağımsız insan inceleme sayısı yoktur. SLOC ve COCOMO ortak hesaplamaya bırakıldı. Bugünkü test süresi geçmiş geliştirme eforuna eklenmedi.

## Yükleme–temizlik kilidi ve teknik tarif farkı

Kaynaklar: `src/Moodle.Infrastructure/Files/DraftUploadService.cs`, `FileMaintenanceService.cs`, `FileService.cs`; `tests/Moodle.IntegrationTests/FileCrossProcessTests.cs`, `tests/Moodle.FileConcurrencyProbe/Program.cs`.

1. Yükleme SHA-256 baytlarının ilk sekiz baytını `BinaryPrimitives.ReadInt64BigEndian` ile bigint anahtara dönüştürür. `pg_advisory_xact_lock` blob sorgusu ve fiziksel yazmadan önce alınır; işlem sonuna kadar tutulur.
2. Temizlik aynı anahtarda `pg_advisory_lock` alır. Bu oturum kilidi DB transaction'ı onaylandıktan sonraki fiziksel silmeyi de kapsar; finally içinde iptalden bağımsız serbest bırakılır.
3. Temizlik ayrıca `file_blob` satırını `FOR UPDATE` ile kilitler; `OrphanedAt`, bekleme süresi ve etkin/çöpteki bütün referansları aynı transaction içinde yeniden denetler. Yeni blob için henüz satır bulunmadığında ve commit sonrası disk silinirken yalnız satır kilidi yeterli koruma sağlamaz; ortak advisory protokolü bu aralıkları da kapsar.
4. `FileService.AddToDraftAsync` yüklemeyi `DraftUploadService`'e devreder. İrem PR #54 (`f45ec72`) çağrılmayan `EnsureBlobRowAsync` metodunu kaldırmıştır. Eski metoda yeniden kilit eklenmesi gerekmez.
5. Ayrı .NET süreçleri, ayrı Npgsql bağlantıları ve ortak fiziksel depo kullanan testler PostgreSQL kilit beklemesini gözler; son etkin kayıt/blob ve fiziksel byte eşitliğini denetler. Aynı süreçteki SemaphoreSlim bu testi tek başına karşılayamaz.

**Teknik değerlendirme:** Mevcut yükleme–temizlik protokolü incelenen yollar için yeterli; üretim değişikliği yapılmadı. Bu, bütün olası dosya yarışları veya bağlantı kopması/commit belirsizliği için eksiksiz garanti iddiası değildir. Protokole katılan yazıcıların aynı PostgreSQL kilit alanını ve içerik anahtarını kullanması gerekir.

**Ekip kabulü bekleyen nokta:** Görev dağılımı yüklemede de `file_blob FOR UPDATE` tarif ederken mevcut çözüm yüklemede transaction advisory, temizlikte session advisory + satır kilidi kullanır. Davranış hedefinin bu çözümle karşılandığının Aslı Ceren/İrem ve görev kaydı sorumlusu tarafından kabul edilmesi gerekir. Teknik inceleme veya geçen test, ekip onayı yerine yazılmadı. İzlenebilirlikte başkasına ait FILE-BUG-04 satırı değiştirilmedi; ASG kapsamındaki takip notuyla eski açık-yarış ifadesi açıklığa kavuşturuldu.

## Bu takipte testler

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

Aktif YZ eforu ve üç kapsam arasındaki süre dağılımı halen doğrulanamıyor. Ekip, advisory çözümünün görev dağılımındaki teknik tarif yerine kabulünü kayda geçirmelidir. Ortak satır sayımı/COCOMO ve başka sorumlunun eski FILE-BUG-04 notunun kendi sahibi tarafından güncellenmesi kalır. Bunlar tamamlanmış gösterilmedi.

Önerilen commit: `docs(asg-file): finalize WBS-3 follow-up and verify shared content locking`
