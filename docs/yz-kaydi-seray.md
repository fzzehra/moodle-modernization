# Yapay zekâ ve efor kaydı (Seray)

WBS-2 §4.3 şablonuna göre. Süre canlı tutulmamıştır: **YZ ile çalışma süresi oturum kaydından** (iki mesaj arası 15 dakikadan kısa süreler toplanarak, yani alt sınır), **insan süresi** (yönlendirme, inceleme, commit, PR ve çakışma çözümü) **tahmin** olarak yazılmıştır.

## 1. Altyapı ve iskelet

**Model ve sürüm:** Claude Sonnet 5.5 (Claude Code)
**Kullanılan adım(lar):** Kod üretimi, test yazımı, CI ve Docker dosyaları
**Verilen bağlam:** WBS-2 §2.2–2.3, §3.6.4, "görev dağılım2.pdf" Seray bölümü
**Yapılan iş:** .NET çözümü ve 5 proje, 5 ortak arayüz ve sahte gerçeklemeleri, tek tip hata gövdesi, OpenAPI, Blazor ana düzeni, katman kurallarını denetleyen mimari testi, Docker Compose, GitHub Actions (derleme, test, kapsam) ve CodeQL
**Yapılan düzeltmeler:** OpenAPI ve Mvc.Testing paketleri önizleme sürümü (11.0.0) olarak çözümlenip derleme hatası verdi, 10.0.13'e sabitlendi. Şablondan kalan gereksiz dosyalar silindi. İnsan düzeltmesi: yok.
**Harcanan süre:** İnsan: ~1 saat (tahmin) · YZ ile çalışma: ~0,5 saat (oturum kaydı)
**Kanıt:** PR #19

## 2. Tohumlama

**Model ve sürüm:** Claude Sonnet 5.5 (Claude Code)
**Kullanılan adım(lar):** Kod üretimi, test yazımı
**Verilen bağlam:** `ortam/ornek-veri.feature`, Sinem'in CRS tabloları (`CrsDbContext`)
**Yapılan iş:** `SampleDataset`, `ISeedContributor`, `SeedRunner` ve CRS örnek veri yükleyicisi (`CrsSeedContributor`) ile testleri. Testler, veri kümesinin `ornek-veri.feature` ile aynı kaldığını da denetler.
**Yapılan düzeltmeler:** İlk testte tablo satırlarını sayma hatası bulundu ve düzeltildi. İlk taslakta ayrı bir `AppDbContext` yazılmıştı; modüller kendi bağlamlarını getirdiği için PR çakışmasında silindi. İnsan düzeltmesi: yok.
**Harcanan süre:** İnsan: ~1 saat (tahmin) · YZ ile çalışma: ~0,5 saat (oturum kaydı)
**Kanıt:** PR #25 ve sonraki PR (CRS tohumlama)

## 3. Dokümanlar (WBS-1 §4.6 ve §7; WBS-2 §1, §2, §3.6)

**Model ve sürüm:** Claude Sonnet 5.5 (Claude Code)
**Kullanılan adım(lar):** Kod okuma ve analiz, doküman taslağı, literatür taraması
**Verilen bağlam:** Moodle 5.3.1 kaynak kodu (`cfe123f2`), WBS-1 ve WBS-2'nin mevcut bölümleri, web araması
**Yapılan iş:** Dosya yönetimi analizi ve REST API tasarımı, dil ve teknoloji seçimi, mimari ve dağıtım diyagramları, sürüm planı güncellemesi, literatür bölümü
**Yapılan düzeltmeler:** `assign_pluginfile` yanlış yorumlanmıştı (teslim dosyaları `assignsubmission_file` üzerinden sunuluyor); satır numaralarıyla birlikte koddan doğrulanıp düzeltildi. Testle doğrulanmayan hata maddeleri (FILE-BUG) "aday", test sonuçları "Bekliyor" olarak işaretlendi. Literatür kaynakları web aramasıyla bulundu, makalelerin tamamı okunmadı. İnsan düzeltmesi: yok.
**Harcanan süre:** İnsan: ~1 saat (tahmin) · YZ ile çalışma: ~0,5 saat (oturum kaydı)
**Kanıt:** PR #6, #14, #16

## Elle yazım eforu tahmini (COCOMO)

Hiçbir işlev elle yazılmaz (hoca kararı, 18.11.2026): karşılaştırma, YZ ile harcanan gerçek süre ile aynı kodun elle yazılsaydı gerektireceği eforun tahmini arasındadır. COCOMO hesabı raporda herkes için aynı kurallarla toplu yapılır; aşağıdaki tablo ön tahmindir. Basic COCOMO (organik), `Efor = 2,4 × KLOC^1,05` kişi-ay, 152 saat/kişi-ay. Satır sayısı boş ve yorum satırları hariç.

| İş | Satır | Tahmini elle efor |
| --- | --- | --- |
| Hata gövdesi (`ApiErrorMiddleware`, `AppException`) | 78 | ~25 saat |
| Mimari testi | 42 | ~13 saat |
| Tohumlama iskeleti (`Seeding/`) | 119 | ~39 saat |
| CRS tohumlama (`CrsSeedContributor`) | 73 | ~23 saat |
| `FileCourseDeletedExtension` | 30 | ~9 saat |

COCOMO büyük projeler için geliştirilmiştir; bu kadar küçük kodda tahminler yüksek çıkar. Rakamlar karşılaştırma için göstergedir, kesin ölçüm değildir.

## 4. FILE testlerinin eski Moodle'da çalıştırılması (T-FILE-01–16)

**Model ve sürüm:** Claude Sonnet 5.5 (Claude Code)
**Kullanılan adım(lar):** Ortam kurulumu (moodle-docker), test betiği yazımı (PHP komut satırı, curl, k6), sonuçların dokümana işlenmesi
**Verilen bağlam:** WBS-1 §4.6.10 test senaryoları, `ortam/README.md`, Moodle 5.3.1 kaynak kodu (`cfe123f2`)
**Yapılan iş:** Moodle'ın kurulması ve örnek verinin yüklenmesi; 16 senaryonun çalıştırılması ve eski sistem sonuçlarının `WBS-1` ve `izlenebilirlik.md`'ye yazılması; FILE-BUG-01, 02 ve 03'ün doğrulanması; T-FILE-15 için k6 başlangıç ölçümü
**Yapılan düzeltmeler:** Beklenen sonuçlardan biri yanlış çıktı: T-FILE-02'de "taslak alanı temizlenir" beklenmişti, Moodle taslağı kaydetmeden sonra silmiyor (cron 4 gün sonra siliyor); sonuç "beklenenden farklı" yazıldı. İlk betikte dosya sahibi (`userid`) kaydı ve `get_unused_filename` argümanları hatalıydı, düzeltildi. k6'da önce yanlış dosya yolu kullanıldı (HTTP 500), düzeltildi. k6 ölçümünde 50 kullanıcı tek oturumu paylaştı; bu sınır dokümanda belirtildi. İnsan düzeltmesi: yok.
**Harcanan süre:** İnsan: ~1 saat (tahmin) · YZ ile çalışma: ~0,7 saat (oturum kaydı, alt sınır)
**Kanıt:** `docs/WBS-1-analiz.md` §4.6.10, `docs/izlenebilirlik.md` (FILE satırları)

## 5. `course.deleted` dinleyicisi (FILE ↔ CRS)

**Model ve sürüm:** Claude Sonnet 5.5 (Claude Code)
**Kullanılan adım(lar):** Kod üretimi, test yazımı
**Verilen bağlam:** CRS'nin `ICrsEventExtension` altyapısı, `CourseFilePolicy`, `FileService`
**Yapılan iş:** `FileCourseDeletedExtension` ve gerçek PostgreSQL ile 4 entegrasyon testi
**Yapılan düzeltmeler:** Düzeltme gerekmedi. İnsan düzeltmesi: yok.
**Harcanan süre:** İnsan: ~0,3 saat (tahmin) · YZ ile çalışma: ~0,3 saat (tahmin; oturum kaydı alt sınırı ~0,1 saat)
**Kanıt:** PR #50 (main'de, birleştirme `4d53353`; commit'ler `b0c7cdd`, `96e5eaf`). İkinci commit `CrsApiFixture`'da `RemoveAll<ICrsEventExtension>` düzeltmesidir: CRS API testleri gerçek FILE uzantısını çalıştırmasın diye.

## 6. WBS-4 AUTH/CRS aktarım adımları ve ADV bağlantısı

**Model ve sürüm:** Claude Sonnet 5.5 / Opus 5.5 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Kod üretimi (6 aktarım adımı, CLI kaydı, `--only`), test yazımı ve koşusu
**Verilen bağlam:** `IMigrationStep` iskeleti (PR #115), Sinem'in `CourseCompletionsStep` adımı (#118), Aslı Ceren'in PR #105 aktarım kodu (`crs.sections` eşlemesi beklentisi), AUTH/CRS DbContext ve modelleri
**Yapılan iş:** `auth.users`, `auth.roles`, `crs.categories`, `crs.courses`, `crs.sections`, `crs.enrolments` adımları; CLI'da AdvDbContext ve `adv.completed_courses` kaydı, `--only`; 2 Testcontainers entegrasyon testi ve 1 birim testi
**Yapılan düzeltmeler:** İlk testte kayıt sayısı beklentim yanlıştı (aynı ders-kullanıcı çifti tek kayıt olduğundan 3, 4 değil); test düzeltildi. İnsan düzeltmesi: yok.
**Harcanan süre:** İnsan: ~0,2 saat (tahmin) · YZ ile çalışma: ~0,3 saat (oturum süresi, tahmin)
**Kanıt:** PR #122 (main'de, birleştirme `565aa5a`), `tests/Moodle.IntegrationTests/AuthCrsMigrationTests.cs`. Yeni koşu (06.12.2026, `565aa5a`): aktarım birim testleri 10/10, `AuthCrsMigrationTests` + `CourseCompletionsMigrationTests` 3/3. Sonradan fark edilen eksik: `EnrolledBy` `modifierid`'den doldurulmuyordu; `seray/wbs4-enrolledby` dalında düzeltildi (Claude Opus 5.5; kod, 1 yeni entegrasyon testi, aktarım entegrasyon testleri 4/4, birim 10/10; süre ölçülmedi; [WBS-4 §4.6](WBS-4-yeni-islevler-aktarim.md)).

## 7. `LocalDiskFileStore` eşzamanlı yazım düzeltmesi (PR #39)

**Model ve sürüm:** Claude Opus 5.5 (Claude Code)
**Kullanılan adım(lar):** Hata teşhisi, kod düzeltmesi, test koşusu
**Verilen bağlam:** `LocalDiskFileStore`, `LocalDiskFileStoreTests`, PR #35 kodu
**Yapılan iş:** Aynı içerik eşzamanlı yazıldığında birden çok çağrının `AlreadyExisted = false` alabildiği teşhis edildi: Unix'te `File.Move(overwrite: false)` önce hedef var mı diye bakar, sonra taşır; arada başka çağrı aynı yere yazabilir. "Var mı + taşı" adımı, özetin ilk baytına göre şeritlenmiş 64 `SemaphoreSlim` kilidiyle sıraya sokuldu (bellek büyümez). Kilit süreç içidir; süreçler arası koruma İrem'in PR #74'ündeki `pg_advisory_xact_lock` ile sağlanır.
**Yapılan düzeltmeler:** İnsan düzeltmesi: yok.
**Test:** `LocalDiskFileStoreTests.Eszamanli_ayni_icerik_yazimi_tek_kopya_birakir` (20 eşzamanlı yazım: tek kopya, tek "yeni" sonucu). Koşu sonucu bu kayda yazılmamıştı; sayı verilmez.
**Harcanan süre:** Ölçülmedi.
**Kanıt:** PR #39 (main'de, birleştirme `1424b04`, commit `e2b50d0`, 20.11.2026)

## 8. WBS-4 §6 Dosya geri alma (çöp kutusu ve restore)

**Model ve sürüm:** Claude Opus 5.5 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Kod üretimi (servis, uçlar, saf kurallar), test yazımı ve koşusu, belge güncelleme (WBS-4 §6, WBS-2 §3.6.4–3.6.6)
**Verilen bağlam:** WBS-2 §3.6.4 API tablosu (`restore`, `410 restore_expired`), `FileService`, `FileMaintenanceService`, `FileRetentionRules`, `FilesApiFixture`
**Yapılan iş:** `IFileTrashService`, `FileTrashRules`, `FileTrashService`, `FileTrashEndpoints` (`GET .../trash`, `POST /files/{id}/restore`); 13 birim, 7 PostgreSQL entegrasyon testi
**Yapılan düzeltmeler:** İlk taslakta süresi dolmuş kayıt `404` dönüyordu, WBS-2'deki `410 restore_expired` ile uyumlu hale getirildi. Testler ilk koşuda geçti. İnsan düzeltmesi: yok (PR main'e birleşti).
**Harcanan süre:** İnsan: ~0,1 saat (tahmin) · YZ ile çalışma: ~0,5 saat (oturum süresi, tahmin)
**Kanıt:** PR #126 (main'de, birleştirme `428a126`), `tests/Moodle.IntegrationTests/FileTrashEndpointTests.cs`, `tests/Moodle.UnitTests/FileTrashRulesTests.cs`

## 9. WBS-5 §3 T-CRS-01–07 ve WBS-6 §4 K5/K15 ölçümü

**Model ve sürüm:** Claude Opus 5.5 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Test senaryosu yazımı, ortam kurulumu, ölçüm koşusu, belge yazımı
**Verilen bağlam:** WBS-1 §4.2 ve §6 (K5, K15), WBS-2 §3.2.7 T-CRS sonuçları, karşılaştırma çatısı (`karsilastirma.py`, GRD izole kopya koruması), `quality/` kapsam dosyaları, ortam/README kurulum adımları
**Yapılan iş:** `senaryolar/_crs.py` ve `t_crs_01`–`t_crs_07` (her biri geçici ders oluşturur ve siler), 7 birim testi; bulutta izole Moodle 5.3.1 kurulumu ve örnek veri; yeni sistemin HEAD'den derlenip çalıştırılması; T-CRS koşusu (7/7 Aynı); `dotnet test` ile kapsam (K5) ve cloc ile kod büyüklüğü (K15); WBS-5 §3 ve WBS-6 §4 yazımı
**Yapılan düzeltmeler:** İlk koşuda ders silme onay karması yanlış yerde arandı ve güncelleme formunda olmayan düğme (`saveandreturn`) kullanıldı; ikisi düzeltilip yeniden koşuldu. Mükerrer kısa ad mesajı boş okunuyordu; `alan_hatasi` eklendi. İnsan düzeltmesi: yok.
**Harcanan süre:** İnsan: ~0 saat · YZ ile çalışma: ~0,5 saat (oturum süresi, 06.12.2026 17:03–17:30 UTC)
**Kanıt:** PR #130 (main'de, birleştirme `12ad697`), `ortam/testler/karsilastirma/evidence/t-crs-01-07/`, `ortam/testler/wbs6-k5/`, `ortam/testler/wbs6-k15/`. T-CRS `565aa5a`'da koşuldu; K5 ve K15 `fd142c7`'de (PR #126, #127 dahil) yeniden ölçüldü.

## 10. WBS-6 §4 K13/K14 SonarCloud sonuçlarının yazılması

**Model ve sürüm:** Claude Opus 5.5 (Claude Code, bulut oturumu + Mac klasör erişimi)
**Kullanılan adım(lar):** Ölçüm sonuçlarının okunması ve yorumlanması, belge yazımı
**Verilen bağlam:** WBS-6 §4, `quality/README.md` (resmî ölçüm koşulları), `quality/scripts/scope.py`, GitHub Actions'taki SonarCloud koşu sayfaları (#98 yeni, #3 eski), Seray'ın indirdiği iki rapor artifact'ı
**Yapılan iş:** Analizlerin main'de koştuğu ve resmî ölçüm sayıldığı doğrulandı; K13 (derece, tekrar, S3776) ve K14 (`convention`) değerleri artifact'lardan okunup WBS-6 §4, §4.1 ve özet tablosuna yazıldı; kanıt dosyaları `ortam/testler/wbs6-k13-k14/` altına kopyalandı. Analiz yeniden koşulmadı.
**Yapılan düzeltmeler:** S3776 eşik kaydı boş döndüğü için "0 aşım" karmaşıklık kanıtı sayılmadı. İnsan düzeltmesi: yok (PR main'e birleşti).
**Harcanan süre:** İnsan: ~0,1 saat (artifact indirme) · YZ ile çalışma: ~0,3 saat (oturum süresi, 07.12.2026 11:40–12:00 UTC, tahmin)
**Kanıt:** PR #136 (main'de, birleştirme `f8e016d`), `ortam/testler/wbs6-k13-k14/NOT.md`

## 11. FILE bağlantı dizesinde gömülü parolanın kaldırılması (SonarCloud S2068)

**Model ve sürüm:** Claude Opus 5.5 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Kod düzeltme, birim testi yazımı, test koşusu
**Verilen bağlam:** WBS-6 K6 bulgusu (`ortam/testler/wbs6-k6/NOT.md`, `FilesDatabaseConfiguration.cs` S2068), ADV/CRS düzeltmeleri (PR #114, #116) ve AUTH'taki aynı düzeltme (PR #143)
**Yapılan iş:** `FilesDatabaseConfiguration` içindeki `Password=moodle` yedek bağlantı dizesi kaldırıldı; ADV/AUTH deseni uygulandı (`FILES_CONNECTION_STRING`, sonra `ConnectionStrings__Default`; ikisi de yoksa değer içermeyen hata). EF tasarım zamanı fabrikası katı kaldı, DI kaydı `FilesDatabaseConfiguration.Configure` ile bağlantı açılana kadar hata vermiyor (`UnconfiguredConnectionInterceptor`). `FilesDatabaseConfigurationTests` (13 test) eklendi. GRD (Zehra) ve AUTH'a (İrem) dokunulmadı.
**Yapılan düzeltmeler:** YZ çıktısında düzeltme gerekmedi. İnsan düzeltmesi: yok (PR main'e birleşti).
**Harcanan süre:** İnsan: ~0 saat · YZ ile çalışma: ~0,1 saat (oturum süresi, 07.12.2026 19:29–19:35 UTC)
**Kanıt:** PR #145 (main'de, birleştirme `20c32a2`). Birim testleri 721/721, FILE ile ilgili entegrasyon testleri 146 geçti, 1 atlandı (önceden var olan atlama). Sinem'in K6 yeniden ölçümünde FILE `S2068` açık bulgu listesinde yok ([WBS-6 §1.1](WBS-6-kalite-olcumu.md)).

## 12. WBS-4 §4 AUTH/CRS aktarımının gerçek Moodle verisiyle koşusu

**Model ve sürüm:** Claude Opus 5.5 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Test ortamı kurma, aktarım aracını koşma, bağımsız sayım sorguları yazma, belge güncelleme
**Verilen bağlam:** WBS-4 §4 ("ölçülmedi" yerleri), aktarım aracı (PR #121, #122, #127), `ortam/ornek-veri.feature`, Moodle 5.3.1 şeması
**Yapılan iş:** Bulutta izole Moodle 5.3.1 (moodle-docker, PostgreSQL 17) kuruldu, ekip örnek verisi yüklendi. Boş hedefe aktarım deneme, ilk ve tekrar olarak koşuldu (üçü başarılı). Moodle ve hedefte bağımsız sayım, alan karşılaştırması (62 kimlik korunmuş) ve kaybolan bilgi maddelerinin satır sayıları çıkarıldı; WBS-4 §4.1, §4.4 ve §4.6 dolduruldu. Kod değişmedi.
**Yapılan düzeltmeler:** Bir sayım sorgusunda GROUP BY hatası düzeltildi. İnsan düzeltmesi: yok (PR main'e birleşti).
**Harcanan süre:** İnsan: ~0 saat · YZ ile çalışma: ~0,4 saat (oturum süresi, 07.12.2026 20:09–20:35 UTC)
**Kanıt:** PR #152 (main'de, birleştirme `d4d687e`), `ortam/testler/wbs4-auth-crs-gercek/`.

## 13. FILE çöp kutusu ve geri alma arayüzü (Blazor)

**Model ve sürüm:** Claude Opus 5.5 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Mevcut FILE sayfalarının (CourseFiles, AdminFileSettings, FileManager) ve çöp uçlarının (PR #126) incelenmesi, hedef dilde kod üretme, bUnit/JS test yazımı, test koşusu, belge güncelleme
**Verilen bağlam:** WBS-4 §6, `FileTrashEndpoints`, `IFileTrashService`, `FilePageBase`/`FileNotice` deseni, `FileBlazorTests`, `file-api.js`
**Yapılan iş:** `FileTrash` bileşeni (liste, silinme ve kalıcı silinme zamanı, "Geri al"; ad çakışmasında sunucunun önerdiği adla "Yeni adla geri al"), `/courses/{id}/files/trash` sayfası, ders dosyaları sayfasına bağlantı, `FileApiClient.TrashAsync/RestoreAsync` ve 409 `file_name_conflict`, 410 `restore_expired`, 400 `invalid_name` Türkçe mesajları; `file-api.js` izin listesine iki uç. `FileTrashBlazorTests` (17), hosting ve JS testleri genişletildi. API'ye dokunulmadı.
**Yapılan düzeltmeler:** `FileApiClient.Friendly` `internal` olduğu için ilk test taslağı derlenmezdi; mesaj testi istemci üzerinden yazıldı. Diğer testler ilk koşuda geçti. İnsan düzeltmesi: yok (PR main'e birleşti).
**Harcanan süre:** İnsan: ~0 saat · YZ ile çalışma: ~0,3 saat (oturum süresi, 08.12.2026 19:08–19:25 UTC)
**Kanıt:** PR #166 (main'de, birleştirme `9ef60b0`). Birim 790/790, `FileBlazorHostingTests` 5/5, JS 36/36.

## 14. WBS-4 §4 regresyon paketi: JS ve Playwright testlerinin CI'a eklenmesi

**Model ve sürüm:** Claude Opus 5.5 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Mevcut CI, Compose ve `tests/e2e` çalıştırıcısının incelenmesi, CI yapılandırması yazma, uçtan uca test senaryosu yazma
**Verilen bağlam:** `.github/workflows/ci.yml`, `docker/docker-compose*.yml`, `tests/e2e/README.md`, `run-isolated.sh`, `asg-file.spec.mjs`, WBS-4 §4
**Yapılan iş:** `ci.yml`'a `js-tests` ve `e2e` işleri eklendi (izole Compose kurulumu, sağlık bekleme, gerçek Identity fixture'ı, Playwright, rapor artifact'ı, her durumda ortamı kaldırma). `asg-file.spec.mjs`'e çöp kutusu senaryosu eklendi (öğretmen siler, öğrenci geri alamaz `404`, öğretmen çöp sayfasından geri alır, dosya listede yeniden görünür).
**Yapılan düzeltmeler:** Yok. İnsan düzeltmesi: yok (PR main'e birleşti).
**Harcanan süre:** İnsan: ~0 saat · YZ ile çalışma: ~0,2 saat (oturum süresi, 08.12.2026 19:25–19:40 UTC, tahmin)
**Kanıt:** PR #166 (main'de, birleştirme `9ef60b0`). JS 63/63 yerelde geçti. `e2e` işi yerelde koşulamadı (bulutta ClamAV imza sunucusu 403). 10.12.2026 kontrolü: main'deki CI koşularında `js-tests` ve `e2e` işleri başarılı; son örnek CI #372, `11b6c45`, [koşu 48548927956](https://github.com/fzzehra/moodle-modernization/actions/runs/48548927956) (`e2e` 2 dk 23 sn). Ayrıntılı test sayıları için koşu günlüğü GitHub oturumu ister, buraya yazılmadı.

## 15. FILE silme/geri alma uçlarında CSRF korumasının testle güvenceye alınması

**Model ve sürüm:** Claude Opus 5.5 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Kod inceleme, birim testi ve JS testi yazma, mutasyonla doğrulama
**Verilen bağlam:** Ekip kararı (10.12.2026): `DELETE /files/{id}` ve `POST /files/{id}/restore` `CookieWriteProtection` kapsamında olmalı; `CookieWriteProtection.cs`, `FileEndpoints.cs`, `FileTrashEndpoints.cs`, `file-api.js`
**Yapılan iş:** İnceleme sonucunda iki ucun süzgece İrem'in `8c85773` commit'iyle (main'de) zaten alındığı ve `file-api.js`'in tüm FILE yazmalarında `X-CSRF-TOKEN` gönderdiği görüldü; kod değişikliği gerekmedi. Sunucu tarafında bunu doğrulayan test yoktu. `FileCsrfProtectionTests` eklendi (iki uç × jetonsuz istek işleyiciye ulaşmadan `400 invalid_csrf`, geçerli jetonla işleyiciye ulaşır); `file-api.test.mjs`'e restore/delete jeton testi eklendi.
**Yapılan düzeltmeler:** Yok. İnsan düzeltmesi: yok (PR main'e birleşti).
**Harcanan süre:** İnsan: ~0 saat · YZ ile çalışma: ~0,2 saat (oturum süresi, 10.12.2026 12:21–12:40 UTC, tahmin)
**Kanıt:** Commit `4447d33`, PR #192 ile main'de (birleştirme `e64eb48`). Yeni birim testleri 4/4, JS `file-api.test.mjs` 37/37. Süzgeç `FileTrashEndpoints`'ten kaldırılınca restore testleri kırılıyor (mutasyon kontrolü).

## 16. Örnek veri yükleyicisinin ClamAV hazır olmadan çökmemesi (PR #96)

**Model ve sürüm:** Claude Opus 5.5 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Hata teşhisi, hedef dilde kod üretme, birim testi yazma ve koşusu
**Verilen bağlam:** İrem ve Sinem'in bildirimi (örnek veri açıkken uygulama ClamAV hazır olmadan başlarsa çöküyor), `FilesSeedContributor`, `CourseFilesSeedContributor`, `docker/docker-compose.yml`
**Yapılan iş:** `SeedScannerWait`: FILE tohumlayıcıları `scanner_unavailable` alınca `Seed:ScannerWaitSeconds` (kod varsayılanı 60, Compose'ta 180 sn) boyunca 5 sn arayla yeniden dener; süre dolunca dosya tohumlamasını uyarıyla atlar, uygulama açılır (commit yok, alan silinmez). `FilesSeedScannerWaitTests` (4).
**Yapılan düzeltmeler:** Yok. İnsan düzeltmesi: yok (PR main'e birleşti).
**Harcanan süre:** İnsan: ~0 saat · YZ ile çalışma: ölçülmedi (tahmin ~0,3 saat; 05.12.2026 oturumu)
**Kanıt:** PR #96 (main'de, birleştirme `dff5292`, commit `bed758f`). `FilesSeedScannerWaitTests` 4/4, `FilesSeedTests` ve `CourseFileEndpointTests` geçti (05.12.2026). Etkisi: [WBS-6 §5.2](WBS-6-kalite-olcumu.md) K18 notu.

## 17. Son durum kontrolü ve belge güncellemesi (10.12.2026)

**Model ve sürüm:** Claude Opus 5.5 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Main'in (`11b6c45`) Seray'a düşen WBS-3–7 işleriyle karşılaştırılması, CI sonucunun okunması, belge güncelleme
**Verilen bağlam:** Bu dosya, WBS-3 §2.1, WBS-4 §4 ve §6, `docs/donusum/FILE.md`, GitHub Actions CI koşuları
**Yapılan iş:** Birleşmiş işlerde kalan "commit bekliyor" kanıtları PR numaralarıyla değiştirildi; eksik YZ kaydı (§16, PR #96) eklendi; WBS-3 §2.1'e PR #39, #145, #96 ve CSRF testlerinin YZ kayıtları eklendi; WBS-4 §4 ve §6'daki regresyon paketi ve Playwright durumları CI sonucuna göre güncellendi; `FILE.md`'ye çöp kutusu arayüzü ve CSRF testleri eklendi; izlenebilirlik FILE tablosuna dosya geri alma satırı eklendi; §11'deki K6 notu WBS-6 §1.1'e göre güncellendi. Kod değişikliği yok.
**Yapılan düzeltmeler:** Yok. İnsan düzeltmesi: inceleme bekliyor.
**Harcanan süre:** İnsan: ~0 saat · YZ ile çalışma: ~0,4 saat (oturum süresi, 10.12.2026, tahmin)
**Kanıt:** PR #194 (main'de, birleştirme `a02b73b`).

## 18. NTF ortak olay sözleşmesi ve olay altyapısı

**Model ve sürüm:** Claude Opus 5.6 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Eski Moodle kaynağında bildirim analizi, tasarım ve sözleşme yazımı, hedef dilde kod üretme, migration, birim ve PostgreSQL testi yazımı
**Verilen bağlam:** Zehra'nın NTF planı ve kararları (23.12.2026), Moodle 5.3.1 `cfe123f2` (`mod/assign`, `message/output/popup`, `course`), `CrsEventDispatcher`, `GrdItemProvisioner`, ADV bağlantı yapılandırması
**Yapılan iş:** `docs/NTF-Ortak-Olay-Sozlesmesi.md`; `Moodle.Application/Events` (beş olay türü, yayıncı ve dinleyici arayüzleri); `Moodle.Infrastructure/Events` (`domain_events`, `domain_event_deliveries`, `InitialEvents` migration'ı, aynı transaction'da yayın, yeniden denemeli dağıtım görevi, 30 günlük temizlik). Bu PR'da olay yayınlayan modül ve dinleyici yoktu; sonradan ADV (#228), GRD (#234), NTF (#235) ve ASG (#238) ile bağlandı.
**Yapılan düzeltmeler:** Yok. İnsan düzeltmesi: inceleme bekliyor.
**Harcanan süre:** İnsan: ölçülmedi · YZ ile çalışma: ölçülmedi (23–24.12.2026 oturumları)
**Kanıt:** PR #226 (main'de, birleştirme `2ba1702`). `DomainEventTests` 20/20, `DomainEventsPostgresTests` 12/12. Tüm koşu (24.12.2026, main `9660e33` üstünde): birim 993/993, entegrasyon 902 geçti, 2 atlandı. Ekip yanıtlarından sonraki değişiklik (`GradeChange`, main `fb4260a` üstünde): birim 994/994; entegrasyonda yalnız ilgili sınıflar koşuldu.

## 19. C4 diyagramları ve CodeCharta haritası (24.12.2026)

**Model ve sürüm:** Claude Opus 5.6 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Kaynak kod inceleme, diyagram çizme, statik ölçüm, betik ve belge yazma
**Verilen bağlam:** main `fb4260a`, Moodle `cfe123f2`, WBS-2 §2, NTF ortak olay sözleşmesi, `quality/scope`
**Yapılan iş:** Eski ve yeni sistem için bağlam, konteyner ve bileşen diyagramları ([C4](mimari/C4-diyagramlari.md)); iki sistemin [CodeCharta haritaları](mimari/codecharta/README.md) ve bunları üreten `quality/scripts/codecharta.py`. Uygulama kodu değişmedi.
**Yapılan düzeltmeler:** İlk ölçümde `target` adlı klasördeki 8 PHP dosyası ve 54 Razor dosyası sayılmamıştı; betikte düzeltildi. İnsan düzeltmesi: inceleme bekliyor.
**Harcanan süre:** İnsan: ölçülmedi · YZ ile çalışma: ölçülmedi
**Kanıt:** Haritalardaki dosyalar kapsam listesiyle birebir aynı (514 ve 289). PR #227 (main'de, birleştirme `a65b00f`).

## 20. Metrik tablosu ve SchemaSpy ER şemaları (24.12.2026)

**Model ve sürüm:** Claude Opus 5.6 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Ölçüm ortamı kurma, ölçüm betikleri yazma, belge yazma
**Verilen bağlam:** 24.12.2026 görev dağılımı, `quality/scope`, WBS-5 ve WBS-6 ölçüm kayıtları, Moodle 5.3.1 kaynağı
**Yapılan iş:** İki sistemin boş veritabanı PostgreSQL 17'de kuruldu; cloc, lizard ve tür sayımı koşuldu; SchemaSpy ile üç ER görseli üretildi; [metrik belgesi](mimari-karsilastirma-metrikler.md) yazıldı. Sonar ve k6 değerleri mevcut kayıtlardan alındı. Uygulama kodu değişmedi.
**Yapılan düzeltmeler:** 20,4 sn ile 63–151 ms karşılaştırması eşit koşullu olmadığı için tabloya T-FILE-15 değerleri (90,57 / 42,57 ms) kondu. İnsan düzeltmesi: inceleme bekliyor.
**Harcanan süre:** İnsan: ~0 saat · YZ ile çalışma: ~0,2 saat (oturum süresi, tahmin)
**Kanıt:** `ortam/testler/metrik-karsilastirma/`; PR #227 (main'de, birleştirme `a65b00f`).

## 21. NTF bildirim modülü ve navbar zili (25.12.2026)

**Model ve sürüm:** Claude Opus 5.6 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Kod inceleme, hedef dilde kod üretme, migration, birim, PostgreSQL, JS ve Playwright testi yazımı
**Verilen bağlam:** [Ortak olay sözleşmesi](NTF-Ortak-Olay-Sozlesmesi.md) §5, §6, §8; main `e038011` (ADV ve GRD olayları dahil); `Events` altyapısı, `MainLayout`
**Yapılan iş:** Ayrı NTF modülü: olaydan alıcı, metin ve bağlantı üreten `NotificationComposer`, `ntf_notifications` tablosu ve `InitialNotifications` migration'ı, dört API ucu, `/hubs/notifications` (SignalR), ders silinince ve 7/30 günde temizlik, navbar zili. SignalR istemcisi (10.0.11, MIT) `wwwroot/lib/signalr` altına kondu. ASG olayları bu PR'da yoktu; #238 ile main'e girdi.
**Yapılan düzeltmeler:** Zehra'nın incelemesiyle ters vekile `/hubs/*` yolu ve zil kontrolleri eklendi. SonarCloud kalite kapısı (yinelenen kod %3,1, güvenilirlik C) için kopya bağlantı ayarı sınıfı kaldırıldı ve `notifications.js` düzeltildi.
**Harcanan süre:** İnsan: ölçülmedi · YZ ile çalışma: ~0,3 saat (oturum süresi, 25.12.2026)
**Kanıt:** PR #235 (main'de, birleştirme `b63503d`). Birim 1039/1039, entegrasyon 934 geçti, 2 atlandı (`NotificationComposerTests`, `NotificationTests` dahil), JS 176/176; `notifications.spec.mjs` ve kabuğun diğer 23 Playwright senaryosu yerel kurulumda geçti (main `e038011` üstünde).

## 22. Örnek dosya tohumlaması, eşzamanlılık testinin hata ayrıntısı ve NTF sonrası belgeler (26.12.2026)

**Model ve sürüm:** Claude Opus 5.6 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Kod düzeltme, birim ve PostgreSQL testi yazımı, ölçüm, belge güncelleme
**Verilen bağlam:** main `b54788c`; `FilesSeedContributor`, `CourseFilesSeedContributor` (#240), `FileCrossProcessTests`; §19 ve §20'deki belgeler
**Yapılan iş:** `performans-ornek.txt` alanda varsa tohumlama artık hiçbir şey yapmıyor; önceden her açılışta eskisi, `ogretmen1`'in diğer özel dosyalarıyla birlikte çöpe gidiyordu. `FileConcurrencyProbe` hatada tür adının yanında mesaj, yığın izi, iç istisna ve yolu yazıyor, test de bunu gösteriyor. C4, ER şemaları ve metrik tablosu NTF dahil güncel main'e göre yenilendi; final raporda bildirim ifadeleri ve §5.6 satır sayısı düzeltildi.
**Yapılan düzeltmeler:** Yok. İnsan düzeltmesi: inceleme bekliyor.
**Harcanan süre:** İnsan: ölçülmedi · YZ ile çalışma: ~0,2 saat (oturum süresi, 26.12.2026)
**Kanıt:** PR #272 (main'de, birleştirme `5054f4b`). Birim 1051/1051; entegrasyon 951 geçti, 2 atlandı (ClamAV gerektirenler). Koşu main `b54788c` üstünde. Ölçümler: `ortam/testler/metrik-karsilastirma/`.

## 23. NTF sonrası CodeCharta haritası ve k6 ölçümü (26.12.2026)

**Model ve sürüm:** Claude Opus 5.6 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Statik ölçüm, yük testi betiği yazma ve koşma, belge güncelleme
**Verilen bağlam:** main `5054f4b`, Moodle `cfe123f2`; §19, §20 ve §22'deki ölçümler; T-FILE-15 ve WBS-6 K8 protokolleri
**Yapılan iş:** Yeni sistemin [CodeCharta haritası](mimari/codecharta/README.md) NTF dahil yenilendi. cloc, sınıf ve karmaşıklık sayımı tekrarlandı; seçili modüllerin değerleri değişmedi, `src` ve `tests` toplamları güncellendi. Yeni sistemin HTML ve dosya indirme p95'i [bulutta ölçüldü](../ortam/testler/metrik-karsilastirma/k6/README.md). Uygulama kodu değişmedi.
**Yapılan düzeltmeler:** Yok. İnsan düzeltmesi: inceleme bekliyor.
**Harcanan süre:** İnsan: ölçülmedi · YZ ile çalışma: ~0,3 saat (oturum süresi, 26.12.2026)
**Kanıt:** PR #276. Haritadaki 318 dosya kapsam listesiyle birebir aynı; Moodle haritası öncekiyle bayt bayt aynı üretildi. k6: 19.500 istek, hata 0.

## 24. Aynı makinede eski–yeni k6, Lighthouse ve ekran görüntüleri (27.12.2026)

**Model ve sürüm:** Claude Opus 5.6 (Claude Code, Seray'ın Mac'inde)
**Kullanılan adım(lar):** Ölçüm ortamı kurma, yük testi ve tarayıcı betiği yazma ve koşma, belge güncelleme
**Verilen bağlam:** main `10ae253`, Moodle `cfe123f2`; T-FILE-15, WBS-6 K8 ve §23 protokolleri; yerel Moodle laboratuvarı
**Yapılan iş:** İki sistemin yalıtılmış kopyası aynı kotalarla Mac'te kuruldu; dört sayfa ve dosya indirme 50 oturumla, beş sayfa Lighthouse ile ölçüldü, beş ekran yan yana görüntülendi ([kayıt](../ortam/testler/metrik-karsilastirma/ayni-makine/README.md), [metrik belgesi](mimari-karsilastirma-metrikler.md)). Uygulama kodu değişmedi. Güncel Sonar değerleri Seray'ın indirdiği #419 raporundan tabloya işlendi ([kayıt](../ortam/testler/metrik-karsilastirma/sonar/NOT.md)).
**Yapılan düzeltmeler:** §23'teki ödev sayfası p95'i (25,23 ms) hata sayfasını ölçmüştü; geçersiz olarak işaretlendi. Bu ölçümde de ilk ödev, not ve dosya serileri kurulum farkları yüzünden yenilendi. İnsan düzeltmesi: inceleme bekliyor.
**Harcanan süre:** İnsan: ölçülmedi · YZ ile çalışma: ~1,5 saat (oturum süresi, 27.12.2026)
**Kanıt:** k6 37.831 istek, hata 0; Lighthouse 30 koşu.

## 25. SonarCloud güvenlik ve güvenilirlik bulgularının düzeltilmesi (30.12.2026)

**Model ve sürüm:** Claude Opus 5.6 (Claude Code, bulut oturumu)
**Kullanılan adım(lar):** Statik analiz, kod düzeltme, birim testi yazımı
**Verilen bağlam:** main `34833ec`; [SonarCloud #419 kaydı](../ortam/testler/metrik-karsilastirma/sonar/NOT.md); SonarCloud projesi giriş istediği için aynı kapsam yerel SonarQube Community 26.12'de tarandı
**Yapılan iş:** `S5693`: dosya yöneticisi sabit 1 GiB yerine sunucunun yükleme sınırını (`GET /file-drafts/limits`) kullanıyor, aşan dosyayı göndermeden reddediyor. `S2077`: aktarım aracının sayaç güncellemesi parametreli sorguya çevrildi. `S3903`: `MigrationSteps` ad alanına ve kendi dosyasına taşındı. `S6966`: üç eşzamanlı çağrı `await` ile değiştirildi.
**Yapılan düzeltmeler:** İlk sürüm PR'ın e2e denetiminde düştü: yeni sınır isteği tarayıcı betiğinin (`file-api.js`) izin listesinde yoktu, dosya yükleme çalışmıyordu. Uç listeye eklendi, `file-api.test.mjs`'ye iki test yazıldı. Yeni kod kapsamı %69,2 çıktığı için (eşik %80) aktarım aracına `MigrationCommandTests` (4 test) eklendi. İnsan düzeltmesi: inceleme bekliyor.
**Harcanan süre:** İnsan: ölçülmedi · YZ ile çalışma: ~0,4 saat (oturum süresi, 30.12.2026)
**Kanıt:** PR #306. Yerel SonarQube: bug 1 → 0, güvenlik 2 → 0. Birim 1082/1082; entegrasyon 960 geçti, 2 atlandı; JS 180/180; Playwright 59 geçti, 1 atlandı. SonarCloud sonucu PR analizinde doğrulanacak.
