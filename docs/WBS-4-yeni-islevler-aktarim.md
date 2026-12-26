# WBS-4 Yeni İşlevlerin Geliştirilmesi ve Moodle Verisinin Aktarımı

Bu iş paketi Moodle'da bulunmayan işlevleri (ADV danışmanlık, PLAN eğitim planı, dosya geri alma) ve GRD-FR-04'ü geliştirir, Moodle verisini yeni sisteme aktarır ve regresyon testlerini CI'a bağlar. Kapsam ve sahipler WBS-4–7 iş bölümüne (01.12.2026) göredir. Önceki karar: Moodle'da var olan işlevler WBS-3'te, yeni işlevler ve veri aktarımı WBS-4'te geliştirilir ([WBS-1 §9](WBS-1-analiz.md)).

Herkes yalnızca kendi bölümünü düzenler. Her bölümde [WBS-2 §4.3](WBS-2-tasarim.md) şablonuyla yapay zekâ kaydı bulunur; yalnızca YZ ile harcanan gerçek süre yazılır. Gereksinim ve test bağlantıları [izlenebilirlik.md](izlenebilirlik.md) dosyasında tutulur, özellik bazında dönüşüm kayıtları [donusum/](donusum/_sablon.md) altındadır.

## 0. Ekipçe alınan kararlar

Kaynak: WBS-4–7 iş bölümü, "Ekipçe alınan kararlar". ADV arayüz imzaları: [ADV ortak sözleşmeleri](ADV-Ortak-Sozlesmeler-v3.md).

| Konu | Karar |
| --- | --- |
| Parolalar | Moodle özetleri Identity biçimine uymaz. Eski özeti tanıyan özel `IPasswordHasher`; ilk girişte `SuccessRehashNeeded` ile yeni biçime geçilir. Özet biçimi önce eski veritabanından kontrol edilir. |
| Kimlikler | Aktarım, örnek veri yüklemesi kapalı boş bir veritabanına yapılır; Moodle id'leri korunur. |
| Roller ve kayıt yöntemleri | Aynı derste birden fazla rolde en yetkili rol seçilir. Self ve manuel kayıt tek yönteme düşer (CRS-FR-06 sapması onaylandı). Kaybolan bilgi "bilinçli sadeleştirme" olarak raporlanır. |
| Kontenjan | ADV'de ders başına ayrı tablo. Sayım: rol Student, askıda değil, süresi dolmamış kayıtlar; ileri tarihli kayıtlar dahil (K2, 06.12.2026 güncellemesi, §1.12); bekleyen talepler sayılmaz. Onayda kontenjan kilit altında yeniden kontrol edilir; doluysa `409`. Kilit yöntemi K1 ile ders başına ADV danışma kilidi oldu ([ADV ortak sözleşmeleri §6](ADV-Ortak-Sozlesmeler-v3.md#6-kontenjan-kilit-protokolü-k1-kesin)). |
| Ön şart tamamlama | ADV'de "tamamlanan dersler" tablosu (öğrenci, ders, tarih, kaynak); öğretmen veya yönetici işaretler. Moodle `course_completions` aktarımla taşınır. |
| ADV-BR-01 | Karar bilgileri ADV kayıt talebinde. CRS kayıt tablosuna `EnrolledBy`, `EnrolledAt`; aktarımda `user_enrolments.modifierid` ve `timecreated` ile doldurulur (eski kayıtlarda boş olabilir). |
| ADV ortak arayüzleri | `IPrerequisiteQuery` (PLAN da kullanır), `ICapacityQuery`, `IEnrolmentRequestService`, `IAdvisorDecisionService`, `ICourseEnrolmentCommand`. |
| Onayda yetki | Onaylanmış talepte yetkiyi ADV kontrol eder; `ICourseEnrolmentCommand` ile kayıtta CRS `course.role.assign` yetkisini tekrar kontrol etmez. |
| Dosya özetleri | Moodle SHA-1, yeni sistem SHA-256; aktarımda her dosya okunup yeniden özetlenir. |
| K6 statik analiz | İki sistem SonarCloud ile ölçülür. Kapsam: iki sistemde karşılığı olan üretim kodu; testler, migration'lar, üretilmiş kod ve üçüncü taraf kütüphaneler hariç. Moodle'da yalnızca proje kapsamındaki modüller taranır, taranan dosya listesi rapora yazılır. |

**Kapsam dışı:** ASG gecikme hatırlatması (ankette öneri olarak çıktı, ekip kararıyla alınmadı; nihai raporda belirtilir).

Her bölüm aşağıdaki alt başlıkları kullanır:

- **Kapsam ve gereksinimler:** gereksinim kimlikleri, sınıf (K/D/Y) ve öncelik (M/S/C).
- **Tasarım:** veri modeli, API, yetki, bağlı arayüzler (hazır değilse sahte gerçekleme).
- **Uygulama:** sınıflar, uçlar, tablolar, migration'lar, PR'lar.
- **Testler:** birim, entegrasyon, kabul testleri ve sonuçları (yalnızca çalıştırılmış koşular).
- **YZ kaydı:** WBS-2 §4.3 şablonu.
- **Sınırlılıklar.**

## 1. ADV 1: Ön şart, kontenjan ve ders tamamlama (Sinem)

ADV veri modeli, beş ortak arayüz ve sahte gerçeklemeleri; ADV-FR-01, 02, 03, 06; ADV-BR-01–04; "tamamlanan dersler" tablosu ve `course_completions` aktarım adımı; CRS `EnrolledBy`/`EnrolledAt` ve `ICourseEnrolmentCommand`; ön şart tanımlama ve öğrenci kayıt talebi sayfaları.

**Güncel durum.** CRS kayıt denetim alanları ve ADV 1 servisleri main’dedir (§1.7–1.9). Gerçek Moodle aktarımında kaynak tamamlama sayısı 0, dolu aktarımın kanıtı sentetiktir (§1.10). Yönetim servisleri ve arayüzleri §1.11, §1.14 ve §1.16’da, öğrenci talep API’si ve arayüzü §1.13 ve §1.15’tedir. #184 ret ayrıntısına PLAN alternatiflerini ekledi. Yeni sistem kabul kanıtları [#183 üçüncü koşu](../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md) ve [#185 T-ADV-07 raporu](../ortam/testler/adv-kabul/2026-12-09-t07/report.md) bağlantılarındadır. ADV 1 K sınıfı Moodle karşılaştırması #186 ile tamamlandı. T-ADV-06 ve T-ADV-BR01 **Aynı**, T-ADV-06-TF **Fark**, T-ADV-BR02 ve T-ADV-BR04 **Kısmen**. [#186 karşılaştırma raporu](../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md)

### 1.1 Kapsam ve gereksinimler

| Kimlik | Sınıf | Öncelik | Bu bölümdeki durum |
| --- | --- | --- | --- |
| ADV-BR-01 | K | M | CRS tarafı yapıldı: kayıt satırında kaydı yapan ve kayıt zamanı tutuluyor. Otomatik onayda talep, karar zamanıyla `AutoApproved` olarak kaydedilir (§1.9). Kendi kayıt ve elle kayıt için T-ADV-BR01 Aynı. Danışman karar bilgisi ADV-FR-05 altında izlenir. [#186 karşılaştırma raporu](../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |
| ADV-FR-01 | Y | M | Servis ve API (§1.14) ile yönetim sayfası (#175, §1.16) main’de. T-ADV-01 geçti. [#183 üçüncü koşu](../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md) |
| ADV-FR-02, 03, 06 | Y/Y/K | M/S/M | Servis, API (#158) ve öğrenci sayfası (#178) main’de. T-ADV-02, 03 ve 06 yeni sistemde geçti. FR-06 karşılaştırmasında standart dolu ders senaryosu Aynı, kontenjan sayımı fark senaryosu Fark. [#186 karşılaştırma raporu](../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) [#183 üçüncü koşu](../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md) |
| ADV-BR-02 | K | — | CRS kaydı benzersiz. Aynı derste ikinci bekleyen talep `409 adv_request_pending` ile reddediliyor, eşzamanlı gönderimde de (§1.9). T-ADV-BR02 Kısmen. [#186 karşılaştırma raporu](../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |
| ADV-BR-03 | K | — | Kontenjan kontrolü K1 kilidi altında (§1.8, §1.9). Kontenjan yönetimi servisi ve API'si var (§1.11). Yönetim arayüzü #165 ile main’de. T-ADV-06 Aynı, T-ADV-06-TF bilinçli Fark. [#186 karşılaştırma raporu](../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |
| ADV-BR-04 | K | — | Talebi yalnız sahibi, atanmış danışmanı ve site yöneticisi görüyor (§1.9). `adv.request.create` öğrenci talep ucunda ders bağlamında uygulanıyor (#158). `adv.capacity.manage` ayar uçlarında ders bağlamında uygulanıyor (§1.11). `adv.prerequisite.manage` ön şart yazım uçlarında ders bağlamında uygulanıyor (§1.14). Danışman kararı yetkisi ADV 2’dedir (§2). T-ADV-BR04 Kısmen. [#186 karşılaştırma raporu](../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) |

Ekip kararı (§0, ADV-BR-01): CRS kayıt tablosuna `EnrolledBy` ve `EnrolledAt` eklenir. Aktarımda bu alanlar `user_enrolments.modifierid` ve `timecreated` ile doldurulur, eski kayıtlarda boş olabilir. Mevcut elle kayıt ucunun da bu alanları doldurması Sinem'in önerisidir (U-10) ve ekip cevabı bekliyor. **Güncelleme (10.12.2026):** ekip U-10'u karara bağladı; karar üç kayıt yolunda uygulandı; `EnrolledAt` #196 ile `TimeProvider`'dan okunur. Kapsam ve kanıt [ADV.md §4](donusum/ADV.md#4-kaydı-yapan-ve-kayıt-zamanı-adv-br-01-adv-1-tarafı) bölümündedir.

### 1.2 Tasarım

- **Veri modeli:** `crs_enrolments` tablosunda iki yeni nullable sütun var. `EnrolledBy` (`integer`) AUTH kullanıcı kimliğidir. Kullanıcı başka bağlamda olduğu için FK yok. `EnrolledAt` (`timestamp with time zone`) UTC zamandır. Varsayılan değer yok. Migration öncesi satırlar ve örnek veri `null` kalır; geçmiş bilgi uydurulmaz. [CRS veritabanı](crs-veritabani.md#kaydı-yapan-ve-kayıt-zamanı-adv-br-01)
- **Yazma kuralı:** Değerleri yalnızca `CrsService.EnrolAsync` yazar, o da yalnızca kayıt oluşturulurken. `EnrolledBy` oturumdaki kullanıcıdır (kaydedilen kullanıcı değil), `EnrolledAt` sunucu zamanıdır. Rol, durum ve tarih güncellemeleri bu alanları değiştirmez.
- **API:** Kayıt yanıtları `enrolledBy` ve `enrolledAt` döndürür. İstemci bu alanları `POST` veya `PATCH` gövdesinde gönderirse bilinmeyen alan olarak `400` alır. [CRS API](crs-api.md)
- **Olay:** `enrolment.created` olayının `ChangedFields` listesi yeni sütunları içerir. Güncelleme olaylarında görünmezler, çünkü değişmezler.

### 1.3 Uygulama

| Katman | Dosyalar |
| --- | --- |
| Domain | `src/Moodle.Domain/Courses/CourseEntities.cs` (`CourseEnrolment.EnrolledBy`, `EnrolledAt`) |
| Veri erişimi | `src/Moodle.Infrastructure/Courses/CrsDbContext.cs`; migration `src/Moodle.Infrastructure/Courses/Migrations/20261205134752_CrsEnrolmentAudit.cs` (yalnız `AddColumn`/`DropColumn`, veri güncellemesi yok) ve model anlık görüntüsü |
| Servis | `src/Moodle.Infrastructure/Courses/CrsService.cs` (`EnrolAsync` oluşturmada yazar; geçersiz kullanıcı kimliği veritabanına gitmeden reddedilir) |
| API | `src/Moodle.Api/Courses/CrsEndpoints.cs` (`POST /courses/{id}/enrolments` oturum kullanıcısını iletir) |

**PR durumu:** Migration PR'ı henüz açılmadı. Değişiklikler yerel `sinem/crs-enrolment-audit` dalında ve commit edilmemiş durumda. Dal uzak depoya gönderilmedi.

### 1.4 Testler

Yeni koşu, 05.12.2026, yerel çalışma ağacında (`0651a2a` tabanı ve commit edilmemiş değişiklikler):

| Test | Kapsam | Sonuç |
| --- | --- | --- |
| `CrsEnrolmentAuditTests` (birim) | Sütunların nullable, varsayılansız ve FK'siz olması; geçersiz kullanıcı kimliğinin veritabanına gitmeden reddi | 4/4 başarılı |
| `CrsEnrolmentAuditPostgresTests` (entegrasyon, gerçek PostgreSQL) | Elle kayıtta oturum kullanıcısı ve sunucu zamanı yazılır. İstemci alanları gönderemez ve değiştiremez. Durum, rol ve tarih güncellemeleri ilk değerleri korur. Eski satırlar güncelleme sonrası `null` kalır. Servis çağıranın verdiği değerleri yok sayar. Migration nullable sütun ekler ve mevcut satırları `null` bırakır. | 6/6 başarılı |
| CRS entegrasyon koşusu (regresyon) | Mevcut CRS testleri | 212/212 başarılı (aynı gün, geliştirme sırasında; bu bölüm yazılırken yeniden çalıştırılmadı) |

Bağımsız WBS-5 karşılaştırması yapılmadı. Aktarılmış veriyle doğrulama, aktarım adımı yazılınca yapılabilir.

### 1.5 YZ kaydı

**Model ve sürüm:** Claude Code (Claude Opus 5.5).
**Kullanılan adım(lar):** Kodun anlaşılması (CRS kayıt akışı, olay tetikleyicisi), Moodle kaynağında `modifierid` yazımının doğrulanması, hedef dilde kod üretme, migration üretimi (`dotnet ef`) ve gözden geçirme, test senaryosu üretme, belge güncelleme.
**Verilen bağlam:** WBS-4–7 iş bölümündeki ADV-BR-01 kararı, [ADV ortak sözleşmeleri](ADV-Ortak-Sozlesmeler-v3.md) U-1 ve U-10, mevcut CRS kodu ve testleri, Moodle 5.3.1 `enrollib.php`.
**Yapılan iş:** İki alan, migration, servis ve uç değişikliği, 4 birim ve 6 entegrasyon testi, CRS API ve veritabanı belgeleri.
**İnsan kararları:** Kapsam yalnız CRS alanları ve elle kayıt ucuyla sınırlandı (`ICourseEnrolmentCommand`, ADV servisleri ve K-1…K-7 hariç). Eski kayıtlar için bilgi uydurulmadı. Seray'ın aktarım koduna dokunulmadı.
**İnsan incelemesi:** Henüz yapılmadı (döngüsel kural).
**Harcanan süre:** Ölçülmedi.
**Kanıt:** Yerel `sinem/crs-enrolment-audit` dalı; ayrıntılı kayıt [CRS veritabanı](crs-veritabani.md#kaydı-yapan-ve-kayıt-zamanı-adv-br-01) belgesinde.

### 1.6 Sınırlılıklar

- **ADV-BR-01 tamamlanmadı.** Karar bilgisini taşıyan ADV kayıt talebi ve onaylanan talebi kaydeden `ICourseEnrolmentCommand` yok. Komut gerçeklemesi aynı alanları ayrıca yazmalıdır.
- **`modifierid` son düzenleyeni gösterebilir.** Moodle `user_enrolments.modifierid` alanını kayıt oluşturulurken yazar (`public/lib/enrollib.php:2145-2147`), ancak `update_user_enrol()` her güncellemede üzerine yazar (`public/lib/enrollib.php:2261-2262`). Yeni sistemde `EnrolledBy` yalnız ilk kaydı yapanı tutar. Ekip kararındaki `modifierid → EnrolledBy` eşlemesi değiştirilmedi. Bu yüzden sonradan güncellenmiş Moodle kayıtlarında aktarılan değer, ilk kaydı yapanı değil son değiştireni gösterir. Moodle satırında ilk kaydı yapanı ayrıca tutan bir alan yok. `timecreated → EnrolledAt` eşlemesinde bu sorun yok. Bu fark aktarımın kaybolan veya değişen bilgi raporunda belirtilmeli (Seray, §4.6). [ADV ortak sözleşmeleri §7](ADV-Ortak-Sozlesmeler-v3.md)
- **U-10 açık.** Elle kayıt ucunun da alanları doldurması ekip kararı değil, uygulanmış bir öneridir. **Güncelleme (10.12.2026):** ekip kararıyla kapandı; karar üç kayıt yolunda uygulandı, `EnrolledAt` `TimeProvider` kullanır (#196, [ADV.md §4](donusum/ADV.md#4-kaydı-yapan-ve-kayıt-zamanı-adv-br-01-adv-1-tarafı)).
- Örnek veri kayıtları ve migration öncesi satırlar `null` döner. Arayüzde bu alanlar gösterilmiyor.

### 1.7 ADV iskeleti ve veritabanı altyapısı (06.12.2026)

**Kapsam:** Ekip arkadaşlarının (ADV 2, PLAN) üzerine kurabileceği kararlı iskelet. ADV gereksinimlerinin hiçbiri bu adımla karşılanmış sayılmaz; gerçek davranış sonraki aşamadadır.

| Katman | Dosyalar |
| --- | --- |
| Domain | `src/Moodle.Domain/Advising/AdvisingEntities.cs` (5 varlık; `CourseCapacity.RequiresAdvisorApproval`, K5), `AdvisingEnums.cs`, `PrerequisiteKind.cs` |
| Application | `Abstractions/ICourseEnrolmentCommand.cs` (`AllowOverCapacity`, K3), `Advising/AdvisingContracts.cs` (`adv_prerequisite_no_longer_met`, K7), `IEnrolmentRequestService.cs`, `IAdvisorDecisionService.cs` |
| Veri erişimi | `src/Moodle.Infrastructure/Advising/AdvDbContext.cs`, migration `Migrations/20261205210659_InitialAdv.cs`, `AdvCourseCapacityLock.cs` (K1), `AdvDatabaseConfiguration.cs`, `AdvDbContextFactory.cs`; `DependencyInjection.cs` ve `Program.cs` (`Database:Initialize` ile migration) |
| Sahteler | `src/Moodle.Infrastructure/Fakes/FakeAdvisingState.cs`, `FakeCourseEnrolmentCommand.cs`, `FakeEnrolmentRequestService.cs`, `FakeAdvisorDecisionService.cs`; yalnızca `useDevelopmentFakes` ile çözülür, aksi halde açık hata |

**Testler (06.12.2026, `623ede2` tabanı ve commit edilmemiş değişiklikler):**

| Test | Kapsam | Sonuç |
| --- | --- | --- |
| Birim (tamamı; `AdvSkeletonTests`, `ArchitectureTests`, `PlanAdvFakesConfigurationTests` dahil) | Sözleşme türleri, sahtelerin kontrol sırası, K2 sayımı, K3 aşım ve logu, K7 yeniden kontrolü, DI'de sahtelerin yalnızca geliştirmede çözülmesi, katman kuralları | 587/587 başarılı |
| `AdvPostgresTests` (gerçek PostgreSQL 17) | Migration ve bekleyen model değişikliği olmaması, beş tablo, K5 varsayılanı, benzersiz/kısmi benzersiz indeksler, 10 CHECK ihlali, K1 kilidi (transaction zorunlu, aynı ders sıralanır, başka ders bağımsız, aynı bağlantıda yeniden alınabilir) | 16/16 başarılı |
| `ApiSmokeTests`, `PostgresContainerTests` | API ayağa kalkışı | 5/5 başarılı |

**YZ kaydı:** Model ve sürüm: Claude Code (Claude Opus 5.5). Kullanılan adımlar: güncel main ile farkın incelenmesi ve DI çakışmasının çözümü (İrem'in PLAN kaydı korundu), CRS ders kilidinin incelenmesi ve K1 kilit protokolünün gerekçelendirilmesi, hedef dilde kod üretme, migration üretimi (`dotnet ef`) ve gözden geçirme, test senaryosu üretme, sözleşme belgesinin güncellenmesi. Verilen bağlam: K1–K7 ekip kararları, ADV ortak sözleşmeleri v3, mevcut CRS/GRD kodu ve testleri. İnsan kararları: K1 için tek sahipli ADV danışma kilidi seçimi kullanıcıya raporlandı; dalın origin/main'e fast-forward edilmesini kullanıcı onayladı; commit, push ve PR kullanıcıda. İnsan incelemesi: henüz yapılmadı. Harcanan süre: ölçülmedi.

**Kalan bağımlılıklar:** CRS `ICourseEnrolmentCommand` gerçeklemesi (CRS ders kilidi, K2 sayımı, K3 logu) ve CRS elle kayıt ucunun Student kayıtlarında §6 protokolüne bağlanması; ADV 1 gerçek servisleri (`IPrerequisiteQuery`, `ICapacityQuery`, `IEnrolmentRequestService`); ADV 2 gerçek `IAdvisorDecisionService` (Fatma Zehra); PLAN'ın üç kaydının gerçek ADV servislerine yönlendirilmesi; `course.deleted` için ADV uzantısı (U-8).

### 1.8 Gerçek CRS kayıt komutu ve K1 protokolü (06.12.2026)

**Kapsam:** `ICourseEnrolmentCommand`'ın gerçek CRS gerçeklemesi ve CRS yazımlarının §6 kilit protokolüne bağlanması. ADV 1 talep servisleri ve U-8 bu adımda yok.

| Katman | Dosyalar |
| --- | --- |
| Application | `Abstractions/IStudentCapacityGate.cs` (K1'in ADV ayağı) |
| Infrastructure | `Courses/CrsCourseEnrolmentCommand.cs` (CRS ders kilidi altında mevcut kayıt → K2 sayımı → ekleme, `EnrolledBy`/`EnrolledAt`; K3 aşım logu), `Advising/AdvStudentCapacityGate.cs` (ADV kilidi, sınır, aynı veritabanı doğrulaması), `Courses/CrsService.cs` (elle Student kaydı ve etkin Student'a dönüşen güncellemeler kapıdan geçer), `DependencyInjection.cs` (production'da gerçek komut; K6 kaydı korunur) |

**Kapatılan açık konular:** tam paket son durumda çalıştırıldı (aşağıda); yeniden etkinleştirme yarışı kapatıldı (sonucu etkin Student olan her gerçek yazım kilit altında yeniden okunur); K6 ile DI örtüşmesi giderildi (`AdvDatabaseConfiguration` korunur, aynı veritabanı kapıda doğrulanır). `StartsAt` ile kendiliğinden etkinleşme sözleşmeyle uyumludur; davranış değişikliği K2 kararını değiştirir ve ekip kararı bekler ([sözleşme §6](ADV-Ortak-Sozlesmeler-v3.md#6-kontenjan-kilit-protokolü-k1-kesin)).

**Testler (06.12.2026, `d886777` tabanı ve commit edilmemiş değişiklikler):** `CrsCourseEnrolmentCommandPostgresTests` 13/13. Kapsam: idempotent tekrar, çakışan kayıtlar, K2 sayımı, hata kodları, tetikleyiciyle zorlanan hatada rollback ve kilidin bırakılması, 12 eşzamanlı kayıtta kontenjan, son koltuk, elle ↔ ADV yarışı, K3 logu, ADV kilidini bekleyen yeniden etkinleştirme, eski okumayla yeniden etkinleştirme, farklı veritabanının reddi, kilit sırası ve self-deadlock olmaması. `AdvStudentCapacityGateTests` (birim) 7/7. Son durumda tam paketler: birim 643/643; entegrasyon 559 başarılı, 0 başarısız, 1 atlanan (ClamAV, `CLAMAV_TEST_HOST` yok).

**YZ kaydı:** Model ve sürüm: Claude Code (Claude Opus 5.5). Kullanılan adımlar: güncel main ile farkın incelenmesi, onaylı fast-forward ve DI çakışmasının K6 korunarak çözümü, hedef dilde kod üretme, PostgreSQL eşzamanlılık testleri, belge güncelleme. İnsan kararları: fast-forward ve `stash apply` sırası kullanıcı onayıyla yapıldı; `StartsAt` konusu ekip kararına bırakıldı. İnsan incelemesi: henüz yapılmadı. Harcanan süre: ölçülmedi.

### 1.9 ADV 1 gerçek servisleri (06.12.2026)

**Kapsam:** `IPrerequisiteQuery`, `ICapacityQuery`, `IEnrolmentRequestService` ve `IAdvisorAssignmentQuery` için gerçek servisler. Arayüzler değişmedi. API, sayfalar, ön şart/kontenjan yönetimi ve U-8 bu adımda yok; `course_completions` aktarımı ayrı çalışmadır (§1.10).

| Servis | Dosya | Davranış |
| --- | --- | --- |
| `IPrerequisiteQuery` | `src/Moodle.Infrastructure/Advising/AdvPrerequisiteQuery.cs` | Doğrudan kurallar `CompletedCourse` kayıtlarına karşı değerlendirilir; bilinmeyen ders `CourseNotFound`; toplu sürüm her benzersiz ders için sonuç döner (PLAN, K7) |
| `ICapacityQuery` | `AdvCapacityQuery.cs` | Sınır ADV'den (satır yoksa sınırsız), K2 sayımı CRS'den; bilinmeyen ders sonuçta yok; kilitsiz anlık görüntü |
| `IAdvisorAssignmentQuery` | `AdvAdvisorAssignmentQuery.cs` | Öğrencinin etkin ADV ataması (K4; PLAN ve ADV 2) |
| `IEnrolmentRequestService` | `AdvEnrolmentRequestService.cs` | §5.5 kontrol sırası; danışman onayı ders bazlı (K5) → Pending; aksi halde Pending commit edilir, K1 kapısı altında komut ve talep güncellemesi (§6); yarım kalan otomatik onay tamamlanır; talep kilit beklenirken eşzamanlı bir gönderimle tamamlanmışsa kilit altında yeniden okunur ve hatasız döner; başarısız komutta engelleyici satır kalmaz; talep sahibi, atanmış danışman ve site yöneticisi okuyabilir |

DI: üretimde gerçek servisler, geliştirme sahteleri açıkken sahteler. PLAN'ın üç kaydı artık üretimde gerçek ADV servislerine çözülür; `PlanAdvFakesConfigurationTests` buna göre güncellendi. `IAdvisorDecisionService` (ADV 2) hâlâ yalnızca sahtedir.

**Testler (06.12.2026, `011f1f6` tabanı ve commit edilmemiş değişiklikler):** `AdvServicesPostgresTests` 11/11. Kapsam: ön şart değerlendirmesi (tekli/toplu, bilinmeyen ders, geçersiz kullanıcı), K2 sayımı, danışman ataması, 401/404 (gizli ders dahil), 422 mesajında ders adı, yumuşak uyarılı otomatik onay ve `EnrolledBy`, K5 Pending ve eşzamanlı çift gönderim, çakışan kayıt ve dolu ders, 8 eşzamanlı otomatik onayda tam 2 kayıt ve artık Pending satırı kalmaması, yarım kalan onay, kilit beklenirken eşzamanlı tamamlanan otomatik onay (düzeltmeden önce başarısızdı), başarısız komut, K4 görünürlük. Tam paketler (son düzeltmeden önce): birim 643/643; entegrasyon 569 başarılı, 0 başarısız, 1 atlanan (ClamAV, `CLAMAV_TEST_HOST` yok).

**Ekip kararı gerektiren konular:** (1) K4 `adv.request.create`: sözleşme §5.5'teki kontrol sırasında 403 yok; servis oturumu olan her kullanıcının kendi adına talep vermesine izin verir. "Öğrenci" sistemde nasıl tanımlanacak (ör. etkin danışman ataması şartı)? (2) Zehra'nın ihtiyaç duyabileceği "danışmanın öğrencilerini listele" gibi `IAdvisorAssignmentQuery` genişletmeleri ve bu arayüzün 6. ortak arayüz olup olmayacağı (WBS-4 §3) ekip kararıdır; arayüz değiştirilmedi.

**YZ kaydı:** Model ve sürüm: Claude Code (Claude Opus 5.5). Kullanılan adımlar: sözleşme ve görev dağılımının incelenmesi, hedef dilde kod üretme, PostgreSQL eşzamanlılık testleri, belge güncelleme. İnsan kararları: kapsam ADV 1 servisleriyle sınırlandı (U-8, aktarım, `StartsAt` hariç). İnsan incelemesi: henüz yapılmadı. Harcanan süre: ölçülmedi.

### 1.10 Ders tamamlama verisinin aktarımı (Sinem)

`CourseCompletionsStep`, WBS-4 aktarım sözleşmesine göre `m_course_completions` kayıtlarını `adv_completed_courses` tablosuna taşır. [ADV ortak sözleşmeleri §7](ADV-Ortak-Sozlesmeler-v3.md#7-aktarım-eşlemesi-wbs-4)

| Kaynak | Hedef ve kural |
| --- | --- |
| `id` | `CompletedCourse.Id` korunur ve `migration_id_map` tablosuna `adv.completed_courses` eşlemesi yazılır. Açık kimliklerle eklemeden sonra hedef kimlik dizisi ileri alınır. |
| `userid`, `course` | `auth.users` ve `crs.courses` eşlemelerinden `StudentUserId` ve `CourseId` bulunur. Eşleme yoksa satır atlanır ve nedeni kayıp bilgi raporuna yazılır. |
| `timecompleted` | Pozitif Unix saniyesi UTC `CompletedAt` değerine çevrilir. Boş ve sıfır değerler tamamlanmamış sayılır. Kaynak `MoodleImport` olarak kaydedilir. |
| `timeenrolled`, `timestarted`, `reaggregate` | Hedefte karşılıkları olmadığı için kayıp bilgi raporuna yazılır. |

Değişmiş tamamlama tarihi güncellenir. Aynı kaynakla ikinci koşuda yeni satır eklenmez. Hedef kimliği veya öğrenci-ders çifti çakışırsa adım hata verir ve elle eklenmiş kayıt korunur. Deneme modu hedef satırları, kimlik dizisini ve kalıcı eşlemeleri değiştirmez.

**CLI doğrulaması (06.12.2026, main `428a126`).** Ortak CLI'da `AdvDbContext` hedef bağlantısıyla kayıtlı. `--only adv.completed_courses` seçimi `auth.users` → `crs.categories` → `crs.courses` → `adv.completed_courses` sırasıyla çalıştı. Kaynak ve hedef ayrı geçici PostgreSQL 17 veritabanlarıydı ve kaynakta örnek veri kullanıldı. CLI derlemesi başarılı, uçtan uca test 1/1 geçti. [CLI kaydı](../src/Moodle.Migration/Program.cs) · [Adım entegrasyon testi](../tests/Moodle.IntegrationTests/CourseCompletionsMigrationTests.cs)

| Koşu | ADV sonucu | Kanıt |
| --- | --- | --- |
| Deneme | 3 kaynak satırı, 1 öngörülen ekleme, 2 atlama. Hedef modül tablolarına ve kimlik eşleme satırlarına veri yazılmadı. | [Markdown](../ortam/testler/aktarim/evidence/adv-course-completions/dry/report.md) · [JSON](../ortam/testler/aktarim/evidence/adv-course-completions/dry/report.json) |
| İlk aktarım | 1 tamamlama eklendi, 2 satır atlandı (tamamlanmamış kayıt ve eşlemesi olmayan kullanıcı). Kimlik, kullanıcı/ders eşlemeleri, UTC tarih ve `MoodleImport` kaynağı doğrulandı. | [Markdown](../ortam/testler/aktarim/evidence/adv-course-completions/first/report.md) · [JSON](../ortam/testler/aktarim/evidence/adv-course-completions/first/report.json) |
| Tekrar | 0 ekleme, 0 güncelleme, 3 atlama. Hedefte tek tamamlama kaydı kaldı. | [Markdown](../ortam/testler/aktarim/evidence/adv-course-completions/second/report.md) · [JSON](../ortam/testler/aktarim/evidence/adv-course-completions/second/report.json) |

**Gerçek Moodle kurulumuyla koşu (07.12.2026, main `d734aee`; ayrıntı §4.4).** Kaynak izole bir Moodle 5.3.1 kurulumudur (`cfe123f2`, `moodle-docker`, PostgreSQL 17). İçindeki veri ekip örnek verisi senaryosundan ([`ortam/ornek-veri.feature`](../ortam/ornek-veri.feature)) gelir. Hedef boş PostgreSQL 17'dir; şema migration'larla kuruldu. Ortak CLI tüm kayıtlı adımlarla üç kez koşuldu; üçü de çıkış kodu 0 ile bitti.

| Koşu | `adv.completed_courses` sonucu (kaynak / eklenen / güncellenen / atlanan / hata) | Kanıt |
| --- | --- | --- |
| Deneme | Succeeded, 0 / 0 / 0 / 0 / 0 | [Markdown](../ortam/testler/wbs4-auth-crs-gercek/dry-report.md) |
| İlk aktarım | Succeeded, 0 / 0 / 0 / 0 / 0 | [Markdown](../ortam/testler/wbs4-auth-crs-gercek/ilk-report.md) |
| Tekrar | Succeeded, 0 / 0 / 0 / 0 / 0 | [Markdown](../ortam/testler/wbs4-auth-crs-gercek/tekrar-report.md) |

**Kanıtın kapsamı ve sınırları:**
- **Kaynakta tamamlama kaydı yok.** 07.12 koşusunun kaynağında `m_course_completions` boştur; örnek veri senaryosu tamamlama ölçütü ya da kaydı oluşturmaz. Koşu yalnız adımın boş kaynakta hatasız çalıştığını ve hedefe bir şey yazmadığını gösterir. Dolu veride eşleme, tarih dönüşümü ya da kimlik koruma bu koşuyla doğrulanmış sayılmaz.
- **Özgün Moodle verisi.** Özgün Moodle volume'ünün 06.12.2026 soğuk kopyasında ASG/GRD doğrulamasının tablo envanteri `m_course_completions` ve tamamlama ölçütü tablolarını 0 satır olarak kaydetti ([envanter](../ortam/testler/asg-grd/aktarim-gercek/evidence/live-moodle-20261206.json)). O koşularda `adv.completed_courses` adımı çalıştırılmadı.
- **Bağımsız sayım yapılmadı.** 07.12 koşusunun bağımsız sayım betikleri (`kaynak-ozet.sql`, `hedef.sql`) tamamlama tablolarını kapsamaz; buradaki 0 değerleri adımın kendi raporundan gelir. Canlı Moodle veritabanında bağımsız bir tamamlama sayımı yapılmadı. Diğer adımlardaki alan karşılaştırması da tamamlama için yapılmadı.
- **Dolu veriyle aktarım yalnız sentetik test verisiyle doğrulandı:** yukarıdaki 06.12 CLI koşusu (3 kaynak satırı) ve `CourseCompletionsMigrationTests`.
- **U-8 ekip kararı onaylandı.** İrem, Zehra ve Seray [operasyonel prosedürü ve aktarım sonrası salt okunur kontrolü](#u-8-aktarım-sonrası-doğrulama) onayladı. Aktarım kodu ders silmenin yaşam döngüsü protokolüne katılmaz. [ADV sözleşmesi §6](ADV-Ortak-Sozlesmeler-v3.md)
- **Nihai kabul yapılmadı.** Gerekenler:
  - Nihai kabul hedefinde U-8 operasyonel prosedürünün uygulanması.
  - Kabul kaynağı olarak hangi Moodle kopyasının kullanılacağının kararı.
  - Dolu veride (sentetik olmayan) bir koşu, ya da boş kaynağın kabul kanıtı sayılması için ekip kararı.
  - Tamamlama tabloları için bağımsız kaynak ve hedef sayımı ile alan karşılaştırması.
  - Aktarımdan sonra, hedefte olmayan derse ya da kullanıcıya ait tamamlama kalmadığının kontrolü.
  - Üretime geçiş bu kapsamın dışındadır.
- **Güncelleme (10.12.2026, kontrollü yerel Moodle verisi):** ekip kararı doğrultusunda izole Moodle kopyasında öğretmen arayüzünden 3 gerçek tamamlama kaydı oluşturuldu ve ortak CLI ile boş hedefe aktarıldı. Bağımsız kaynak ve hedef sayımı, alan karşılaştırması (öğrenci-ders çifti, tamamlama zamanı, kimlik) ve eşlemesiz kayıt kontrolü bu kontrollü veride yapıldı; sonuç aynı, hata yok ([kanıt](../ortam/testler/adv-tamamlama-aktarim/NOT.md), [ADV.md §5](donusum/ADV.md#5-ders-tamamlama-verisi-ve-aktarımı)). Bu, üretim verisi üzerindeki kabul değildir. Açık kalanlar: kabul kaynağı olarak kullanılacak Moodle kopyasının kararı, nihai hedefte U-8 prosedürü ve o veride bağımsız mutabakat.

#### U-8 aktarım sonrası doğrulama

1. Tamamlama aktarımını üretime geçişten önce, ders silme kapalıyken çalıştır. Senkron silme, kuyruğa alma ve arka plan silme yollarını kapalı tut. Daha önce başlamış silmelerin ve ilgili `course.deleted` temizliğinin tamamlandığını doğrula.
2. Aktarım başarıyla tamamlandıktan sonra, silme işlemleri hâlâ kapalıyken aşağıdaki sorguyu CRS ve ADV tablolarını içeren **hedef PostgreSQL veritabanında** çalıştır. Salt okunur erişim kullan. Bu kontroller operasyonel prosedürdür. Aktarım kodu bunları zorlamaz ve ders yaşam döngüsü kilidi almaz.

```sql
BEGIN TRANSACTION READ ONLY;

WITH completion_check AS (
    SELECT
        ac."Id" AS completion_id,
        ac."CourseId" AS course_id,
        ac."StudentUserId" AS student_user_id,
        ac."Source" AS completion_source,
        c."Id" IS NULL AS missing_crs_course,
        EXISTS (
            SELECT 1
            FROM public.adv_enrolment_requests AS r
            WHERE r."CourseId" = ac."CourseId"
              AND r."CourseDeletedAt" IS NOT NULL
        ) AS has_course_deletion_history
    FROM public.adv_completed_courses AS ac
    LEFT JOIN public.crs_courses AS c ON c."Id" = ac."CourseId"
)
SELECT
    completion_id,
    course_id,
    student_user_id,
    completion_source,
    missing_crs_course AS is_problem,
    has_course_deletion_history
FROM completion_check
WHERE missing_crs_course OR has_course_deletion_history
ORDER BY is_problem DESC, course_id, completion_id;

COMMIT;
```

3. **Beklenen sonuç sıfır `is_problem = true` satırıdır.** CRS karşılığı olmayan her tamamlama, silme geçmişi bulunmasa da sorundur. `has_course_deletion_history` ders düzeyinde bağlam verir ve aynı öğrenciye ait bir talep gerektirmez. CRS karşılığı bulunan tamamlamanın yanında işaretli geçmiş talep olması yalnız inceleme bağlamıdır. Tarihsel talepler korunur ve tek başlarına yetim tamamlama sayılmaz. `EXISTS` birden çok talep olsa da tamamlamayı çoğaltmaz.
4. Sorunlu satır varsa üretime geçişi durdur ve silmeyi kapalı tut. Kimlikleri, kaynak eşlemesini ve olay temizliği durumunu ekiple incele. Bu sorgu veriyi değiştirmez. Kontrol sonucu ve ekip kararı geçiş kaydına işlenir.

**Sorgu doğrulaması (09.12.2026).** PostgreSQL 17.12 üzerindeki tam şemalı izole `moodle_k11` kopyasında sorgu salt okunur çalıştı ve 0 satır döndürdü. Kopyada 3 CRS dersi, 0 tamamlama ve `CourseDeletedAt` işaretli 0 talep vardı. [Aktarım raporundaki doğrulama kaydı](../ortam/testler/wbs4-auth-crs-gercek/ilk-report.md#u-8-salt-okunur-hedef-kontrolü-09122026)

### 1.11 Kontenjan ve danışman onayı ayarı yönetimi (06.12.2026)

**Blazor yönetimi (Sinem).** Ders detayındaki iki bağlantı ilgili yönetim API'sinin ders bağlamındaki yetki denetimi başarılı olduğunda görünür. Danışmanlık ayarlarında sınırsız kontenjan `null` gönderilir. `409 version_conflict` taslağı korur ve kullanıcı güncel sunucu ayarlarını yükledikten sonra yeniden kaydetmeyi seçer. Tamamlama yönetiminde sayısal kullanıcı kimliği ve UTC tamamlanma zamanı kullanılır. Manual kayıtlar düzenlenebilir ve silinebilir. MoodleImport kayıtları salt okunur. Tamamlama yazımlarında sürüm alanı ve etkin Student şartı yoktur.

**Kapsam:** Ders bazlı `MaxActiveStudents` ve `RequiresAdvisorApproval` (K5) için yönetim servisi ve API. Bu adımda yok: ön şart yönetimi, ders tamamlama yönetimi, öğrenci kayıt talebi API'si, sayfalar ve U-8.

| Katman | Dosya |
| --- | --- |
| Sözleşme | `src/Moodle.Application/Advising/ICourseAdvisingSettingsService.cs` (yeni dosya; beş ortak arayüz ve `AdvisingContracts.cs` değişmedi) |
| Servis | `src/Moodle.Infrastructure/Advising/AdvCourseAdvisingSettingsService.cs`; DI kaydı `DependencyInjection.cs` |
| API | `src/Moodle.Api/Advising/AdvEndpoints.cs` (`AdvAuthorization`, `AdvisingSettingsRequest`); `Program.cs` |

**API (geçici tasarım kararı):** WBS-2 §3.3.2 ve ADV ortak sözleşmeleri kontenjan yönetimi için yol tanımlamıyor. Aşağıdaki yollar geçici tasarım kararıdır ve ekip onayını bekler. **Güncelleme (10.12.2026):** ekip yolları mevcut haliyle kabul etti. Biçim mevcut sözleşmelere uyar: `/api/v1` öneki, `/courses/{courseId}/…` kaynak yolu, WBS-2 §3.6.4 hata gövdesi, GRD'deki gibi ilk kayıtta `version: 0` ve bilinmeyen alanda `400`.

| Metot | Yol | Gövde | Yanıt |
| --- | --- | --- | --- |
| GET | `/api/v1/courses/{courseId}/advising-settings` | — | `200 {courseId, maxActiveStudents, requiresAdvisorApproval, version}`. Satır yoksa `null`, `false`, `0` |
| PUT | `/api/v1/courses/{courseId}/advising-settings` | `{maxActiveStudents, requiresAdvisorApproval, version}`. Üç alan da zorunludur; `maxActiveStudents: null` sınırsız demektir | `200` güncel ayar |

**Yetki:** İki uç da `adv.capacity.manage` yeteneğini ders bağlamında ister (`ContextRef.ForCourse`). K4'e göre bu yetenek site yöneticisinde ve o dersin öğretmeninde vardır. CRS'de olduğu gibi AUTH yer tutucularıyla API açılmaz (`503 auth_not_ready`). Kontrol sırası: `401` → `403` → `422` → `404` → `409 version_conflict`. Yetkisiz kullanıcı dersin var olup olmadığını öğrenemez.

**Kilit ve veri bütünlüğü (K1, sözleşme §6 "Kontenjan / onay ayarı değiştirme"):** Yazım, ADV transaction'ında ders başına ADV kontenjan kilidini alır. Ardından dersin varlığını kilit altında yeniden doğrular. Ders satırı yoksa ya da bekleyen veya süren bir silme işi varsa (`crs_course_deletion_jobs`, CRS komutuyla aynı ölçüt) `404` döner. Sonra sürüm karşılaştırılır, satır eklenir ya da güncellenir ve commit edilir. CRS'de kilit alınmaz, düz okuma yapılır. Bu yüzden CRS ders kilidini tutan bir silme bu yazımı bekletmez, bu yazım da CRS'yi bekletmez. Kilit sırası §6 ile aynıdır. Süren bir otomatik onay ya da danışman onayı kapısı kilidi tuttuğu sürece ayar yazımı bekler. Kapının komuta verdiği sınır, komut dönene kadar bayatlamaz. Sınır kontenjandan sayılan öğrenci sayısının altına indirilebilir (K2, §1.12). Var olan kayıtlar çıkarılmaz (K2), yalnızca yeni kayıtlar engellenir.

**Testler (06.12.2026, `604ff0b` tabanı ve commit edilmemiş değişiklikler):** `AdvCourseSettingsTests` 7/7. Kapsam:
- `401` ve `403`; yetkinin `adv.capacity.manage` adıyla ve ders bağlamıyla sorulması; reddedilen yazımın iz bırakmaması.
- Varsayılanlar, sürüm artışı, eski sürümde `409`, `422` (sınır 0, negatif sürüm), eksik ya da bilinmeyen alanda `400`, bilinmeyen derste `404`.
- Sınırın etkin öğrenci sayısının altına indirilmesi.
- Aynı sürümle 6 eşzamanlı yazımda tek kazanan.
- Süren kapı bitene kadar yazımın beklemesi ve sonraki kapının yeni sınırı okuması.
- Kilit beklenirken silinen derste `404` ve hiçbir satır yazılmaması.
- Silme işi bekleyen derste `404`.

Ek koşular: birim 643/643; `ApiSmokeTests`, `AssignmentApiTests`, `AssignmentRevisionTests`, `CrsEndpointTests`, ADV ve PLAN entegrasyon testleri 190/190. Tam entegrasyon paketi bu adımda çalıştırılmadı.

**Bekleyen işler ve ekip kararları:**
- Ön şart yönetimi, ders tamamlama yönetimi ve öğrenci kayıt talebi API'si ekip kararlarına kadar bekletildi. Kararlar: tamamlama işaretleme yetkisi, döngüsel ön şart, aktarılan tamamlamaların silinmesi, yol adları ve K4 "öğrenci" tanımı.
- **Yetim kayıt riski (not; değiştirilmedi):** Danışman onayı gereken derste `AdvEnrolmentRequestService.SubmitAsync` Pending satırını ADV kilidi olmadan ekler. U-8 uzantısı silinen dersin taleplerini temizledikten sonra eklenen bir Pending satırı yetim kalabilir. Önerilen çözüm, eklemeyi ADV kilidi altında yapmak ve U-8 uzantısını §6 sırasına (talep satırları `FOR UPDATE` → ADV kilidi) bağlamaktır. U-8 ile ortak protokol kesinleşene kadar tek taraflı değiştirilmedi. Bu adımdaki ayar yazımı, U-8 uzantısı aynı ADV kilidini aldığı sürece yetim satır bırakmaz.

**YZ kaydı:** Model ve sürüm: Claude Code (Claude Opus 5.5). Kullanılan adımlar: sözleşme, WBS-2 API tasarımı ve U-8 etkisinin incelenmesi, hedef dilde kod üretme, API ve PostgreSQL eşzamanlılık testleri, belge güncelleme. İnsan kararları: kapsam kontenjan ve onay ayarıyla sınırlandı; ön şart yönetimi, tamamlama yönetimi, talep API'si ve U-8 bekletildi. İnsan incelemesi: henüz yapılmadı. Harcanan süre: ölçülmedi.

### 1.12 K2 güncellemesi: ileri tarihli Student kayıtları kontenjandan sayılır (06.12.2026)

**Karar:** Ekip görüşmesi sonucunda K2 değişti. Kontenjandan sayılan kayıt: rol Student, askıda değil, süresi dolmamış (`EndsAt` boş ya da gelecekte). Başlangıcı ileri tarihli kayıtlar artık sayılır. Askıdaki, süresi dolmuş ve diğer rollerdeki kayıtlar sayılmamaya devam eder. Böylece [sözleşme §6](ADV-Ortak-Sozlesmeler-v3.md#6-kontenjan-kilit-protokolü-k1-kesin)'daki `StartsAt` açık konusu kapandı: ileri tarihli kayıt yazıldığı anda kilit altında sayılır, tarihi gelince kendiliğinden etkinleşmesi loglanmayan aşım oluşturmaz.

| Dosya | Değişiklik |
| --- | --- |
| `src/Moodle.Infrastructure/Courses/CrsCourseEnrolmentCommand.cs` | Yeni `CountsTowardCapacity` koşulu, aynı koşulun sorgu biçimi `CountsTowardCapacityFilter` ve `CountCapacityStudentsAsync` (eski `CountActiveStudentsAsync`). `IsActiveStudent` değişmedi. K3 log metni "sayılan {Counted}/{Max}" oldu |
| `src/Moodle.Infrastructure/Advising/AdvCapacityQuery.cs` | Anlık görüntü komutla aynı sorgu koşulunu kullanır |
| `src/Moodle.Infrastructure/Courses/CrsService.cs` | Güncelleme, sonucu kontenjandan sayılan (ileri tarihli dahil) her gerçek yazımda K1 kapısından geçer. Aşım logu "sayılmayan → sayılan" geçişine bakar. Elle kayıt zaten her Student kaydında kapıdan geçiyordu; ileri tarihli kayıt artık logda da sayılır |
| `src/Moodle.Infrastructure/Fakes/FakeAdvisingState.cs`, `FakeCourseEnrolmentCommand.cs` | Geliştirme sahteleri aynı K2 sayımını kullanır |
| `ICapacityQuery.cs`, `ICourseEnrolmentCommand.cs`, `ICourseAdvisingSettingsService.cs` | Yalnızca belge yorumları. İmzalar değişmedi; `ActiveStudents` alan adı sözleşme uyumu için korundu, anlamı "kontenjandan sayılan" oldu |

**Değişmeyenler:** "Zaten kayıtlı", yarım kalan onay ve danışman kararları `IsActiveStudent` ile verilir. İleri tarihli kayıt bu kararlarda çakışan kayıttır (`ConflictingEnrolment`, `409 adv_enrolment_conflict`). Kilit sırası (ADV kilidi → CRS ders kilidi) ve K6 yapılandırması değişmedi. CRS'nin ASG/GRD için kullandığı "etkin öğrenci" listeleri (`CrsService` öğrenci sorguları) kontenjan sayımı değildir ve değişmedi.

**Testler (06.12.2026, `428a126` tabanı ve commit edilmemiş değişiklikler):** `CrsCourseEnrolmentCommandPostgresTests` ve `AdvServicesPostgresTests` 28/28. Güncellenenler: anlık görüntü testi (ileri tarihli kayıt artık sayılır) ve testlerdeki bağımsız sayım tanımı. Yeni regresyon testleri:
- İleri tarihli kayıt sayılır; anlık görüntü ile bağlayıcı sayım aynı sonucu verir. Aynı öğrenci için komut `ConflictingEnrolment` döner.
- Askıdaki, süresi dolmuş ve Teacher kayıtları ileri tarihli olsalar da sayılmaz.
- İleri tarihli elle kayıt kapıdan geçer ve aşım loglanır.
- Askıdan çıkan ya da rolü Student olan ileri tarihli kayıt kapıdan geçer ve aşım loglanır. Zaten sayılan kaydın güncellenmesi ve sayımdan çıkaran güncelleme log üretmez.

Tam paketler: birim 657/657; entegrasyon 593 başarılı, 0 başarısız, 1 atlanan (ClamAV, `CLAMAV_TEST_HOST` yok).

**YZ kaydı:** Model ve sürüm: Claude Code (Claude Opus 5.5). Kullanılan adımlar: K2 etki analizi, hedef dilde kod üretme, PostgreSQL regresyon testleri, sözleşme ve belge güncelleme. İnsan kararları: K2 değişikliği ekip kararıdır; kapsam K2 sayımıyla sınırlandı (U-8 ve diğer ADV yönetim görevleri hariç). İnsan incelemesi: henüz yapılmadı. Harcanan süre: ölçülmedi.

### 1.13 Öğrenci kayıt talebi API'si (07–08.12.2026; #158 ile main’de)

**Kapsam:** `IEnrolmentRequestService` için dört HTTP ucu ve K4 ile yarım kalan otomatik onay çakışması için dar kapsamlı kurtarma. İş kuralları serviste kalır; uçlar yalnızca oturum, K4 yeteneği ve öğrenci kapsamını uygular. Sözleşmeye bir yöntem (`CompleteOwnHalfFinishedAsync`), `EnrolmentRequestResult.Created` alanı ve ortak `AdvErrorCodes.CourseDeleted` kodu eklendi (§5.4, §5.5; varsayılan değer mevcut çağıranları değiştirmez). Dört sözleşme kararı (kurtarma yöntemi ve `Created`, `409 adv_course_deleted` hizalaması, geçici yollar, sayısal `status`) Fatma Zehra tarafından onaylandı (08.12.2026). Veri modeli, K4 kuralı ve `status` biçimi değişmedi. Bu adımda yok: öğrenci sayfası (§1.15), ön şart yönetimi, ders tamamlama yönetimi. Kod `sinem/adv1-student-api` dalında geliştirildi; #158 ile main'e alındı.

| Katman | Dosya |
| --- | --- |
| API | `src/Moodle.Api/Advising/AdvStudentEndpoints.cs` (yeni; uçlar ve `AdvEligibilityView`), `AdvEndpoints.cs` (`AdvAuthorization.RequireSession`, `HasAsync` ve `Forbidden` ayrıldı; `RequireAsync` davranışı aynı), `Program.cs` (`MapAdvStudentEndpoints`) |
| Sözleşme | `src/Moodle.Application/Advising/AdvisingContracts.cs` (`Created`, `AdvErrorCodes.CourseDeleted`), `IEnrolmentRequestService.cs` (`CompleteOwnHalfFinishedAsync`) |
| Servis | `src/Moodle.Infrastructure/Advising/AdvEnrolmentRequestService.cs` (kurtarma, kilit altında etkin Student doğrulaması, kontenjan/ön koşul yeniden değerlendirmesi), `AdvRecoveryReason.cs` (yeni; ihlal kaydı metni), `Fakes/FakeEnrolmentRequestService.cs` (aynı anlam) |
| Test | `tests/Moodle.UnitTests/AdvStudentApiTests.cs`, `AdvSkeletonTests.cs`, `tests/Moodle.IntegrationTests/AdvStudentApiTests.cs`, `AdvServicesPostgresTests.cs`, `AdvLifecycleWritePathsTests.cs` (yarım kalan onayda silinmiş ders `404` → `409 adv_course_deleted`) |

| Metot | Yol | Yetki | Başarılı yanıt | Durum |
| --- | --- | --- | --- | --- |
| GET | `/api/v1/courses/{courseId}/enrollment-eligibility` | Oturum. K4 sonucu yanıtta (`requestCreateAllowed`) | `200` sözleşmedeki `EnrolmentEligibility` alanları + `requestCreateAllowed` + `canSubmit` | Geçici yol |
| POST | `/api/v1/courses/{courseId}/enrollment-requests` | Oturum + `adv.request.create` (ders bağlamı); K4 reddinde yalnız kendi yarım kalan talebinin kurtarılması | Yeni talep: `201` `{request, softWarnings, created}`, `Location: /api/v1/enrollment-requests/{id}`. Var olan kendi talebi tamamlandı: `200`, `Location` yok | WBS-2 §3.3.2 |
| GET | `/api/v1/enrollment-requests/mine` | Oturum; yalnız kendi talepleri | `200` talep listesi | Geçici yol |
| GET | `/api/v1/enrollment-requests/{requestId}` | Oturum; talep sahibi, etkin danışman veya site yöneticisi (servis kuralı) | `200` talep; diğerlerine `404` | WBS-2'de yok (201 `Location` hedefi) |

**Hata sırası (POST):** `503 auth_not_ready` (AUTH yer tutucusu) → `400 invalid_csrf` (çerez oturumunda) → `401 not_authenticated` → `400 student_selection_not_allowed` → `403 forbidden` (K4; kurtarma koşulu yoksa; kurtarmada ders silinmiş/silinmekte ise `409 adv_course_deleted`) → `404 not_found` → `409 adv_already_enrolled` / `adv_enrolment_conflict` → `409 adv_request_pending` → `422 adv_prerequisite_not_met` → `409 adv_course_full`. GET uçlarında K4 sorulmaz. Öğrenci kimliği yalnız oturumdan alınır; sorguda ya da gövdede gelen herhangi bir değer `400`'dür.

**K4 ile yarım kalan otomatik onay (uygulandı; ekip onayı 08.12.2026).** Yarım kalan onayda CRS kaydı yapılmış, talep güncellenememiştir; öğrenci etkin Student olduğu için K4 `POST`'u reddeder ve talep süresiz Pending kalırdı. K4 kuralı değiştirilmedi. K4 reddederse uç `CompleteOwnHalfFinishedAsync`'i çağırır:
- Yalnız oturum sahibinin bu dersteki, danışman onayı gerektirmeyen `Pending` talebi tamamlanır. Yeni talep oluşturulmaz, CRS'ye yazılmaz.
- Site yöneticisi, başka kullanıcı, danışman onayı gerektiren talep ve etkin olmayan kayıt (askıda, süresi dolmuş, başka rol) kurtarılmaz; `403 forbidden` korunur.
- Kilit sırası: talep satırı `FOR UPDATE` → K1 → U-8 yaşam döngüsü → CRS kayıt satırı `FOR SHARE`. Ders kilit altında yeniden okunur; silinmiş ya da silinmekte ise `409 adv_course_deleted` döner ve talep değişmez (ADV 2 ile aynı kod, `AdvErrorCodes`). Talep yeniden okunur; eşzamanlı çağrı tamamladıysa aynı talep döner.
- Etkin Student durumu satır kilidi altında yeniden doğrulanır. İnceleme sonucu: sonucu kontenjandan sayılmayan CRS güncellemeleri (askıya alma, rol değişikliği, geçmiş bitiş) ve kayıt silme K1 almıyor. Yalnız K1 altında okumak, doğrulamadan hemen sonra commit edilen bir askıya almaya karşı korumasızdı. `FOR SHARE` bu yazımları ADV commit'ine kadar bekletir; sayılan yazımlar ve ders silme önce K1'i aldığından kilitlenme döngüsü yoktur (sözleşme §6).
- **Kurtarma yeni bir kayıt/onay kararı değildir** (sözleşme §6). Etkin Student doğrulandıktan sonra kontenjan ve zorunlu ön koşul kilit altında yeniden değerlendirilir. Etkin Student kontenjana zaten sayıldığı için öğrenci bir kez sayılır (aşım: öğrenci dahil sayılan > sınır). İhlal tamamlamayı engellemez; talep `AutoApproved` olur, karar veren boş kalır.
- İhlaller talebin mevcut `Reason` alanına yazılır (`AdvRecoveryReason`; ör. "kontenjan aşımı (sayılan 2/1); zorunlu ön koşul sağlanmıyor (Veri Yapıları)"). Yeni tablo ya da sütun eklenmedi; `Reason`'ı AutoApproved'da kısıtlayan bir veritabanı kuralı yoktur. Kayıt talep detayında (`GET /enrollment-requests/{id}`) site yöneticisi, öğrencinin danışmanı ve talep sahibi tarafından görülür. CRS'deki K3 aşım logu yalnız uygulama günlüğünde kaldığı ve yöneticiye görünmediği için seçilmedi.
- Etkin Student doğrulanamazsa talep `AutoApproved` yapılmaz; normal akış ve K4 geçerlidir. Normal akışta (yeni talep, otomatik onay, ADV 2 onayı) kontenjan ve ön koşul kuralları değişmedi.
- `SubmitAsync`'in yarım kalan dalı da aynı kilitli yolu kullanır. Kayıt kilit altında artık etkin değilse `409 adv_enrolment_conflict` döner.

**Ön koşul görünürlüğü (ADV 1).** Eligibility, talep oluşturma ve kurtarma yanıtları gerekli dersin görünürlüğüne göre süzülür. Dizi uzunlukları görünür kuralları sayar. Gizli zorunlu kural engellemeye, gizli önerilen kural uyarı üretmeye devam eder. Tam değerlendirme `hardSatisfied` ve `canSubmit` hesaplarında korunur. Otomatik kurtarma gerekçesi genel ihlali ve varsa kontenjan sayılarını bildirir. Eski otomatik notlar okunurken genelleştirilir. Geçmiş kayıtlar ve manuel gerekçeler korunur. [ADV ortak sözleşmesi §5.5 ve §6](ADV-Ortak-Sozlesmeler-v3.md)

**Testler:** birim: `AdvStudentApiTests` (uygunluk görünümü, oturum ve yetenek sırası, AUTH yer tutucusunda `503`, tek tip `403`, ADV 1–ADV 2 ortak `adv_course_deleted` kodu) ve `AdvSkeletonTests` sahte servis durumları (`Created` ayrımı; kurtarmanın yalnız kendi, onay gerektirmeyen, etkin Student talebinde çalışması; yetkisiz ve etkin olmayan durumlarda yazımsızlık; kontenjan, ön koşul ve birlikte ihlal kaydı; silinmiş derste `409`; normal akışta `422`/`409`). Entegrasyon, PostgreSQL: `AdvStudentApiTests`, `AdvServicesPostgresTests`, `AdvLifecycleWritePathsTests`. Kapsam:
- Dört uçta `401`.
- `adv.request.create`'in ders bağlamında sorulması ve reddin talep bırakmaması.
- Derste etkin rolü olanlara ve site yöneticisine `403`.
- İlgisiz kullanıcıya bilinmeyen ya da gizli derste `404`.
- Askıdaki kayıtta K4'ün geçmesi ve servisin `409 adv_enrolment_conflict` vermesi.
- Öğrenci seçiminde `400`.
- Talebin yalnız sahibine listelenmesi.
- Otomatik onayda `201`, `Location`, yumuşak uyarı ve `EnrolledBy`.
- Onay gereken derste Pending ve ikinci gönderimde `409`.
- Servis hata kodlarının (`422`, `409 adv_course_full`) değişmeden iletilmesi.
- **Kurtarma:** başarılı kurtarmada `200`, `Location` yok, yeni satır ve CRS yazımı yok, ikinci istekte `403`. Başka kullanıcı (derste öğretmen), kendi talebi olan site yöneticisi ve onay gerektiren talep için `403`; talep Pending kalır. Askıdaki kayıtta talep tamamlanmaz.
- **Ders silme:** silme işi kuyrukta, sürüyor ya da ders satırı silinmiş: kurtarma `409 adv_course_deleted`, talep Pending kalır. `SubmitAsync`'in yarım kalan dalı da silme sürerken `409`; ders satırı silinmişse ders baştaki okumada bulunamaz (`404`, değişmedi). Kilit beklenirken commit edilen silmede `409`.
- **Kontenjan ve ön koşul ihlali:** kontenjan ihlali, zorunlu ön koşul ihlali ve ikisi birlikte: kurtarma `200`/AutoApproved, CRS'ye yazım yok, ihlal `Reason`'da ve site yöneticisi talep detayında görüyor. İhlal yokken `Reason` boş (öğrenci tek sayılan: 1/1 aşım değil). Aynı derse yeni öğrenci yine `422 adv_prerequisite_not_met` ya da `409 adv_course_full` alıyor.
- **Eşzamanlılık:** iki eşzamanlı kurtarma aynı talebi döndürür, talep bir kez güncellenir (`Version` 2). Dört eşzamanlı yeni gönderimden yalnız biri `201` alır; ötekiler `200` (aynı talep), `409 adv_request_pending`, `409 adv_already_enrolled` ya da `403`; tek talep, tek kayıt. `409 adv_already_enrolled` sırası (K4 kararından sonra eşzamanlı gönderim commit edilir, servis öğrenciyi etkin Student bulur) K4 sonrasına kanca takan bir testle deterministik olarak sınanır; ilk CI koşusunda bu sonuç beklenen kümede olmadığı için test bir kez düşmüştü (uygulama davranışı doğru, değiştirilmedi).
- **Eşzamanlı CRS yazımı:** kilitlerden önce commit edilen askıya alma kurtarmayı engeller. Kayıt satırını tutan commit edilmemiş bir CRS güncellemesi varken kurtarma `FOR SHARE` kilidinde bekler; commit sonrası satırı yeniden okur ve tamamlamaz.

K4 testleri gerçek `CapabilityRules` kuralını CRS rolüyle uygulayan bir test ilkesiyle koşar; üretimdeki `AuthAccessPolicy` aynı kuralı kullanır ve AUTH testleriyle ayrıca sınanır. Tam paketler (main `af5fd72` ve commit edilmemiş değişiklikler, 08.12.2026): birim 771/771; entegrasyon 814 başarılı, 0 başarısız, 2 atlanan (ClamAV, `CLAMAV_TEST_HOST` yok). Not: Windows çalışma kopyasında `core.autocrlf` ASG aktarım fixture'larını (`filedir`) CRLF'ye çevirdiği için ilk koşuda `AsgMigrationTests`'in 21 durumu boyut/SHA1 uyuşmazlığıyla düştü; fixture'lar build çıktısına depodaki içerikle yazılınca sınıf 88/88 geçti (1 atlanan, ClamAV). Bu ADV değişikliğiyle ilgili değildir.

**Ekip kararları (08.12.2026, Fatma Zehra onayladı):**
- **Kurtarma yöntemi ve `Created`.** Sözleşme §5.4, §5.5'e eklendi. Kurtarmada kontenjan ve ön koşul ihlali engellemez, kaydedilir (§6).
- **`403` ve `409` ayrımı (servis ve HTTP katmanı).** Servisin kontrol sırasında `403` yoktur; `403` HTTP katmanındaki K4 denetimidir. Etkin kaydı olan öğrenci `403` alır; askıdaki, süresi dolmuş veya ileri tarihli kaydı olanın etkin rolü olmadığı için K4 geçer ve servis `409 adv_enrolment_conflict` verir. Bu yüzden tek istekte `409 adv_already_enrolled` API'den dönmez. Eşzamanlı istekte döner: K4 öğrenci henüz kayıtlı değilken geçer, servis okumasından önce aynı öğrencinin başka bir gönderimi otomatik onayla commit edilirse servis öğrenciyi etkin Student ve bekleyen talepsiz bulur ve `409 adv_already_enrolled` verir; satır ya da kayıt yazılmaz. WBS-2 §2.4 yetkisiz isteğe `404` öngörür; K4 reddi `403` döner (sözleşme §5.5).
- **Silinmiş ders.** Yarım kalan onay ve K4 kurtarması `409 adv_course_deleted` verir (ADV 2 ile aynı, `AdvErrorCodes.CourseDeleted`). Başlangıçta bulunamayan ya da gizli ders, yeni talep ve otomatik onay yollarındaki `404` değişmedi (sözleşme §6).
- **Dört uç yolu ve `201`/`200`.** `enrollment-eligibility` ve `enrollment-requests/mine` dahil dört yol korunuyor. `201` yalnız yeni satır oluştuğunda döner; var olan talep döndürüldüğünde `200`. WBS-2 §3.3 güncellemesi İrem'dedir.
- **`status` sayı olarak döner** (`Pending = 1` … `CourseDeleted = 5`); ADV 2 uçları da aynı.

**YZ kaydı:** Model ve sürüm: Claude Code (Claude Opus 5.5). Kullanılan adımlar: sözleşme, WBS-2 yetki kuralları ve mevcut servislerin incelenmesi, hedef dilde kod üretme, birim ve PostgreSQL API testleri, güncel main ile birleştirme ve regresyon koşusu, belge güncelleme. İnsan kararları: kapsam dört uçla sınırlandı (sayfa yok); ADV 2 koduna ve U-8 dalına dokunulmadı; yarım kalan onay çözümü önce öneri olarak sunuldu, Sinem'in onayıyla dar kapsamlı olarak uygulandı (K4 kuralı, geçici yollar ve `status` biçimi değişmedi). Kurtarmada kontenjan/ön koşul değerlendirmesinin kurtarmanın amacıyla çeliştiği uygulamadan önce bildirildi; Fatma Zehra'nın kararıyla ihlal engellemeyen, `Reason`'a kaydedilen biçimde uygulandı. Silinmiş derste `409` hizalaması ekip kararıyla yalnız yarım kalan onay ve kurtarma yoluna uygulandı. İnsan incelemesi: henüz yapılmadı. Harcanan süre: ölçülmedi.

### 1.14 Ön şart yönetimi (08.12.2026)

**Kapsam:** Ders-arası ön şart kurallarını listeleme, oluşturma, güncelleme ve silme (ADV-FR-01; Hard/Soft türleri ADV-FR-03 için korunur). Bu adımda yok: ders tamamlama yönetimi (ayrı adım, main'de) ve sayfalar. Öğrenci kayıt talebi API'si §1.13'tedir; bu adım ona dokunmaz.

| Katman | Dosya |
| --- | --- |
| Sözleşme | `src/Moodle.Application/Advising/IPrerequisiteManagementService.cs` (yeni; `PrerequisiteRuleCreate`, `PrerequisiteRuleUpdate`), `PrerequisiteRuleValidation.cs` (yeni; ortak girdi kuralları), `AdvisingContracts.cs` (`AdvErrorCodes`'a üç kod) |
| Servis | `src/Moodle.Infrastructure/Advising/AdvPrerequisiteManagementService.cs`, `AdvPrerequisiteGraphLock.cs` (yeni) |
| Sahte | `src/Moodle.Infrastructure/Fakes/FakePrerequisiteManagementService.cs`, `FakePrerequisiteState.cs` (yeni); `FakePrerequisiteQuery.cs` kuralları bu ortak durumdan okur. DI kaydı `DependencyInjection.cs` (`useDevelopmentFakes` açıkken sahte) |
| API | `src/Moodle.Api/Advising/AdvPrerequisiteEndpoints.cs` (yeni); `Program.cs`'e tek eşleme satırı |

**API:** Dört uç da WBS-2 §3.3.2'de ve ADV ortak sözleşmesi §8 K9'da tanımlıdır. `PUT` ve `DELETE` önce Sinem'in geçici kararıydı; İrem 08.12.2026'da ekip kararı olarak sözleşmeye işledi.

| Metot | Yol | Gövde | Yanıt |
| --- | --- | --- | --- |
| GET | `/api/v1/courses/{courseId}/prerequisites` | — | `200` dersin kuralları, kimliğe göre artan (`PrerequisiteRuleInfo`: `id, courseId, requiredCourseId, kind, note, version`) |
| POST | `/api/v1/courses/{courseId}/prerequisites` | `{requiredCourseId, kind, note?}` | `201`, `Location` başlığı ve kural (sürüm 1) |
| PUT | `/api/v1/courses/{courseId}/prerequisites/{ruleId}` | `{requiredCourseId, kind, note, version}` (dördü de zorunlu, tam güncelleme; gerekli ders değiştirilebilir, `note: null` notu siler) | `200` kural (sürüm + 1) |
| DELETE | `/api/v1/courses/{courseId}/prerequisites/{ruleId}?version=N` | — | `204`; `version` yoksa `400` |

`kind` sayısal gönderilir ve döner (`1` Hard, `2` Soft). Bu, mevcut ADV yanıtlarındaki enum biçimiyle ve `PrerequisiteRuleInfo` sözleşmesiyle aynıdır; K9 sayısal biçimi onayladı. Bilinmeyen ya da eksik zorunlu alan `400`'dür.

**Yetki (K4):** Yazımlar `adv.prerequisite.manage` yeteneğini ders bağlamında ister. Bu yetenek site yöneticisinde ve dersin herhangi bir öğretmenindedir. Listeleme WBS-2'deki "dersi görebilen herkes" kuralını CRS'nin `GET /courses/{id}` ucuyla aynı biçimde uygular: `course.view`, ders gizliyse ayrıca `course.viewhidden` (K9 onayladı).

**Gerekli ders görünürlüğü (K9):** Gerekli ders (`requiredCourseId`) için aynı kural servis içinde uygulanır. Gerekli ders yoksa, silinmekteyse ya da gizli olup çağıranın o dersin bağlamında `course.viewhidden` yetkisi yoksa yanıt aynıdır: `404 course_not_found`, aynı ileti. Kontrol tekrar ve döngü kontrollerinden önce yapılır, böylece görünmeyen derse ait mevcut kural ya da grafik bilgisi de `409` ile sızmaz. Görünür gerekli ders için ek yetki sorulmaz. Oturumsuz çağıran gizli dersi göremez. Güncellemede gerekli ders değişmiyorsa yeniden denetlenmez (K9b). Gerçek servis ve geliştirme sahtesi aynı yardımcıyı (`PrerequisiteRuleValidation.CanSeeRequiredCourseAsync`) kullanır.

**Listeleme ve güncelleme (K9b, 08.12.2026):**
- `GET` listesinde çağıranın göremediği gerekli derse ait kural, GRD §3.5.1'deki satır atma ilkesiyle **tamamen** çıkarılır; kimliği, notu ve gerekli ders kimliği yanıtta yer almaz. Süzme yalnızca yanıttadır, kural silinmez. Görünür gerekli ders için ek yetki sorulmaz.
- `PUT`'ta `requiredCourseId` depodaki değerle aynıysa kendine ön şart, tekrar, döngü, varlık ve görünürlük kontrolleri yeniden çalışmaz; yalnızca tür, not ve sürüm güncellenir. Sahte servis bu durumda görünürlüğü hiç sormaz. AUTH yer tutucularıyla API açılmaz (`503 auth_not_ready`, `AdvAuthorization`). Bu yüzden geliştirme sahtesi yalnızca servis düzeyinde kullanılabilir.

**Hata kodları:**

| Durum | Kod |
| --- | --- |
| Ders ya da kural yok, ders silinmekte, kural başka derse ait | `404 not_found` |
| Gerekli ders yok, silinmekte ya da çağırana görünmüyor | `404 course_not_found` |
| Geçersiz tür, 1000 karakterden uzun not, negatif sürüm, geçersiz (≤ 0) gerekli ders kimliği | `422 validation_failed` |
| Ders kendisine ön şart (`courseId = requiredCourseId`) | `422 adv_prerequisite_self` |
| Aynı (ders, gerekli ders) kuralı zaten var | `409 adv_prerequisite_duplicate` |
| Kural doğrudan ya da dolaylı döngü oluşturur | `409 adv_prerequisite_cycle` |
| Sürüm eskimiş | `409 version_conflict` |

Üç `adv_prerequisite_*` kodu ve `course_not_found` K9 ile onaylandı ve `AdvErrorCodes`'tadır. Dersin kendisi için `404 not_found` değişmedi (K9 yalnızca gerekli dersi kapsıyor).

Kontrol sırası: oluşturmada `401` → `403` → `422` (girdi, kendine ön şart) → kilitler → `404` ders → `404 course_not_found` gerekli ders → `409` tekrar → `409` döngü. Güncellemede kilitlerden sonra `404` ders → `404` kural → `409` sürüm → `404 course_not_found` gerekli ders → `409` tekrar → `409` döngü. Gerekli ders değişmiyorsa tekrar ve döngü aranmaz. Silmede `404` ders → `404` kural → `409` sürüm.

**Kilit ve döngü kontrolü (sözleşme §6, U-8):** Her yazım tek ADV transaction'ında şu sırayla kilit alır:
1. Ön şart grafiği kilidi: `pg_advisory_xact_lock(0x41445647, 0)` (ADVG, `AdvPrerequisiteGraphLock`).
2. İlgili derslerin K1 kilitleri, artan kimlik sırasıyla.
3. Aynı derslerin yaşam döngüsü kilitleri, artan kimlik sırasıyla. 2. ve 3. adım `AdvCourseLifecycleLock.AcquireForWriteAsync` ile tek çağrıda yapılır.

Kilitlenen ders kümesi:
- Oluşturmada dersin kendisi ve gerekli ders.
- Güncellemede dersin kendisi, eski gerekli ders ve yeni gerekli ders. Eski uç, grafik kilidi altında okunan kuraldan alınır.
- Silmede dersin kendisi ve gerekli ders.

Kilitlerden sonra:
- Derslerin varlığı CRS'den yeniden okunur. Ölçüt CRS komutuyla aynıdır: ders satırı var ve bekleyen ya da süren silme işi yok.
- Kural ve sürüm yeniden okunur.
- Döngü kontrolü güncel grafikte özyinelemeli bir sorguyla yapılır: gerekli dersten (güncellenen kuralın eski kenarı hariç) derse ulaşılabiliyorsa yazım reddedilir. Hard ve Soft kurallar birlikte sayılır.

Grafik kilidi bütün ön şart yazımlarını sıraya koyar. Bu yüzden farklı ders çiftlerine yazan iki işlem aynı anda döngü oluşturamaz. Ders silme ve silme temizliği grafik kilidini almaz; yalnızca kenar kaldırdıkları için döngü oluşturamazlar. Hiçbir yol elindeki kilitle daha erken bir katmanı beklemediği için K1, K6 ve U-8 sıraları korunur. Silmeyle yarışta sonuç şudur:
- Silme önce kilitleri alırsa: bekleyen yazım silinen gerekli derste `404 course_not_found`, silinen derste `404` alır.
- Yazım önce commit ederse: silme kuralı görür ve `409 course_required_as_prerequisite` verir.

**Testler (08.12.2026, `cde8d3e` tabanı ve commit edilmemiş değişiklikler):**

`AdvPrerequisiteManagementTests` (PostgreSQL), 20/20. Kapsam:
- **API ve yetki:** `401` ve `403`; yazım yetkisinin `adv.prerequisite.manage` adıyla ve ders bağlamında sorulması; gizli derste listeleme için `course.viewhidden`; reddedilen yazımın iz bırakmaması.
- **CRUD ve girdi:**
  - oluşturma, `Location` başlığı, listeleme, tam güncelleme, sürüm artışı;
  - `PUT` ve `DELETE` için eski sürümde `409`; `version` eksik `400`; silme `204`;
  - kendine ön şart, geçersiz tür ve uzun not `422`; bilinmeyen gerekli ders `404 course_not_found`; bilinmeyen ders `404`;
  - eksik ya da bilinmeyen alan `400`; başka dersin kuralına bu dersin yolundan erişimde `404`.
- **Gerekli ders görünürlüğü (K9), varlık sızıntısı:**
  - gizli gerekli derse `course.viewhidden` yetkisi olmayan öğretmen için gizli ders, silinmekte olan ders, gizli derse ait tekrar ve döngü denemeleri ile `PUT` ile gizli derse taşıma, bilinmeyen dersle bayt bayt aynı `404 course_not_found` gövdesini alır; kurallar değişmez;
  - yetki gizli dersin bağlamında sorulur; görünür gerekli derste sorulmaz;
  - gizli dersi görebilen çağıran gerçek sonucu alır (`409` döngü, `201`); servis düzeyinde de aynı;
  - K9b listeleme: görünmeyen gerekli derse ait kural yanıtta hiç geçmez (kimlik, not, gerekli ders), diğer kurallar tam döner; yetki yalnızca gizli dersin bağlamında sorulur; yönetici bütün kuralları görür; veritabanındaki kurallar değişmez;
  - K9b güncelleme: gerekli ders aynı kalınca görünürlük sorulmadan tür ve not değişir; gerekli ders değişince kontroller yeniden çalışır.
- **Tekrar ve döngü:**
  - oluşturmada ve güncellemede tekrar `409`;
  - doğrudan ve dolaylı döngü `409` (Soft kural da döngüye sayılır); elmas yapı geçerli;
  - döngü kapatan güncelleme reddedilir; döngü oluşturmayan taşıma kabul edilir.
- **Eşzamanlılık:**
  - birlikte döngü oluşturacak iki eşzamanlı yazım (beş tur): her turda tek kazanan, diğeri `adv_prerequisite_cycle`;
  - aynı sürümle 6 eşzamanlı güncellemede tek kazanan.
- **Kilit sırası:** ilgisiz dersler de grafik kilidini bekler; yazım en yüksek kimlikli dersin K1 kilidini bekler; ön şart ve kontenjan ayarı yazımları karışık eşzamanlı çalışınca kilitlenme olmaz.
- **U-8 ders silme:**
  - silme kilitleri tutulurken gerekli ders silinirse yazım `404 course_not_found` alır ve kural kalmaz;
  - silme grafik kilidini beklemez;
  - commit edilmiş kural gerekli dersin silinmesini `409` ile engeller; kural silinince ders silinebilir;
  - kilit beklenirken silinen derste güncelleme ve silme `404` alır;
  - silme işi bekleyen ders yok sayılır.

`AdvPrerequisiteManagementUnitTests`:
- girdi kuralları ve not sütun uzunluğu eşitliği;
- grafik kilidi anahtarının K1 ve yaşam döngüsü anahtarlarından farklı olması;
- sahte servisin döngü, tekrar, sürüm ve kontrol sırası kurallarını gerçek servisle aynı uygulaması;
- sahte sorgunun sahte yazımları görmesi;
- sahte serviste gizli gerekli dersin bilinmeyen dersle aynı yanıtı (kod, durum, ileti) alması; döngü ve tekrar bilgisinin sızmaması; görünür derste ek yetki sorulmaması; oturumsuz çağıranın gizli dersi görmemesi;
- sahte serviste K9b listeleme süzmesi ve gerekli ders aynı kalınca görünürlüğün sorulmaması;
- görünürlük yardımcısının CRS kuralını izlemesi;
- üretimde gerçek, geliştirme sahteleri açıkken sahte servisin çözülmesi.

Ek koşular:
- Birim: ADV, PLAN, yetenek ve mimari testleri 167/167.
- Entegrasyon: ADV kontenjan, yaşam döngüsü, silme koruması, silme temizliği, ADV PostgreSQL ve hata gövdesi testleri 54 testtir. İlk koşuda 1 test zaman aşımıyla başarısız oldu (`AdvCourseDeletedExtensionTests.Cleanup_retries_without_waiting_on_a_legacy_k1_owner`, `TaskCanceledException`). Bu sınıf tek başına üç kez yeniden çalıştırıldı, üçünde de 5/5 geçti; testin değiştirilen kodla ilgisi yok.
- Tam paketler (08.12.2026, `486ca58` tabanı ve commit edilmemiş değişiklikler):
  - Birim 758/758.
  - Entegrasyon 708 başarılı, 1 başarısız, 1 atlanan (ClamAV, `CLAMAV_TEST_HOST` yok).
  - Başarısız test `GrdItemBackfillTests.Item_created_by_a_grade_entry_during_the_lock_wait_is_not_counted_as_created`. Test, backfill'in kilitte beklediğini doğrulamadan 500 ms sonra kalemi ekliyor. Yük altında backfill taramaya geç ulaşınca kalemi önceden var görüyor; bu bir test zamanlama yarışı.
  - `Cleanup_retries_without_waiting_on_a_legacy_k1_owner` bu koşuda geçti.
  - İki test tek başına üç kez yeniden çalıştırıldı, hepsinde geçti. İkisi de ön şart yönetimiyle ilgisizdir ve değiştirilmedi.
- K9 görünürlük kontrolünden sonra (08.12.2026, `2f41678` tabanı ve commit edilmemiş değişiklikler):
  - Hedefli: birim ön şart testleri 23/23, `AdvPrerequisiteManagementTests` 18/18.
  - Tam birim paketi 760/760.
  - Tam entegrasyon paketi **geçerli bir sonuç vermedi:** 554 başarılı, 245 başarısız, 2 atlanan (ClamAV). Başarısızların tamamı test fikstürü kurulurken Docker istemcisinin konteyner oluşturma isteğindeki zaman aşımıdır (`TaskCanceledException`, `Docker.DotNet ContainerOperations.CreateContainerAsync`); hiçbir test kendi doğrulamasına ulaşamadı. Koşu sırasında aynı Docker'da başka test oturumları da çalışıyordu. `AdvPrerequisiteManagementTests` bu koşuda başarısızlar arasında değil.
  - Tam entegrasyon paketi, Docker kaynak çakışması olmadan, testler sırayla çalıştırılarak yeniden koşulacak; o koşu yapılmadan tam paket sonucu geçti sayılmaz.
- K9b ve güncel main ile birleştirmeden sonra (08.12.2026, `e5270aa` tabanı ve commit edilmemiş değişiklikler; Docker'da başka koşu yokken):
  - Hedefli: birim ön şart testleri 30/30, `AdvPrerequisiteManagementTests` 20/20.
  - Tam birim paketi 788/788.
  - Tam entegrasyon paketi: 821 başarılı, 22 başarısız, 2 atlanan (ClamAV).
  - 21 başarısız test `AsgMigrationTests`'tedir ve ön şart yönetimiyle ilgisizdir. Bu worktree'de `core.autocrlf=true` olduğu için Moodle dosya deposu fikstürleri (`ortam/testler/asg-grd/aktarim-hazirlik/filedir/...`) CRLF'ye çevrilmiş ve depodaki boyuttan 1 bayt büyük (ör. 26/25 bayt); aktarım bu yüzden `D12` boyut uyuşmazlığı veriyor. Kod ve fikstür değiştirilmedi; ASG aktarımının sahibine bildirildi.
  - 1 başarısız test `CrsNfr04CachePostgresTests.CRS_NFR_04_Active_queries_change_at_start_and_end_without_any_write_or_new_event`: 3 saniyelik başlangıç/bitiş penceresine dayanan zamanlama testi; tek başına üç kez koşuldu, üçünde de geçti. Değiştirilmedi.
- #165 sonrası güncel main ile birleştirme (08.12.2026, `456fedc` tabanı ve commit edilmemiş değişiklikler):
  - Build 0 uyarı, 0 hata. Hedefli: birim ön şart testleri 30/30, `AdvPrerequisiteManagementTests` 20/20.
  - Yalnızca test çıktı dizinindeki ASG fikstür kopyaları (`bin/.../MigrationFixtures`) Git'teki orijinal baytlarla eşitlendi; kaynak fikstürler ve Git ayarları değişmedi. `AsgMigrationTests` 88/88 geçti, 1 atlandı (ClamAV). Önceki 21 hata bu yüzden ortamdan kaynaklanıyordu.

**Ekip kararları (K9 ve K9b, 08.12.2026, İrem sözleşmeye işledi):** `PUT`/`DELETE` yolları ve `?version=`; üç `adv_prerequisite_*` kodu; sayısal `kind`; listelemede `course.view`/`course.viewhidden`; gerekli ders görünürlüğü ve bulunamayan/görünmeyen için aynı `course_not_found`. ADV ortak sözleşmesi §6 bu uygulamaya göre güncellendi (kilit sırası, silme yarışı, görünürlük kontrolü, ADV yazım yolları tablosu).

**Açık noktalar:**
- `course_not_found` için HTTP durumu sözleşmede yazılı değildi; `404` seçildi ve Sinem 08.12.2026'da onayladı.
- Listeleme: K9b ile kapandı; görünmeyen gerekli derse ait kural listeden tamamen çıkarılıyor.
- Gerekli dersi değiştirmeyen güncelleme: K9b ile kapandı; kontroller yeniden çalışmıyor (mevcut davranış onaylandı).
- Ders tamamlama yönetimi ve sayfalar bu adımın kapsamı dışında.

**YZ kaydı:**
- Model ve sürüm: Claude Code (Claude Opus 5.5).
- Kullanılan adımlar:
  - WBS-1, WBS-2, WBS-4, ADV ortak sözleşmeleri, izlenebilirlik ve mevcut ADV servislerinin incelenmesi;
  - hedef dilde kod üretme;
  - PostgreSQL eşzamanlılık ve silme yarışı testleri;
  - belge güncelleme.
- İnsan kararları: Sinem, `PUT`/`DELETE` için geçici yolları ve yeni `adv_prerequisite_*` kodlarını onayladı; ekip bunları K9 ile onayladı ve gerekli ders görünürlük kontrolünü ekledi; K9b listeleme süzmesini ve `PUT` davranışını netleştirdi (İrem, 08.12.2026). `404 course_not_found` durumunu Sinem onayladı. Döngü engelleme görev tanımıyla istendi.
- İnsan incelemesi: henüz yapılmadı.
- Harcanan süre: ölçülmedi.

### 1.15 Öğrenci kayıt arayüzü (08.12.2026; #178 ile main’de)

**Kapsam:** §1.13'teki dört öğrenci ucunun (#158 ile main'de) Blazor sayfaları: kayıt uygunluğu, kayıt talebi oluşturma, kendi taleplerini listeleme ve talep ayrıntısı. Sözleşme, API, DTO ve iş kuralı değişmedi; uygunluk ve talep kararı sunucudadır, arayüz yalnız gösterir. ADV 2 danışman ekranı (`AdvApiClient`, `adv-api.js`), ön koşul yönetimi ve PLAN dosyaları değiştirilmedi. Öğrenci arayüzü #178 ile main’e alındı.

| Katman | Dosya |
| --- | --- |
| İstemci | `src/Moodle.Web/Adv/AdvStudentApiClient.cs` (yeni; dört uç, öğrenci hata mesajları, `AdvCourseNames`), `AdvStudentModels.cs` (yeni; yanıt kayıtları, `AdvRequestStatus` etiketleri), `AdvStudentBrowserHttpHandler.cs` (yeni; `AddAdvStudentWeb()`), `AdvStudentPageBase.cs` (yeni; yükleme ve hata akışı, `CrsPageBase` deseni) |
| Taşıma | `src/Moodle.Web/wwwroot/adv-student-api.js` (yeni; ayrı izin listesi) |
| Sayfa | `src/Moodle.Web/Pages/EnrollmentEligibility.razor` (`/courses/{id}/enrollment`), `MyEnrollmentRequests.razor` (`/my-enrollment-requests`), `EnrollmentRequestDetail.razor` (`/my-enrollment-requests/{id}`) |
| Gezinme ve kayıt | `Layout/NavMenu.razor` ("Kayıt taleplerim"), `Pages/CourseDetails.razor` ("Kayıt uygunluğu ve talep" bağlantısı), `src/Moodle.Api/Program.cs` (`AddAdvStudentWeb()`) |
| Test | `tests/Moodle.UnitTests/AdvStudentUiTests.cs` (bUnit), `tests/web/adv-student-api.test.mjs` (node), `tests/Moodle.IntegrationTests/AdvStudentBlazorHostingTests.cs` (barındırma; veritabanı gerektirmez), `tests/Moodle.IntegrationTests/AdvStudentUiBackendTests.cs` (gerçek backend ile ortak doğrulama; Testcontainers PostgreSQL) |

**Davranış:**
- **Taşıma:** `adv-student-api.js` yalnız `GET courses/{id}/enrollment-eligibility`, `POST courses/{id}/enrollment-requests`, `GET enrollment-requests/mine` ve `GET enrollment-requests/{id}` yollarına aynı kaynaktan, kullanıcının oturum çereziyle istek atar. Sorgu dizesi, parça (`#`) ve gövde reddedilir; öğrenci kimliği hiçbir istekte gönderilmez (sunucu bunları `400 student_selection_not_allowed` ile de reddeder). `POST` önce `/api/v1/antiforgery`'den belirteç alır, alamazsa isteği göndermez. Danışman taşımasının (`adv-api.js`) izin listesi değişmedi.
- **Uygunluk sayfası:** zorunlu ve önerilen ön şartlar (eksik dersler adıyla), kontenjan (sınırsız / boş yer / dolu), danışman onayı gereksinimi ve kayıt durumu gösterilir. "Kayıt talebi oluştur" düğmesi yalnız `canSubmit` doğruysa görünür. Değilse engel nedenleri sıralanır (kayıtlı, çakışan kayıt, bekleyen talep, ön şart, kontenjan, K4: derste rolü olan ya da site yöneticisi).
- **Yarım kalan talep:** öğrenci derste etkin Student ise ve danışman onayı gerektirmeyen kendi `Pending` talebi varsa "Yarım kalan talebi tamamla" düğmesi aynı `POST`'u gönderir. Sunucu yalnız bu durumda tamamlar; askıdaki ya da çakışan kayıtta ve kayıt yokken düğme gösterilmez (sunucu `409` verirdi); tamamlama kararını sunucu verir (§1.13).
- **Sonuç mesajları:** `201` + `AutoApproved` "Kaydınız yapıldı", `201` + `Pending` "danışmanınızın onayına gönderildi", `200` "Yarım kalan talebiniz tamamlandı". Ayrım HTTP durumundan yapılır. Yumuşak uyarılar ve talep ayrıntısı bağlantısı sonuçla birlikte gösterilir.
- **Hatalar:** `401`, `403` (K4), `404`, `409 adv_already_enrolled`, `adv_request_pending`, `adv_course_full`, `adv_enrolment_conflict`, `adv_course_deleted`, `422 adv_prerequisite_not_met` ve `503 auth_not_ready` öğrenciye yönelik Türkçe mesaja çevrilir. Sunucu mesajı yalnız `adv_prerequisite_not_met` için gösterilir, çünkü o mesaj eksik dersleri adıyla sayar (sözleşme §5.4). Diğer durumlarda sunucu metni sızmaz. Gönderimde `409`/`422` alınırsa hata mesajı korunur ve uygunluk sessizce yenilenir.
- **Liste ve ayrıntı:** sayısal `status` Türkçe etikete çevrilir: Danışman onayı bekliyor, Kayıt tamamlanmayı bekliyor (onay gerektirmeyen Pending), Onaylandı, Reddedildi, Otomatik onaylandı, Ders silindi. Liste en yeni talep üstte sıralanır. Ayrıntı karar zamanını, karar vereni (kullanıcı kimliği; otomatik onayda "Sistem") ve `reason`'ı gösterir: ret gerekçesi ya da kurtarma notu. Başkasının talebinde sunucunun `404`'ü "bulunamadı" olarak gösterilir.
- **Gizli ön şartlar (ekip onaylı maskeleme sözleşmesi; backend #171 ile main'de, ön şart backend'i §1.14):** `unmetHard`, `unmetSoft` ve `softWarnings` yalnız oturum sahibinin görebildiği derslere ait kuralları içerir; toplam sayı yoktur. Arayüz görünür kuralları adıyla listeler. `prerequisites.hasHiddenHardPrerequisite` / `hasHiddenSoftPrerequisite` (uygunluk) ve üst düzey `hasHiddenSoftPrerequisite` (talep oluşturma ve kurtarma yanıtı) doğruysa ilgili satıra "görüntüleme yetkiniz olmayan bir ön şart var" notu ve sunucunun `hiddenPrerequisiteMessage` genel uyarısı eklenir; gösterge var ama metin yoksa aynı anlamda yedek metin kullanılır. Gizli ders için kimlik, ad ya da "Ders #id" gösterilmez. Boş `unmetHard` listesinden ön şartın sağlandığı sonucu çıkarılmaz: "Sağlanıyor" yalnız `hardSatisfied` doğruysa yazılır, düğme yalnız `canSubmit` ile açılır. Önerilen ön şart satırı, gizli önerilen ders varken "eksik önerilen ders yok" demez. Kurtarma davranışı değişmedi: gizli zorunlu ön şart yarım kalan talebin tamamlama düğmesini gizlemez (kurtarma yeni karar değildir, §1.13).
- **Ders adları:** ADV yanıtları ad taşımadığı için adlar CRS'nin mevcut `GET /api/v1/courses/{id}` ucundan, mevcut `CrsApiClient` ile alınır (GRD'nin `GrdCourseHeading` deseni). Her ders bir kez sorulur. `403` (gizli ders), `404`, ağ ya da AUTH hatasında sessizce "Ders #id" gösterilir; ad hatası sayfayı bozmaz. Yeni API ya da DTO alanı eklenmedi.

**Testler (09.12.2026, main `6f4fbde` + bu dal):**
- bUnit, `AdvStudentUiTests` 58/58:
  - Gerçek `AdvEligibilityView` ve `AdvSubmissionView` JSON'unun (gizli göstergeler dahil) web modellerine okunması. #171 ile `From` imzası değiştiği için test bu imzaya uyarlandı ve gizli önerilen ders göstergesini de doğrulayacak biçimde genişletildi.
  - Gövdesiz `POST` ve `201`/`200` ayrımı; her hata kodunun mesajı ve sunucu metninin sızmaması.
  - Uygun öğrencinin gönderimi (otomatik onay; danışman onayı ve yumuşak uyarı).
  - Uygun olmayan öğrencide (ön şart, dolu ders, K4, bekleyen talep) düğmenin olmaması.
  - Yarım kalan talebin `200` ile tamamlanması; etkin kayıt yokken tamamlama düğmesinin gösterilmemesi.
  - Gönderimde `409`/`422`/`403` sonrası durum.
  - `401`/`404`/`503` hataları ve CRS reddinde "Ders #id".
  - Liste sırası, etiketler, ayrıntı alanları, kurtarma notu, `404` ve yanlış kimlikli yanıtın reddi.
  - Gizli ön şart: maskeleme sözleşmesi JSON'unun okunması; görünür ve gizli zorunlu ön şart birlikte (görünür liste + not + genel uyarı, düğme yok); yalnız gizli zorunlu ön şart ve boş liste ("Sağlanıyor" yazılmaz, kimlik gösterilmez); gösterge olmadan `hardSatisfied` false; görünür ve gizli önerilen ders birlikte (engellemez, gönderim sonucunda uyarı); yalnız gizli önerilen ders ve yedek metin; kurtarma `200` yanıtında gizli önerilen ders uyarısı; gösterge yokken uyarının çıkmaması.
- Node, `adv-student-api.test.mjs` 4/4: oturum çerezi, CSRF, gövde ve sorgu reddi, izin listesi dışındaki yollar ve kaynaklar. `adv-api.test.mjs` (#165 ile 5 test) 5/5 değişmeden geçti.
- Barındırma, `AdvStudentBlazorHostingTests` 5/5: üç sayfa mevcut kabukla ve yükleme durumuyla ön render edilir, taşıma dosyası sunulur, oturumsuz gerçek API isteği öğrenci mesajına çevrilir. Aynı koşuda `GrdBlazorHostingTests` ve `FileBlazorHostingTests` dahil 15/15.
- **Gerçek backend ile ortak doğrulama (09.12.2026), `AdvStudentUiBackendTests` 4/4:** sayfaların kullandığı `AdvStudentApiClient` ve `AdvCourseNames`, gerçek API'ye (K9b maskelemesi, gerçek K4 kuralı) Testcontainers PostgreSQL üzerinde bağlandı. Sayfaların karar verdiği alanlar gerçek yanıttan okundu:
  - Görünür ve gizli zorunlu ön şart birlikte: `canSubmit` false (düğme kapalı), `hardSatisfied` false, gizli gösterge ve genel mesaj, listede yalnız görünür ders. CRS'den yalnız görünür dersin adı alındı; gizli ders zorla sorulduğunda "Ders #id" döndü. `422` mesajı görünür dersin adını ve genel uyarıyı içerdi, gizli dersin adını ve notunu içermedi; talep oluşmadı. Görünür koşul tamamlanınca liste boşaldı ama `hardSatisfied` false kaldı.
  - Görünür ve gizli önerilen ders birlikte: gönderim engellenmedi (`201`, danışman onayı bekliyor), `softWarnings` yalnız görünür dersi içerdi, gizli gösterge ve genel mesaj döndü. İkinci gönderimde düğme kapalı ve `409 adv_request_pending`.
  - Yarım kalan talep (gizli zorunlu ve gizli önerilen kural varken): tamamlama düğmesi koşulu sağlandı, `POST` `200` ile aynı talebi `AutoApproved` yaptı, yeni satır oluşmadı. Kurtarma notu "zorunlu ön koşul sağlanmıyor" genel ifadesini içerdi, gizli ders adı ve kimliği içermedi. Sonra düğme kayboldu, `POST` `403`.
  - Backend'in kurtarmayı reddettiği durumlarda (danışman onayı gerektiren talep, askıdaki kayıt) düğme gösterilmedi; `POST` `403`/`409` döndü, talep Pending kaldı.
- Main `6f4fbde` ile birleştirmeden sonra aynı koşuda `AdvStudentApiTests` (backend, maskeleme testleri dahil) ve tüm Blazor barındırma testleriyle birlikte 46/46. Tam birim paketi 900/900 (#175 `AdvPrerequisiteUiTests` dahil); node `tests/web/*.test.mjs` 74/74. Tam entegrasyon paketi bu adımda çalıştırılmadı (ayrıca koşulacak).
- #175 ile aynı ad alanında birebir aynı `AdvPrerequisiteRule` kaydı geldiği için öğrenci modelindeki kopya kaldırıldı; öğrenci sayfaları ortak kaydı kullanır. #175 dosyaları değiştirilmedi.
- Sınır: bu doğrulama tarayıcı ve JS taşıması içermez; sayfa çizimi aynı modellerle bUnit'te sınandı, taşıma node testlerinde. Gerçek tarayıcı kabulü (nihai kabul) yapılmadı.
- T-ADV-02, 03 ve 06 gerçek tarayıcıda geçti. ADV-FR-06 için #186 karşılaştırması tamamlandı. [#186 karşılaştırma raporu](../ortam/testler/karsilastirma/evidence/t-adv-k/RAPOR.md) [#183 üçüncü koşu](../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md)
- Reddedilen talepte PLAN önerileri #184 ile eklendi. T-ADV-07 gerçek tarayıcıda geçti. [#185 T-ADV-07 raporu](../ortam/testler/adv-kabul/2026-12-09-t07/report.md)

**YZ kaydı:** Model ve sürüm: Claude Code (Claude Opus 5.5). Kullanılan adımlar: mevcut Web mimarisinin (ADV 2 danışman ekranı, CRS ve GRD istemcileri, `GrdCourseHeading`) ve öğrenci uçlarının incelenmesi, plan önerisi, hedef dilde kod ve test üretme, build ve hedefli test koşusu, belge güncelleme. İnsan kararları (Sinem, 08.12.2026): ayrı öğrenci istemcisi ve JS taşıması; `AddAdvStudentWeb()` kaydı; giriş noktaları NavMenu ve `CourseDetails.razor` (PLAN dosyalarına dokunulmadı); ders adları yalnız mevcut CRS API'sinden, alınamazsa "Ders #id"; yeni API/DTO yok; kabul testleri başarılı işaretlenmez. Gizli ön şart maskelemesi (göstergeler ve genel mesaj, toplam sayı yok) ekip onayıyla kesinleşti; arayüz backend dalına dokunmadan bu sözleşmeye göre güncellendi. Gerçek backend ile ortak doğrulama #171 main'e alındıktan sonra yapıldı (09.12.2026); nihai kabul testleri iki arayüz PR'ından sonraya bırakıldı. İnsan incelemesi: henüz yapılmadı. Harcanan süre: ölçülmedi.

### 1.16 Ön şart yönetimi arayüzü (08.12.2026; #175 ile main’de)

**Kapsam:** §1.14'teki ön şart API'si için Blazor yönetim sayfası. API sözleşmesi, K9/K9b davranışları, CSRF ve arka uç yetkisi değişmedi. #165 yönetim arayüzü mimarisi izlendi (`AdvManagementPage`, `AdvApiClient`, `adv-api.js` rota listesi, `AdvManagementLinks`).

**Uygulama:**
- `src/Moodle.Web/Pages/CoursePrerequisites.razor` (`/courses/{courseId}/manage-prerequisites`): listeleme, ekleme, düzenleme ve silme. Alanlar: tür (Hard/Soft), gerekli ders ID'si, not (en çok 1000 karakter). Gerekli ders adları CRS ders ayrıntısından okunur; okunamazsa "Ders #id" gösterilir.
- `src/Moodle.Web/Adv/AdvApiClient.Prerequisites.cs`: mevcut `GET`/`POST`/`PUT`/`DELETE …/prerequisites` uçları için istemci ve hata iletileri (`AdvPrerequisiteMessages`).
- `adv-api.js`: yalnız bu dört uç izin listesine eklendi; yazma istekleri antiforgery belirteci taşır, `DELETE` yalnız `?version=<sayı>` ile kabul edilir.
- Ders ayrıntısındaki `AdvManagementLinks`: "Ön koşulları yönet" bağlantısı eklendi; diğer yönetim bağlantıları değişmedi.
- `src/Moodle.Web/Auth/AuthApiClient.cs`: mevcut `GET /api/v1/auth/permissions` ucu için `PermissionsAsync` ve `HasCapabilityAsync` eklendi (yalnız istemci; uç ve `auth-api.js` değişmedi).

**Kararlar ve davranış:**
- Erişim: ön şart `GET` ucu yalnız `course.view` ister; yönetim yetkisini kanıtlamaz. Bağlantı ve sayfa, mevcut AUTH ucu `GET /api/v1/auth/permissions?courseId={id}&capabilities=adv.prerequisite.manage` ile `adv.prerequisite.manage` yetkisini ders bağlamında doğrudan sorgular (AUTH-FR-02, 03, 07; WBS-2 §3.3.2). `adv.capacity.manage` ve danışmanlık ayarları ucu kullanılmaz. Yanıt başka derse aitse, yetkiyi tam adıyla içermiyorsa ya da sorgu başarısızsa (oturum, bağlantı, geçersiz yanıt) bağlantı gösterilmez, sayfa listeyi hiç istemez ve yönetim denetimlerini göstermez. Yazma yetkisini her durumda arka uç denetler (değişmedi).
- Sürüm: düzenleme ve silme satırdaki `Version` değerini gönderir. `409 version_conflict` durumunda girilen değerler korunur, Kaydet "Güncel listeyi yükle" yapılana dek kapalı kalır; yeniden yüklemede sunucudaki sürüm alınır. Düzenlenen kural artık yoksa form kapanır.
- Hata eşlemesi: `adv_prerequisite_cycle`, `adv_prerequisite_duplicate`, `adv_prerequisite_self`, `course_not_found` (bulunamayan ve görünmeyen ders için aynı ileti; K9), `version_conflict` ve `403` için Türkçe iletiler; sunucu ayrıntısı kullanıcıya yansıtılmaz.
- Silme, satır içi onay panelinden ("Silmeyi onayla"/"Vazgeç") sonra gönderilir.

**Testler (08.12.2026, `2eb5ea1` tabanı ve commit edilmemiş değişiklikler):**
- Build 0 hata; 4 uyarı main'de önceden var ve bu değişikliğin dışındaki test dosyalarında (`AdvDecisionPostgresTests.cs` CS4014 ve xUnit1031, `CrsCourseEnrolmentCommandPostgresTests.cs` EF1002, `LocalDiskFileStoreTests.cs` xUnit2031).
- bUnit `AdvPrerequisiteUiTests` 23/23: iki yetkinin bağımsızlığı (danışmanlık ayarı yetkisi var, ön şart yetkisi yok → sayfa kapalı ve liste istenmez; ön şart yetkisi var, danışmanlık ayarı yetkisi yok → sayfa açık ve ayarlar ucu hiç çağrılmaz), başarısız ya da belirsiz yetki sorgusu (401, 500, geçersiz JSON, başka ders, büyük/küçük harf farkı, eksik liste), ad/ID gösterimi, ekleme gövdesi, biçim doğrulaması, döngü/tekrar/kendine ön şart/`course_not_found`/doğrulama hataları, sürüm çakışması ve yeniden kaydetme, kaldırılmış kural, silme onayı ve sürümü, silme çakışması, sunucu ayrıntısının gösterilmemesi.
- `AdvManagementUiTests` 9/9: bağlantı testi beş senaryoyla üç denetimin bağımsızlığını sınar (ör. ayarlar var/ön şart yok, ayarlar yok/ön şart var, yetki sorgusu başarısız).
- Hedefli ADV/CRS/AUTH web birim testleri 87/87; tam birim paketi 842/842.
- JS `tests/web/*.test.mjs` 70/70; `adv-prerequisite-api.test.mjs` CSRF, `?version=` zorunluluğu, reddedilen rotalar ve yetki sorgusunun aynı kökenli `GET` olarak gitmesini sınar.

**Açık noktalar:**
- Öğrenci yanıtlarında gizli ön şart bilgisinin maskelenmesi bu bölümün kapsamı dışındadır; #171 ile main'e alındı (§1.13, "Ön koşul görünürlüğü"). Yönetim listesi zaten K9b ile süzülür.
- T-ADV-01 işlevsel kabulü gerçek tarayıcıda geçti. [#183 üçüncü koşu](../ortam/testler/adv-kabul/2026-12-09-kosu3/report.md)

**YZ kaydı:**
- Model ve sürüm: Claude Code (Claude Opus 5.5).
- Kullanılan adımlar: #165 yönetim arayüzü mimarisinin ve §1.14 API'sinin incelenmesi, hedef dilde kod üretme, bUnit ve JS testleri, belge güncelleme.
- İnsan kararları: Sinem görev tanımında alanları, sürüm/çakışma işlemeyi, silme onayını ve API sözleşmesinin değişmemesini belirledi. Sinem dolaylı `adv.capacity.manage` denetimini reddetti; YZ'nin önerdiği mevcut AUTH permissions ucuyla doğrudan `adv.prerequisite.manage` sorgusunu onayladı (08.12.2026).
- İnsan incelemesi: henüz yapılmadı.
- Harcanan süre: ölçülmedi.

## 2. ADV 2: Danışman onay akışı (Fatma Zehra)

ADV-FR-04, 05, ADV-NFR-01: danışman rolü, onay/red, karar kaydı (karar veren, zaman, gerekçe), yetkisiz kişinin karar verememesi; onayda kontenjanın `FOR UPDATE` ile yeniden kontrolü; onaylanan talebin `ICourseEnrolmentCommand` ile CRS'ye kaydı; danışmanın bekleyen talepler ve onay/red sayfası. ADV 1 iskeletine bağlıdır.

T-ADV-04, 05 ve 08 için geliştirme kanıtı [ADV 2 test kaydında](donusum/ADV.md#adv-2-danışman-onay-akışı). #185 hazırlığındaki yönetici reddi T-ADV-05’in karar alanları için ek kanıttır. Bağımsız ADV 2 tarayıcı kabulü bekliyor. [#185 T-ADV-07 raporu](../ortam/testler/adv-kabul/2026-12-09-t07/report.md)

### 2.1 Kapsam ve gereksinimler

**Durum (07.12.2026, `fatma/adv2`).** Gerçek `IAdvisorDecisionService`, iki HTTP ucu ve danışman onay sayfası yapıldı. Sinem'in ADV iskeleti (#114), ADV 1 servisleri (#119), yönetim servisleri (#125), İrem'in ADV yetkileri (#123) ve ileri tarihli kayıtların kontenjana sayılması (#129) üzerine kuruldu.

| Kimlik | Sınıf | Öncelik | Durum |
| --- | --- | --- | --- |
| ADV-FR-04 | Y | M | **Yapıldı.** Danışman yalnız etkin atamalı öğrencilerinin danışman onayı bekleyen taleplerini görür ve onaylar ya da reddeder; onaylanan talep `ICourseEnrolmentCommand` ile CRS'ye kaydedilir. |
| ADV-FR-05 | Y | M | **Yapıldı.** Karar veren, zaman ve gerekçe talep satırında tutulur; ret gerekçesi zorunludur. |
| ADV-NFR-01 | Y | M | **Yapıldı.** Danışman olmayan (başka danışman, öğrencinin kendisi, öğretmen) karar veremez, `403`. |

"Danışman rolü" bir AUTH ders rolü değildir: danışmanlık ADV'nin `adv_advisor_assignments` verisidir (K4). Danışman ataması ucu (`POST /students/{id}/advisor`, WBS-2 §3.3.2) bu işin kapsamında yapılmadı; atamalar aktarım/örnek veri ya da veritabanı ile girilir.

### 2.2 Tasarım

- **Uçlar (WBS-2 §3.3.2):** `GET /api/v1/enrollment-requests?status=pending[&advisorId=]` ve `POST /api/v1/enrollment-requests/{id}/decision` (`{decision: "approve"|"reject", reason, version}`). `status` yalnız `pending` olabilir (`422 invalid_status`); `advisorId` başka danışman içinse yalnız site yöneticisi (`403`). Liste yanıtı sözleşmedeki `EnrolmentRequestInfo` alanlarına ders adını ekler (yalnız gösterim, sözleşme değişmedi). Karar ucu antiforgery ister (`CookieWriteProtection`).
- **Yetki:** öğrencinin etkin danışmanı ya da site bağlamında `adv.request.decide` (İrem #123'te yalnız site yöneticisi). CRS `course.role.assign`'ı tekrar kontrol etmez (ekip kararı). Uçlar AUTH yer tutucularıyla `503 auth_not_ready` döner.
- **Kontrol sırası (sözleşme §5.6):** 401 → talep `FOR UPDATE` → 404 → 403 → `409 version_conflict` → `409 adv_request_not_pending` → `422 adv_reason_required` / `adv_reason_too_long` → (ret) `409 adv_already_enrolled` / (onay) K7 `409 adv_prerequisite_no_longer_met` → `409 adv_course_full` / `adv_enrolment_conflict`. Her `404/409/422`'de ADV transaction'ı geri alınır; talep `Pending` kalır, sürümü değişmez.
- **Kilit sırası (ekip kararı, §6):** talep satırı (`FOR UPDATE`, ADV) → ADV kontenjan kilidi K1 (`IStudentCapacityGate`, mevcut ADV transaction'ına katılır, sınırı kilit altında okur) → CRS ders kilidi (komutun içinde). Ret de aynı sırayla K1'i alır; "zaten kayıtlı" kontrolü gated kayıt yollarıyla sıralanır.
- **Danışman onayı istemeyen `Pending` talep (`RequiresAdvisorApproval = false`)** yarım kalmış otomatik onaydır; karar ucu onu `409 adv_request_not_pending` ile reddeder ve listede göstermez. Gerekçe: ADV 1'in otomatik onay yolu önce K1'i, sonra talep satırını alır; karar akışı böyle bir satırı kilitleyip K1'i bekleseydi PostgreSQL deadlock (40P01) oluşurdu. `409`, K1'den önce döndüğü için döngü oluşmaz.
- **Gerekçe uzunluğu** (1000) her iki kararda kilitten ve komuttan önce kontrol edilir; aksi halde onayda CRS kaydı commit edilip ADV yazımı sınırda başarısız olurdu.
- **Kısmi başarısızlık (§6):** CRS kaydı commit edilip ADV commit edilemezse talep `Pending` kalır; sonraki onay `AlreadyActiveStudent` ile `Approved` olur, ret `409` alır.
- **Danışmanın öğrenci listesi:** `IAdvisorAssignmentQuery`'de bu sorgu yok; arayüze metot eklenmedi. Liste ADV modülünün kendi `AdvDbContext`'inden okunur. Sinem'in altıncı ortak sözleşmesi gelince ona taşınacak.

### 2.3 Uygulama

- `src/Moodle.Infrastructure/Advising/AdvAdvisorDecisionService.cs`: gerçek servis; `TimeProvider` ile zaman, `DecidedAt` mikrosaniyeye yuvarlanır.
- `src/Moodle.Api/Advising/AdvDecisionEndpoints.cs`: uçlar, `AdvisorDecisionBody`, `AdvPendingRequestView`, `AdvDecisionAuthorization`.
- `src/Moodle.Web/Adv/` (`AdvApiClient`, `AdvBrowserHttpHandler`, `AdvModels`), `src/Moodle.Web/wwwroot/adv-api.js` (yalnız iki rota; POST'ta antiforgery belirteci), `src/Moodle.Web/Pages/AdvisorRequests.razor` (`/advising/requests`): bekleyen talepler, "Onayla" (isteğe bağlı not), "Reddet" (zorunlu gerekçe), `409`'larda "talep beklemede kaldı" mesajı.
- Ortak dosyalar (kullanıcı onayıyla): `DependencyInjection.cs` (sahteler kapalıyken gerçek servis; kullanılmayan `DevelopmentOnly` yardımcısı kaldırıldı), `Program.cs` (`AddAdvDecisionApi`, `AddAdvWeb`, `MapAdvDecisionEndpoints`), `NavMenu.razor` ("Danışman onayları"), Sinem'in `AdvSkeletonTests.cs` üretim DI beklentisi (`Assert.Throws` → `Assert.IsType<AdvAdvisorDecisionService>`). Yeni migration ve şema değişikliği yok.

### 2.4 Testler

Koşu 07.12.2026, gerçek PostgreSQL 17 (Testcontainers):

- `AdvDecisionPostgresTests` 14/14: liste kapsamı (geçmiş atama, başka danışman, otomatik onay talebi, karara bağlanmış talep hariç), onay ve karar kaydı (`EnrolledBy` = danışman), zorunlu gerekçe, uzun not `422` ve kayıt yok, yetki (`401/403/404`, yönetici izinli), otomatik onay talebine `409`, sürüm çakışması, K7, dolu ders ve çakışan kayıt, etkin öğrenciye ret `409`, kısmi başarısızlık ve yeniden onay, **iki eşzamanlı onayda tek boş yer** (K1 üçüncü bağlantıda tutulur, iki isteğin K1'de beklediği `pg_locks` ile doğrulanır, sonra bırakılır: tam bir onay, bir `409 adv_course_full`), onay ile eşzamanlı elle kayıt (deadlock yok, onay kontenjanı aşmaz), aynı talebe eşzamanlı iki karar.
- `AdvDecisionEndpointTests` 4/4: HTTP akışı, ders adı, ret, `401/403/422/400/409`, üretim DI'sinde gerçek servis.
- `AdvDecisionTests` (birim ve bUnit) 18/18; `tests/web/adv-api.test.mjs` 4/4.

### 2.5 YZ kaydı

| Tarih | Araç | İş | Süre (YZ) |
| --- | --- | --- | --- |
| 07.12.2026 | Claude Code | Plan, reviewer (2 tur), servis, uçlar, sayfa, testler, belgeler | Rapordaki başlangıç–bitiş (`date`) |

Reviewer düzeltmeleri: gerekçe uzunluğunun onayda da kilitten önce kontrolü, `RequiresAdvisorApproval = false` talebine `409` ve gerekçesi, yarış testinin K1'i gerçekten sınaması (`pg_locks`), kısmi başarısızlık testinde başarılı komuttan sonra hata, hata yolunda `ChangeTracker` temizliği, `DecidedAt` hassasiyeti.

### 2.6 Sınırlılıklar

- **U-8:** `CourseDeletedAt` main'de yok. Kilitten sonra "ders silinmiş mi" kontrolü Sinem'in U-8 PR'ından sonra eklenecek. Bugün silinmekte olan derste komut `404` verir, talep `Pending` kalır; silinmiş dersin talepleri listede `courseName = null` ile görünebilir.
- **Altıncı ortak sözleşme:** danışmanın öğrencileri `AdvDbContext`'ten okunuyor; sözleşme gelince taşınacak.
- **404/403 tutarsızlığı:** sözleşme sırası (404 → 403) gereği, oturumu olan biri talep kimliğinin varlığını `403` ile öğrenebilir; `IEnrolmentRequestService.GetAsync` ise görme yetkisi olmayana `404` döner.
- **Gizli ders:** danışman onayı gizli derste de kaydı açar (görünürlük kontrolü sözleşmede yok).
- **Sahte servis farkı:** `FakeAdvisorDecisionService` `RequiresAdvisorApproval = false` olan `Pending` talebi onaylıyor; gerçek servis `409` veriyor.
- Öğrenci adı arayüzde gösterilmiyor (kullanıcı dizini sözleşmesi yok), "Öğrenci #id" yazılıyor. Danışman ataması ucu yok. Bağımsız WBS-5 karşılaştırması yapılmadı.

## 3. PLAN, alternatif ders önerisi ve Moodle parola doğrulayıcı (İrem)

PLAN-FR-01–05, PLAN-NFR-01; ADV-FR-07 (PLAN ile ortak kısıt sözlüğü); öğrencinin plan sayfası ve danışmanın salt okunur görünümü; Moodle parola doğrulayıcı (`IPasswordHasher`, `SuccessRehashNeeded`). ADV'ye sahte gerçeklemeyle bağlanır.

### 3.1 Kapsam ve gereksinimler

| Kimlik | Sınıf | Öncelik | Açıklama |
| --- | --- | --- | --- |
| PLAN-FR-01 | Y | M | Zorunlu ön şartları sağlanan dersleri listeleme. |
| PLAN-FR-02 | Y | S | Yumuşak kısıtı sağlanmayan dersi uyarı etiketiyle listede tutma. |
| PLAN-FR-03 | Y | S | Kontenjanı dolu dersi "dolu" etiketiyle işaretleme. |
| PLAN-FR-04 | Y | M | Her önerilen/engellenen ders için en az bir gerekçe. |
| PLAN-FR-05 | Y | C | Danışman/yönetici salt okunur görünüm. |
| PLAN-NFR-01 | Y | M | Başka öğrencinin plan verisine yetkisiz erişimin reddi. |
| ADV-FR-07 | Y | C | PLAN alternatifleri #184 ile reddedilen talebin ayrıntısında gösterilir. T-ADV-07 gerçek tarayıcıda geçti. [#185 T-ADV-07 raporu](../ortam/testler/adv-kabul/2026-12-09-t07/report.md) |

Moodle parola doğrulayıcı ayrı bir gereksinim kimliğine bağlı değildir; ekip kararı tablosundaki "Parolalar" satırının uygulamasıdır (bu bölümün girişi).

### 3.2 Tasarım

PLAN kendi kısıt modelini tanımlamaz; ADV'nin (Sinem, henüz yazılmadı) ürettiği `hard`/`soft` ön şart kurallarını ve CRS'nin (gerçek) müfredatını tüketir. Veritabanı tablosu yok — PLAN-FR-01–04'ün hepsi "şu an hesapla ve göster" türünden, kalıcı durum gerektirmiyor.

Bağlı arayüzler (hepsi `src/Moodle.Application/Abstractions/`):
- `IPrerequisiteQuery`, `ICapacityQuery` — Sinem'in yayımladığı [ADV ortak sözleşmeleri](ADV-Ortak-Sozlesmeler-v3.md) §5.1/§5.2 ile birebir; ADV henüz yazılmadığından `Moodle.Infrastructure.Fakes.FakePrerequisiteQuery`/`FakeCapacityQuery` ile karşılanır (CRS hazır olmadan önce `IEnrolmentQuery`→`FakeEnrolmentQuery` ile aynı desen).
- `ICourseCatalogQuery` — CRS'ye eklendi (`CrsService.ListAllAsync`), **sahte değil**; CRS zaten gerçek.
- `IAdvisorAssignmentQuery` — Sinem'in 5 sözleşmesinde karşılığı yok ("öğrencinin aktif danışmanı kim" sorusu hiçbirinin kapsamında değil); PLAN-FR-05 için gerekli olduğundan kendi küçük arayüzüm olarak eklendi, `FakeAdvisorAssignmentQuery` ile karşılanır. ADV gerçek `AdvisorAssignment` varlığını sunduğunda buraya bağlanabilir ya da ekip bunu 6. ortak arayüz olarak ADV'nin kendi listesine eklemeyi tercih edebilir — **ekibe açık bir not.**

Yetkilendirme genel `CapabilityRules`/`ContextRef.ForCourse` ders modelini kullanmaz: PLAN'ın doğal bağlamı bir öğrencidir, ders değil. `PlanAuthorization` kendi dar kuralını uygular: sahibi, atanmış danışmanı (yukarıdaki `IAdvisorAssignmentQuery`) veya yeni `plan.viewall` yetkisine (`CapabilityRules`, yalnızca site yöneticisi) sahip biri.

**K-4/U-6 (ADV yetkisinin `CapabilityRules`'a nereye ekleneceği) açık bırakıldı.** `plan.viewall` yalnızca PLAN'a özgüdür, danışman rolünden bağımsızdır. "Danışman" rolü ve ona ait karar/onay yetenekleri (ADV-FR-04/05) Fatma Zehra'nın ADV 2 görevine yazılı; o rol modeli netleşmeden `CapabilityRules`'a ADV'ye özgü bir yetenek eklemek erken olur. Öneri: K-4'e ekip cevabı Fatma Zehra'nın ADV 2 PR'ında verilsin.

Moodle parola doğrulayıcı: `IPasswordHasher<AppUser>` özel gerçeklemesi (`MoodleLegacyPasswordHasher<TUser>`), eski (Moodle) hash biçimini (**SHA-512 crypt/`$6$`**, bu makinedeki gerçek `moodle-docker` veritabanı sorgulanarak doğrulandı — bkz. [AUTH dönüşüm kaydı §5](donusum/AUTH.md)) tanıyıp `PasswordVerificationResult.SuccessRehashNeeded` döndürerek ASP.NET Identity'nin otomatik yeniden-hash'lemesini tetikler (`AuthService`'te ek kod gerekmez). DI kaydı bilerek `AddIdentityCore`'dan **önce** yapılır (Identity'nin `TryAddScoped` kaydını geçersiz kılmaması için).

### 3.3 Uygulama

| Katman | Dosyalar |
| --- | --- |
| Öneri motoru | `src/Moodle.Application/Planning/PlanRecommendationService.cs` — `BuildPlanAsync` (PLAN-FR-01–04), `SuggestAlternativesAsync` (ADV-FR-07) |
| API | `src/Moodle.Api/Planning/PlanEndpoints.cs` (`GET /students/me/plan`, `GET /students/me/plan/alternatives/{id}`, `GET /students/{studentId}/plan`), `PlanAuthorization.cs` (PLAN-NFR-01, PLAN-FR-05) |
| Sayfa | `src/Moodle.Web/Pages/Plan.razor` (kendi planım), `AdvisorPlan.razor` (danışman salt okunur), `src/Moodle.Web/Plan/` (API client, page base, bileşenler) |
| Domain | `src/Moodle.Domain/Advising/PrerequisiteKind.cs` — sözleşmenin derlenmesi için eklenen tek tip; diğer dört ADV varlığı ve migration Sinem'in iskelet PR'ının kapsamındadır |
| Yetki | `src/Moodle.Application/Auth/CapabilityRules.cs`'e `plan.viewall` eklendi |
| Parola doğrulayıcı | `src/Moodle.Infrastructure/Auth/MoodleLegacyPasswordHasher.cs`; `Moodle.Infrastructure.csproj`'a `CryptSharpStandard` 1.0.0 paketi eklendi (SHA-512 crypt/`$6$` desteği); DI kaydı `DependencyInjection.cs`'te |

Migration/tablo yok (PLAN'ın kendi kalıcı durumu yok). PR'lar bu dalda: `irem/wbs4-plan-module`, `irem/wbs4-plan-adv-contracts-alignment` (ADV sözleşme hizalaması, bkz. §3.5), `irem/wbs4-moodle-password-hasher`.

### 3.4 Testler

5 birim testi (`PlanRecommendationServiceTests`, saf öneri motoru), 7 birim testi (`PlanAuthorizationTests`, sahip/danışman/yönetici/yabancı/anonim dallanması) — **Yeni koşu**, 521 birim testinin tamamı yeşil.

**Yeni koşu (05.12.2026), canlı sistemde (`localhost:8080`) `curl` ile uçtan uca doğrulama:** `ogrenci1` (SENG101 tamamlanmış) → SENG201 önerildi, CENG301 engellendi; `danisman1` kendi öğrencisinin (#6) planını görebildi, atanmadığı öğrencinin (#8) planında 403 aldı; `ogrenci2` başka öğrencinin planında 403 aldı; `alternatives/3` (CENG301 reddi) → SENG201 döndü.

**Parola doğrulayıcı:** gerçek `moodle-docker` veritabanından `ogrenci1`'in gerçek özeti çekilip ayrı bir betikle doğrudan doğrulandı: `Crypter.CheckPassword("ogrenci1", <gerçek özet>)` → `True`, yanlış şifreyle `False` (ayrıntı: [AUTH dönüşüm kaydı §5](donusum/AUTH.md)). 9 birim testi (`MoodleLegacyPasswordHasherTests`), 2 entegrasyon testi (`MoodleLegacyPasswordHasherIntegrationTests`, gerçek PostgreSQL + gerçek HTTP: SHA-512 crypt özetiyle veritabanına yazılmış kullanıcı `/api/v1/auth/login`'e eski parolasıyla giriş yapıyor, başarılı girişten sonra özetin Identity biçimine döndüğü ve aynı parolayla ikinci girişin çalıştığı doğrulanıyor; yanlış parolada özetin değişmediği de ayrıca doğrulanıyor). Tüm paket (530 birim + AUTH entegrasyon alt kümesi 61) yeniden koşuldu, regresyon yok.

### 3.5 YZ kaydı

**Model ve sürüm:** Claude Code (Claude Sonnet 5).
**Kullanılan adım(lar):** Kodun anlaşılması (GRD'nin my-grades/authorization/API-client deseni, CRS'nin ICourseDirectory/IEnrolmentQuery deseni), gereksinim eşleştirmesi (WBS-1 §5.5, §4.3.9), hedef dilde kod üretme, test senaryosu üretme.
**Verilen bağlam:** WBS-1 §5 (PLAN), §4.3 (ADV), WBS-2 §3.3 (ADV veri/API tasarımı, İrem'in kendi önceki tasarımı), mevcut `GrdEndpoints.cs`/`GrdAuthorization.cs`/`GrdService.cs`/`MyGrades.razor`/`GrdApiClient.cs`/`GrdPageBase.cs` (desen), `CrsService.cs`, `DependencyInjection.cs`'teki Fake/DI deseni.
**Yapılan iş:** 4 yeni arayüz + 4 sahte gerçekleme, `CrsService`'e `ICourseCatalogQuery` eklenmesi, öneri motoru, API+yetki, Blazor sayfaları, 12 birim testi; tamamı tek oturumda üretildi.
**Yapılan düzeltmeler:** İlk kapasite testinde (`Full_course_is_flagged_full_instead_of_recommended`) `AlwaysFullCapacity` sahtesinin TÜM dersleri dolu saydığı unutulup yalnızca tek bir "dolu" ders beklenmişti; test, CENG301'in zaten hard ön şart yüzünden engellendiğini de hesaba katacak şekilde düzeltildi. İlk taslaktaki kullanılmayan/derlenmeyen bir yardımcı arayüz (`ICapacityQueryOverride`) temizlendi.
**İnsan incelemesi:** Henüz tamamlanmadı (döngüsel kural: Seray → İrem → Sinem → Aslı Ceren → Fatma Zehra → Seray).
**Harcanan süre:** Ölçülmedi.
**Kanıt:** Bu PR'ın dalları (`irem/wbs4-plan-module`); 521 birim + 510 entegrasyon testi (tüm paket) yeşil.

**Takip (05.12.2026, aynı gün): ADV sözleşme hizalaması.** PLAN ilk kez main'e birleştirildikten kısa süre sonra Sinem'in [ADV ortak sözleşmeleri](ADV-Ortak-Sozlesmeler-v3.md) (PR #72) push'landığı fark edildi — ilk taslağımdaki `IPrerequisiteQuery`/`ICapacityQuery` (basit `string Kind`/`bool IsFullAsync`) onun yayımladığı gerçek sözleşmeden farklıydı. Kullanıcıyla (İrem) birlikte karar verildi: hemen hizala. Arayüzler ve Fake'ler Sinem'in §5.1/§5.2'siyle birebir değiştirildi, `PlanRecommendationService` ön şart tatmin mantığını kendisi yorumlamayıp ADV'nin `EvaluateAsync`'ine devredecek şekilde sadeleştirildi. Tüm testler tekrar yeşil. **Kanıt:** dal `irem/wbs4-plan-adv-contracts-alignment`.

**Takip (05.12.2026): Moodle parola doğrulayıcı.** `MoodleLegacyPasswordHasher<TUser>` yazıldı (ayrıntı: [AUTH dönüşüm kaydı §5](donusum/AUTH.md)); ilk sürümde özet biçimi bcrypt varsayılmıştı. **Takip (aynı gün):** bu makinede zaten kurulu `moodle-docker` veritabanı container'ı başlatılıp `m_user.password` sorgulandı — gerçek biçim bcrypt değil, **`$6$rounds=...` (SHA-512 crypt)** çıktı; ilk varsayım yanlıştı. `BCrypt.Net-Next` → `CryptSharpStandard`'a geçildi, doğrulayıcı yeniden yazıldı ve `ogrenci1`'in gerçek özetiyle doğrudan doğrulandı. **Kanıt:** dal `irem/wbs4-moodle-password-hasher`.

### 3.6 Sınırlılıklar

- **Moodle parola doğrulayıcısının özet biçimi artık doğrulanmış durumda** (bu makinedeki gerçek `moodle-docker` veritabanı, bkz. yukarı) — ancak yalnızca tek bir Moodle kurulumu/örnek veri setinde gözlemlendi. Gerçek aktarım sırasında (Seray'ın işi) her kullanıcının gerçek özetinin de `$6$` ile başladığı ayrıca teyit edilmeli; farklı bir doğrulama eklentisi (`auth_*`) kullanan hesaplar varsa farklı bir biçim çıkabilir.
- **`IAdvisorAssignmentQuery` örnek veriye gömülü sabit verilerle çalışıyor** (danışman-öğrenci ataması kod içinde sabit), gerçek ADV `AdvisorAssignment` tablosu gelene kadar.
- **ADV'nin gerçek `EvaluateAsync`/`GetAsync` davranışı doğrulanmadı** — yalnızca sahte gerçeklemeye karşı test edildi; Sinem'in gerçek servisi bağlanınca WBS-5 karşılaştırması gerekir.

## 4. Veri aktarımı 1 ve regresyon paketi (Seray)

Aktarım aracının iskeleti ve `IMigrationStep` arayüzü; kullanıcılar, roller, kategoriler, dersler, kayıtlar (id'ler korunur, en yetkili rol, `EnrolledBy`/`EnrolledAt`); tekrar çalıştırılabilirlik, sayı karşılaştırma raporu ve kaybolan bilgi raporu. Regresyon paketi: Playwright ve JS testlerinin CI'a eklenmesi.

**Durum (06.12.2026, main `565aa5a`).** Aktarım aracı (PR #121) ve AUTH/CRS adımları (PR #122) main'de. Sayı ve kaybolan bilgi raporunu araç her koşuda üretir. **07.12.2026'da gerçek Moodle 5.3.1 kurulumunda (ekip örnek verisi) deneme, ilk ve tekrar koşusu yapıldı**; sayılar Moodle'da ve hedefte bağımsız sorgularla karşılaştırıldı, fark yok (§4.4). `EnrolledBy ← modifierid` eşlemesi ilk sürümde eksikti, PR #127 ile eklendi (§4.6). Regresyon paketi (Playwright ve JS testlerinin CI'a eklenmesi) PR #166 ile main'de; main CI'ında `js-tests` ve `e2e` işleri başarılı (10.12.2026 kontrolü, §4.1).

### 4.1 Kapsam ve gereksinimler

Aktarımın WBS-1'de ayrı gereksinim kimliği yoktur. Dayanak: [WBS-2](WBS-2-tasarim.md) "Moodle veri aktarımı" (tek yönlü, Moodle'a yazmaz, kimlik eşlemesi korunur), §0 ekip kararları (Parolalar, Kimlikler, Roller ve kayıt yöntemleri, ADV-BR-01) ve [ADV ortak sözleşmeleri §7](ADV-Ortak-Sozlesmeler-v3.md#7-aktarım-eşlemesi-wbs-4).

| İş | Durum | Kanıt |
| --- | --- | --- |
| Aktarım aracı: `IMigrationStep`, bağımlılık sırası, `migration_id_map`, deneme modu (`--dry-run`), `--only`, boş hedef koruması, Markdown/JSON rapor | Yapıldı | PR #121, PR #122 (`--only`) |
| `auth.users`: Moodle id korunur, misafir alınmaz, `$6$` parola özeti taşınır | Yapıldı | PR #122 |
| `auth.roles`: `siteadmins` → SiteAdmin, sistem bağlamı `manager` → Manager | Yapıldı | PR #122 |
| `crs.categories`, `crs.courses`, `crs.sections` (id korunur, site dersi alınmaz) | Yapıldı | PR #122 |
| `crs.enrolments`: id korunur, aynı derste en yetkili rol, yöntemler tek kayda düşer | Yapıldı | PR #122 |
| `EnrolledAt` ← `timecreated` | Yapıldı | PR #122 |
| `EnrolledBy` ← `modifierid` (ekip kararı, ADV-BR-01) | Yapıldı (PR #127); #122'de eksikti | §4.6 |
| Tekrar çalıştırılabilirlik (ikinci koşuda ekleme/güncelleme yok, parola ezilmez) | Yapıldı; test verisiyle ve gerçek Moodle'da (tekrar koşusu 0 ekleme/0 güncelleme) | §4.4 |
| Sayı karşılaştırma raporu | Yapıldı: araç raporu + Moodle ve hedefte bağımsız sayım ve alan karşılaştırması, gerçek Moodle (örnek veri) üzerinde; bağımsız sorgular araca gömülü değil, ayrı SQL dosyası | §4.4 |
| Kaybolan bilgi raporu | Yapıldı: araç raporu gerçek Moodle'da üretildi; maddelerin etkilediği satırlar Moodle'da sayıldı | §4.6 |
| Regresyon paketi (Playwright, JS → CI) | Yapıldı (PR #166). 10.12.2026 kontrolü: main CI'ında `js-tests` ve `e2e` başarılı, ör. CI #372 `11b6c45` ([koşu](https://github.com/fzzehra/moodle-modernization/actions/runs/48548927956)). İlk yazım (08.12.2026): `ci.yml`'a `js-tests` (`node --test tests/web/*.test.mjs`, yerelde 63/63) ve `e2e` (izole Compose: PostgreSQL 17 + ClamAV + örnek veri, `tests/e2e/run-isolated.sh`, Playwright raporu artifact) işleri eklendi; yeni çöp kutusu senaryosu eklendi. Bulutta ClamAV imza sunucusu engelli olduğu için e2e yerelde koşulamadı, ilk sonuç CI'dan geldi | PR #166, `.github/workflows/ci.yml` |

### 4.2 Tasarım

- **Araç:** Ayrı konsol projesi `src/Moodle.Migration`. Moodle veritabanını yalnız okur, hedef PostgreSQL'e yazar. `dotnet run --project src/Moodle.Migration -- --source <moodle> --target <yeni> [--dry-run] [--only a,b] [--report-dir <klasör>]`.
- **Adım sözleşmesi:** Her adım "Moodle id'sine göre varsa güncelle, yoksa ekle" yapar ve `migration_id_map(entity, moodle_id, new_id)` tablosuna eşleme yazar. AUTH ve CRS'de Moodle id'si korunduğu için `new_id = moodle_id`. Açık id ile eklemeden sonra kimlik sayacı `setval` ile ileri alınır. Adım hatasında o adım hiçbir satır yazmaz (tek transaction) ve ona bağlı adımlar atlanır.
- **Sıra:** `auth.users` → `auth.roles`; `crs.categories` → `crs.courses` → `crs.sections`; `auth.users` + `crs.courses` → `crs.enrolments` → `adv.completed_courses` (Sinem, §1.10).
- **Boş hedef koruması:** Hedefte kullanıcı veya ders varken eşleme tablosu boşsa (örnek veri yüklenmiş olabilir) araç başlamaz (§0 "Kimlikler").
- **Rapor:** Her koşu `report.md` ve `report.json` yazar: adım başına durum, Moodle satır sayısı, eklenen, güncellenen, atlanan, hata; ardından "Kaybolan bilgi" ve "Hatalar" listeleri.

**Eşleme özeti**

| Moodle | Yeni sistem | Kural |
| --- | --- | --- |
| `user` | `AspNetUsers` | id korunur; `guest` alınmaz; `$6$` özeti olduğu gibi taşınır (ilk girişte Identity biçimine geçer, §3); başka biçimde parola boş, `RequirePasswordChange = true`; `auth = nologin` veya `suspended` → askıda; `deleted` → `Deleted = true`; yeniden koşuda parola özeti ezilmez |
| `config.siteadmins`, `role_assignments` (sistem bağlamı) | `AspNetUserRoles` | SiteAdmin, Manager; diğer sistem rolleri alınmaz |
| `course_categories` | `crs_categories` | id ve üst kategori korunur; ad 255 karaktere kısaltılır |
| `course` | `crs_courses` | site dersi (kategori 0) alınmaz; kısa ad/idnumber çakışması veya uzunluk aşımı hata verir, veri kesilmez |
| `course_sections` | `crs_sections` | adı boşsa 0 → "Genel", diğerleri → "Bölüm N"; `crs.sections` eşlemesini ASG adımı kullanır |
| `user_enrolments` + `enrol` + `role_assignments` (ders bağlamı) | `crs_enrolments` | rol: editingteacher > teacher > student; rol ataması yoksa Student; aynı ders-kullanıcı çiftinin ikinci yöntemi atlanır; `status = 1` → askıda; `timestart`/`timeend` → `StartsAt`/`EndsAt`; `timecreated` → `EnrolledAt`; `modifierid` → `EnrolledBy` (`0` veya aktarılmamış kullanıcı → `null`); yeniden koşuda boş `EnrolledBy`/`EnrolledAt` doldurulur, dolu değer ezilmez |

### 4.3 Uygulama

| Katman | Dosyalar |
| --- | --- |
| Sözleşme | `src/Moodle.Application/Migration/` (`IMigrationStep`, `IIdMap`, `MigrationContext`, `MigrationReport`) |
| Yürütücü | `src/Moodle.Infrastructure/Migration/MigrationRunner.cs`, `IdMaps.cs` (`NpgsqlIdMap`, `DryRunIdMap`), `MigrationHelpers.cs` |
| AUTH adımları | `src/Moodle.Infrastructure/Migration/Auth/AuthUsersStep.cs`, `AuthRolesStep.cs` |
| CRS adımları | `src/Moodle.Infrastructure/Migration/Crs/CrsCategoriesStep.cs`, `CrsCoursesStep.cs`, `CrsSectionsStep.cs`, `CrsEnrolmentsStep.cs`; kayıt: `AuthCrsMigrationRegistration.cs` |
| CLI | `src/Moodle.Migration/Program.cs` (AUTH, CRS, ADV `DbContext`'leri ve `adv.completed_courses` kaydı) |

Migration (şema) değişikliği yok; `migration_id_map` tablosunu araç ilk koşuda kendisi oluşturur. PR'lar: #121 (iskelet), #122 (AUTH/CRS adımları, CLI kaydı, `--only`).

### 4.4 Testler ve aktarım raporları

**Test verisiyle koşu.** `AuthCrsMigrationTests` gerçek PostgreSQL 17'de (Testcontainers) küçük bir Moodle tablo kümesi kurar (5 kullanıcı, 2 kategori, 3 ders, 4 bölüm, 4 kayıt) ve aracın sayılarını doğrular:

| Adım | Moodle | Eklenen | Atlanan / not |
| --- | --- | --- | --- |
| `auth.users` | 5 | 4 | 1 (guest) |
| `crs.categories` | 2 | 2 | 0 |
| `crs.courses` | 2 | 2 | site dersi sayıma girmez, kaybolan bilgiye yazılır |
| `crs.sections` | 4 | 3 | 1 (site dersinin bölümü) |
| `crs.enrolments` | 4 | 3 | 1 (aynı ders-kullanıcı çiftinin ikinci yöntemi) |

Aynı testte: deneme modu hiçbir şey yazmaz ama sonraki adımlar eşlemeyi görür; ikinci koşuda tüm adımlarda eklenen ve güncellenen 0'dır; kullanıcının sonradan değiştirdiği parola özeti ezilmez; kaynakta değişen ders adı ve soyadı üçüncü koşuda "güncellendi" sayılır; student + teacher rolü olan kullanıcı Teacher alır; `$2y$` özetli kullanıcıda parola boş ve parola değişikliği zorunludur. İkinci test: kaynakta yinelenen kısa ad hedefe hiçbir şey yazmadan hata verir. `AuthCrsPlanTests` (birim) adım sırasını denetler.

**Yeni koşu (06.12.2026, main `565aa5a`, bulut ortamı, PostgreSQL 17 Testcontainers):** birim `FullyQualifiedName~Migration` filtresi 10/10 başarılı (`MigrationRunnerTests`, `AuthCrsPlanTests` dahil); entegrasyon `AuthCrsMigrationTests` + `CourseCompletionsMigrationTests` 3/3 başarılı, 0 atlanan. Tam paket bu bölüm için koşulmadı.

**Gerçek Moodle verisiyle koşu (07.12.2026, main `d734aee`, bulut).** Kaynak: izole Moodle 5.3.1 (`cfe123f2`, `moodle-docker`, PostgreSQL 17), ekip örnek verisi [`ortam/ornek-veri.feature`](../ortam/ornek-veri.feature) (14/14 adım). Hedef: boş PostgreSQL 17, şema migration'larla kuruldu, örnek veri yüklenmedi. Araç tüm kayıtlı adımlarla üç kez koşuldu: deneme (`--dry-run`), ilk koşu, tekrar. Üçü de başarılı (çıkış 0), her biri ~2,5 sn. Kanıt: [`ortam/testler/wbs4-auth-crs-gercek/`](../ortam/testler/wbs4-auth-crs-gercek/NOT.md) (üç `report.md`/`report.json`, SQL dosyaları ve çıktıları).

| Adım | Moodle (bağımsız sayım) | Araç: Moodle | Eklenen (ilk) | Atlanan (ilk) | Hedef (bağımsız sayım) | Tekrar: eklenen / güncellenen | Fark |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `auth.users` | 17 `m_user` (1 guest) | 17 | 16 | 1 (guest) | 16 `AspNetUsers` (id 2–17) | 0 / 0 | Beklenen −1 (guest) |
| `auth.roles` | 1 site yöneticisi (`siteadmins`) + 1 sistem `manager` | 2 | 2 | 0 | SiteAdmin 1, Manager 1 | 0 / 0 | Yok |
| `crs.categories` | 4 | 4 | 4 | 0 | 4 | 0 / 0 | Yok |
| `crs.courses` | 4 `m_course` (1 site dersi) | 3 | 3 | 0 | 3 | 0 / 0 | Beklenen −1 (site dersi) |
| `crs.sections` | 15 (site dersinin bölümü yok) | 15 | 15 | 0 | 15 | 0 / 0 | Yok |
| `crs.enrolments` | 24 `user_enrolments` = 24 tekil ders-kullanıcı çifti | 24 | 24 | 0 | 24 (Student 20, Teacher 1, EditingTeacher 3) | 0 / 0 | Yok |
| `adv.completed_courses` | 0 `course_completions` | 0 | 0 | 0 | 0 | 0 / 0 | Yok |

- **Deneme koşusu** ilk koşuyla aynı sayıları verdi ve hedefe yazmadı (ilk koşu yine 16/2/4/3/15/24 ekledi).
- **Kimlik koruma:** `migration_id_map` 62 satır (16 + 4 + 3 + 15 + 24), hepsinde `moodle_id = new_id`.
- **Alan karşılaştırması** (Moodle ↔ hedef, id sırasıyla `diff`): kullanıcı (kullanıcı adı, e-posta, ad, soyad, parola özeti) 16/16, kategori (üst, ad) 4/4, ders (kategori, ad, kısa ad) 3/3, bölüm (ders) 15/15, kayıt (ders, kullanıcı, `modifierid` → `EnrolledBy`, `timecreated` → `EnrolledAt`) 24/24 aynı. Ders rolleri Moodle'daki `role_assignments` dağılımıyla (student 20, teacher 1, editingteacher 3) aynı.
- **Kaynak değişmedi:** ilgili 7 Moodle tablosunun satır sayısı ve içerik özeti (md5) koşulardan önce ve sonra aynı.
- **Sınır:** veri küçük ekip örnek verisidir (üretim verisi değil). Birden çok kayıt yöntemli çift, rolsüz kayıt, `$6$` dışı parola, grup, askıda kullanıcı ve ders tamamlama bu veride yok; bu kurallar yalnız test verisiyle (yukarıdaki entegrasyon testleri) doğrulandı.

### 4.5 YZ kaydı

**Model ve sürüm:** Claude Code (Claude Sonnet 5.5 / Opus 5.5).
**Kullanılan adım(lar):** Kod üretimi (iskelet, 6 aktarım adımı, CLI), test senaryosu üretme ve koşusu, bu bölümün yazımı.
**Verilen bağlam:** §0 ekip kararları, ADV ortak sözleşmeleri §7, Sinem'in `CourseCompletionsStep` adımı, Aslı Ceren'in aktarım kodunun `crs.sections` beklentisi, AUTH/CRS `DbContext` ve modelleri, Moodle 5.3.1 şeması.
**Yapılan düzeltmeler:** İlk testte kayıt sayısı beklentisi yanlıştı (aynı ders-kullanıcı çifti tek kayıt olduğu için 3, 4 değil); test düzeltildi. Bu bölüm yazılırken `EnrolledBy` eşlemesinin koda girmediği fark edildi (§4.6). İnsan düzeltmesi: yok.
**İnsan incelemesi:** PR #121 ve #122 main'e birleşti; döngüsel kurala göre inceleme İrem'de.
**Harcanan süre:** Ayrıntılı kayıt [yz-kaydi-seray.md §6](yz-kaydi-seray.md); bu bölüm için ölçülmedi.
**Kanıt:** PR #121, PR #122, `tests/Moodle.IntegrationTests/AuthCrsMigrationTests.cs`.

### 4.6 Sınırlılıklar ve kaybolan bilgi

**Kaybolan veya değişen bilgi.** Araç bu maddeleri her koşuda raporun "Kaybolan bilgi" bölümüne yazar. Gerçek Moodle koşusunda (07.12.2026, §4.4) etkilenen satırlar Moodle'da ayrı sorguyla sayıldı ([`kaynak-kayip.sql`](../ortam/testler/wbs4-auth-crs-gercek/kaynak-kayip.sql)):

| Madde | Etkilenen (örnek veri) |
| --- | --- |
| Misafir hesabı | 1 kullanıcı |
| `$6$` dışı parola özeti | 0 |
| `manual` dışı kimlik doğrulama, askıda/`nologin`, silinmiş kullanıcı | 0 |
| Profil alanları | Dil (`lang`) 16 kullanıcının hepsinde dolu, kaybolur; telefon, adres, şehir, ülke, açıklama, resim, saat dilimi dolu kullanıcı yok |
| Manager dışı sistem rolü, desteklenmeyen ders rolü | 0 |
| Kategori ayrıntıları (açıklama, idnumber, tema, gizli) | 3 kategori (idnumber dolu: MUH, SENG, CENG) |
| Site dersi | 1 ders, 0 bölüm |
| Ders özeti | 3 ders (biçim üçünde de `topics`) |
| Bölüm etkinlik sırası (`sequence`) | 4 bölüm; özet, gizli, koşullu bölüm 0 |
| Boş ada verilen ad ("Genel") | 3 bölüm |
| Kayıt yöntemleri | 9 yöntem örneği (her derste manual, self, guest); 24 kaydın hepsi manual, birden çok yöntemli çift 0 |
| Birden çok ders rolü, rolsüz kayıt, askıda kayıt, süreli kayıt | 0 |
| Gruplar | 0 grup, 0 üye |
| `modifierid = 0` veya aktarılmamış kullanıcı | 0 (24 kaydın hepsinde `modifierid = 2`, admin) |
| Sonradan değiştirilmiş kayıt (`timemodified > timecreated`) | 0 |
| Kontenjan (`customint3`) | 0 |

Rapordaki "Kaybolan bilgi" listesi bu sayımlarla tutarlı: sayısı 0 olan maddeler (`modifierid`, `$6$` dışı) rapora yazılmadı. Not: dil alanı rapordaki "profil alanları" maddesine girer ama örnek veride tek dolu profil alanıdır.

| Konu | Moodle | Yeni sistem | Tür |
| --- | --- | --- | --- |
| Misafir hesabı | `user` id 1 (`guest`) | Aktarılmaz | Bilinçli sadeleştirme (misafir rolü kapsam dışı) |
| `$6$` dışı parola özetleri | bcrypt, md5 vb. | Parola boş, ilk girişte değişiklik zorunlu (sıfırlama gerekir) | Kayıp |
| Kimlik doğrulama yöntemi | `auth` (manual dışı, ör. ldap) | Yalnız yerel parola; `nologin` → askıda | Kayıp |
| Profil alanları | telefon, adres, dil, saat dilimi, resim vb. | Tutulmaz | Kayıp |
| Özel roller ve yetenekler | `role_capabilities`, sistem bağlamında manager dışı roller | Alınmaz; yetkiler `CapabilityRules`'tan | Bilinçli sadeleştirme |
| Ders bağlamında desteklenmeyen roller | ör. guest, özel roller | Alınmaz | Kayıp |
| Kategori ayrıntıları | açıklama, idnumber, tema, `sortorder`, görünürlük | Tutulmaz; ad 255 karaktere kısaltılır | Kayıp |
| Site dersi | `course` id 1 (kategori 0) ve bölümleri | Aktarılmaz | Bilinçli sadeleştirme |
| Ders ayrıntıları | özet, biçim, ayarlar, grup modu, dil, tema, tamamlama izleme | Tutulmaz | Kayıp |
| Bölüm ayrıntıları | özet, görünürlük, kullanılabilirlik koşulları, `sequence` | Tutulmaz; boş ada "Genel"/"Bölüm N" verilir | Kayıp / değişen |
| Kayıt yöntemleri | `enrol` örnekleri (manual, self vb.), yöntem ayarları | Tek kayıt; aynı çiftin ikinci yöntemi atlanır | Bilinçli sadeleştirme (§0, CRS-FR-06 sapması onaylı) |
| Birden çok ders rolü | aynı derste student + teacher vb. | En yetkili tek rol | Bilinçli sadeleştirme (§0) |
| Rol ataması olmayan kayıt | `role_assignments` satırı yok | Student varsayılır | Değişen |
| Gruplar | `groups_members` | Aktarılmaz | Kayıp |
| Kaydı yapan | `user_enrolments.modifierid` | `EnrolledBy`; `0` veya aktarılmamış kullanıcı → `null`; sonradan değiştirilmiş kayıtta son değiştiren (aşağıya bakın) | Değişen (ekip kararı) |

**`modifierid → EnrolledBy` farkı.** Ekip kararı (§0, ADV-BR-01) ve [ADV ortak sözleşmeleri §7](ADV-Ortak-Sozlesmeler-v3.md#7-aktarım-eşlemesi-wbs-4) `EnrolledBy`'ın `modifierid`'den (`0 → null`) doldurulmasını ister.

1. **Uygulama (düzeltildi).** PR #122'deki ilk sürüm `modifierid`'yi okumuyor ve `EnrolledBy = null` yazıyordu. PR #127 ile (main'de, `fd142c7`) `CrsEnrolmentsStep` `modifierid`'yi `auth.users` eşlemesinden geçirir; `0` ise veya kullanıcı aktarılmamışsa (ör. guest) `null` bırakır ve sayılarını kaybolan bilgiye yazar. Eski sürümle aktarılmış satırlarda yeniden koşu boş `EnrolledBy`/`EnrolledAt`'i doldurur, dolu değeri ezmez.
2. **Anlam farkı kalır** (Sinem, §1.6). Moodle `modifierid`'yi kayıt oluşturulurken yazar ama `update_user_enrol()` her güncellemede üzerine yazar ([`enrollib.php:2145-2147`, `2261-2262`](https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/enrollib.php#L2145)). Yeni sistemde `EnrolledBy` yalnız ilk kaydı yapanı tutar. Bu yüzden sonradan güncellenmiş Moodle kayıtlarında aktarılan değer ilk kaydı yapanı değil son değiştireni gösterebilir. Moodle satırında ilk kaydı yapanı ayrıca tutan alan yok. Araç `timemodified > timecreated` olan kayıtları sayar ve bu uyarıyla rapora yazar. `timecreated → EnrolledAt` eşlemesinde bu sorun yok.

**Testler (06.12.2026, bulut, PostgreSQL 17 Testcontainers):** `AuthCrsMigrationTests` ilk koşuda `modifierid` → `EnrolledBy` (`0 → null`), `timecreated` → `EnrolledAt` ve iki kaybolan bilgi maddesini doğrular; yeni test `EnrolledBy_bos_olan_eski_aktarim_kaydi_yeniden_kosuda_doldurulur_dolu_deger_ezilmez`. Aktarım entegrasyon testleri 4/4, aktarım birim testleri 10/10 başarılı.

**Diğer sınırlılıklar**

- Gerçek Moodle koşusu ekip örnek verisiyle yapıldı (§4.4); üretim büyüklüğünde veriyle koşulmadı. Birden çok kayıt yöntemi, rolsüz kayıt, `$6$` dışı parola gibi durumlar bu veride olmadığından gerçek koşuda sınanmadı.
- Bağımsız doğrulama sorguları araca gömülü değil; ayrı SQL dosyalarıyla elle koşuldu (§4.4).
- [WBS-2](WBS-2-tasarim.md) ders kısa adlarında görünmeyen karakterlerin aktarımdan önce tespitini ister; `crs.courses` yalnız baştaki/sondaki boşluğu siler, görünmeyen karakter denetimi yok.
- `enrol.customint3` → `CourseCapacity` kontenjan eşlemesi bu adımlarda yok (ekip kararı değil, Sinem'in önerisi; ADV sözleşmeleri U-9).
- Yalnız `$6$` biçimi tanınıyor; İrem'in notuna göre (§3.6) gerçek aktarımda tüm özetlerin biçimi kontrol edilmeli. Araç `$6$` dışı sayısını kaybolan bilgiye yazar.
- `crs.enrolments` yeniden koşuda `EnrolledAt`'i karşılaştırmıyor ve güncellemiyor; Moodle'da `timecreated` değişmediği için pratik etkisi beklenmez (tahmin).
- Regresyon paketi CI'da koşuyor (§4.1); Playwright senaryoları örnek veriye bağlıdır, aktarılmış veriyle uçtan uca koşu yapılmadı.

## 5. Veri aktarımı 2 (Aslı Ceren)

**08.12.2026 nihai izole kaynak kabulü:** Onaylı D03/D09/D13 kayıpsız arşivleme uygulandı; gerçek özgün Moodle soğuk kopyasında dry/ilk/tekrar/backfill-tekrar ve iki gerçek süreç kesintisi/devam doğrulandı. Canlı hedefte 58 ürün satırı, özel arşivde 4 new teslim ve 9 dosya/dizin metadata satırı vardır. Bu özgün veri kümesi için **aktarım+arşiv kabulü sağlandı**; kurum üretim ortamına kesme-geçiş/dağıtım veya arşivlenen davranışların yeni özellik olarak çalışması iddia edilmez. Teslim [#105](https://github.com/fzzehra/moodle-modernization/pull/105), uygulama kaynak commit’i `dd2f380e3aae37f7212b9380ae76913c9d8399c4`; [kaynak/ikili hashleri ve protokol][w4-archive-report]. CI ve birleştirme ayrıca PR üzerinden izlenir.

### 5.1 Kapsam ve gereksinimler

ASG-FR-01/02, ASG-BR-01/02; GRD-FR-01–04/GRD-BR-01; FILE-BR-01/02/03/06 ve §0 dosya özet/kimlik kararları kapsamında ödev, teslim, kural, ödev puanı, kategori/kalem/öğrenci notu, dosya metadata/içeriği taşınır. K/D/Y ve öncelikler [WBS-1](WBS-1-analiz.md) tanımlarından değiştirilmeden alınır. Seray gerçek AUTH/CRS ve IDaltyapısı, Sinem’in #149 ile main’e giren `IAssignmentQuery.ListAsync` ve GRD backfill’i kullanılır; başkasının davranışı yeniden yazılmaz.

[40 eşleme][w4-map], [13 özgün karar][w4-decisions] ve [19 özgün fixture][w4-fixtures] korunur. Arşiv politikası, 07.12.2026’da kullanıcının ilettiği Zehra/Sinem ekip içi yazılı mesajlarıyla onaylanmıştır; GitHub review/onay bağlantısı uydurulmaz. Önceki 06–07.12 belgelerindeki “arşivleme uygulanmadı/karar bekleniyor” ifadeleri tarihseldir; bu bölüm yeni uygulama/kanıtı esas alır.

### 5.2 Tasarım

`asg.grd_file`, ortak `IMigrationStep`/`MigrationContext`/`MigrationRunner`/`NpgsqlIdMap` kullanır; bağımlılıklar auth.users/auth.roles/crs.courses/crs.sections/crs.enrolments, kategoriler transitiftir. Sayısal IDler ve FK/aidiyet korunur; Submissionssequence arşivlenennew IDleri de kapsayacak şekilde ayrılır. Gönderim zamanı benzersiz gerçek assessable_submitted olayıyla belirlenir; timemodified/now’dan uydurulmaz. Null/0, decimalhassasiyet, raw/final puanlar ve kaynak min/max korunur; clamp/yuvarlama/yeniden hesaplama yapılmaz.

Kaynak read-only/repeatable-read, hedef offline/seed kapalıdır. Kendi ürün satırları tek transaction, öncül AUTH/CRS adımları ayrı commit’lerdir. FILE içerik özeti danışma kilidi ve `migration_asg_batches` snapshot/contentmanifest/staging/committed günlüğü kesinti kurtarmasında kullanılır. DB commit’inden sonra belirsiz sahiplikte içerik silinmez. Onaylı özel arşiv bu iç günlükten ayrıdır.

Arşiv dizini `--approved-archive-directory` ile açıkça verilir, kaynak filedir/hedef store’dan ayrıdır. Format `ceren-asg-archive-v1`: UTF-8 JSON `source.json`, `d03.json`, `d09.json`, `d13.json`,`blobs/<SHA256>`, manifest ve son yazılan tamamlanma makbuzu. Kaynak metadata/durumlar özgün değerleriyle saklanır; D13 fiziksel içerik MoodleSHA1+boyut ve hedef SHA256 ile tekrar okunup doğrulanır, gerçek ClamAV taranır. Farklı mevcut arşiv üstüne yazılmaz; manifest/token tek başına yeterli olmayıp payloadlar yeniden denetlenir.

Ana arşiv konumu:`coverage/wbs4-approved-archive-accepted-private/archive/1c5d10f3def77f498590208703ef32d7bb7feeb7eb11a41bd9a6a73bd85140b4`.11 dosya/171.614 byte; 9 manifest payloadı=4 JSON+5 benzersiz blob, ayrıca manifest ve tamamlanma makbuzu. Linux offline operatör(uid 1000), dizin 0700/dosya 0600; uygulamadan erişim ucu yoktur. İçerik/kişisel metadata/.env/DB/oturum/log/TRX Git dışında tutulur; yalnız sayı/özet/protokol yayımlanır. İki bağımsız kurtarma arşivi de [özel bütünlük makbuzunda][w4-private-integrity] kayıtlıdır; önceki hedefler ve yedekler korunmuştur.

### 5.3 Uygulama

| Bileşen | Görevi |
| --- | --- |
| [AsgMigrationSource][w4-source] |Salt okunur kaynak/context/olay verisi; dolu desteklenmeyen feedback/commentpayload’ı sessiz atılmaz |
| [AsgMigrationProjection][w4-projection] |ID/FK, UTC, puan/flag/metadata korumaları; literalsafe format 1 metni birebir koruma ve kaynakla aynı not sırası; bilinmeyen/temsil edilemeyen davranışta güvenli durma |
| [AsgMigrationArchive][w4-archive-code] |OnaylıD03/D09/D13, kayıpsız JSON+dosya arşivi, özel izinler, hashmanifest/tekrar/kesinti doğrulaması |
| [AsgGrdFileMigrationStep][w4-step] |Öncül/gerçek hedef aidiyeti, atomic ürün yazımı, journal, kilit, sequence ve ID map yayımı |
| [Ortak CLI][w4-cli] |Ayrıfiledir/store/arşiv, offline/ClamAV seçimi; asg başarılı olduktan sonra `grd.item_backfill`; asg başarısızsa backfill atlanır |

Sinem’in GRD/provisioner kodu korunur.7 gerçek Moodle kaleminin 6’sı 0–100, 1’i 0–200 aralığındadır; hepsi aynen aktarıldı. Backfill 4 ödevde mevcut kalem buldu, 0 açtı; 7 kalemin ad/puan sınırı/diğer değerleri değişmedi, tekrar mükerrer üretmedi. Ayrı bütünleşik testte 5–200 kaynak kalemi değişmeden kaldı, eksik ikinci ödevin kalemi 1 kez açıldı. Onaylı archive yaklaşımı öğrenci bildirimi veya başka eksik ürün özelliğini etkinleştirmez.

### 5.4 Testler ve aktarım raporları

| Gerçek doğrulama | Sonuç / kanıt |
| --- | --- |
| Geniş aktarım/FILE/GRD/provisioner/ASG transactionregresyonu |159 entegrasyon+20 birim geçti, 0 fail/skip; son küçük koruma/decimaldüzeltmesinden önceki ayrı kaynak hashleriyle [kayıt][w4-tests] |
| Son kaynakta hedefli arşiv/CLI/GRD/süreç kesintisi ve decimal 0 penalty |13 entegrasyon+20 birim geçti, 0 fail/skip; 20 birim=8 runner+12 GRDbackfill. Kohortlar örtüşür, toplanmaz |
|19 özgün fixture |Defaultstrict yolda 10 destekli/9 beklenen güvenli engel korunur; beklentiler onaysız değiştirilmedi. Onaylı arşiv ek vakalarla ayrıca denenir |
| Gerçek dry/ilk/tekrar/backfill-tekrar |Dördü exit 0; ilk 58 ürün satırı, tekrarlarda 0 insert/0 update; ilişki/ID/sayı/metin/durum/gerçek olay zamanı/raw-final/hash doğrulandı; [tam rapor][w4-live] |
| Gerçek süreç öldürme ve devam |Ayrı iki yeni hedefte after-archive-blobs / after-commit-before-map exit 137; ilkinde ürün 0, ikincide 58 ürün satırı ama kendiIDmap 0. Devam+tekrar aynı hedef satırhashleri/arşiv manifesti; [kesinti kanıtı][w4-kills] |
| Kaynak ve arşiv bütünlüğü |499 kaynak tablo eski 06.12 hashleriyle ve yeni önce/sonra aynı; 6 arşivdosyasındaSHA1/SHA256/size, metadata ve 3 ayrıarşivde 11 dosya/171.614 byte/izinler doğrulandı |
| Başarısız ilk denemeler |Devre dışıassignsubmission.comments ve numeric(10, 5)sıfır penaltyint 64 okuması; 0 ürün yazımıyla [ilk][w4-attempt1]/[ikinci][w4-attempt2] kayıtları korunur. Eksik davranış sessiz etkinleştirilmedi, decimal 0 doğrudan decimal olarak doğrulandı |

Gerçek kaynak sayıları:

| Kayıt | Kaynak | Canlı hedef | Onaylı özel arşiv |
| --- | --- | --- | --- |
| Ödev |4|4|D09 bildirim ayarı 4 ödevde ayrıca korunur|
| Teslim |14|10|4 özgün new|
| Teslim kuralı |5|5|—|
| Ödev notu |5|5|—|
| Not kategorisi |3|3|D09 ek metadata 3 kayıtta ayrıca korunur|
| Not kalemi |7|7|D09 ek metadata 7 kayıtta; kaynak puan sınırları canlıda da korunur|
| Öğrenci notu |24|24|D09 ek metadata 24 kayıtta; raw/final puanlar canlıda da korunur|
| Dosya/dizin metadata |9|0|6 fiziksel dosya+3 dizin metadata; 5 benzersiz içerik|

**71 kaynak satırı=58 ürün+4 new+9 dosya/dizin satırı.** D09’un 199 metadata/config kaydı örtüşen bir koruma kümesidir; 4 bildirim ayarı buna dahildir, grandtotal’a ayrıca eklenmez. AUTH/CRS62 korunmuşIDeşleme/2 sistemrolü ve lost-info raporları ayrı görünür kalır; başka sahibin §4 kanıtları değiştirilmez. Kaynak ASG submission_files 0 olduğu için canlı file_entry/blob 0 doğru sonuçtur; 6 farklı alan dosya teslim diye yeniden etiketlenmedi. Sentetik FILE aktarım/AV/EICAR testleri bu gerçek 0’ın yerine geçirilmez.

### 5.5 YZ kaydı

**Model ve sürüm:** Codex, GPT-6 tabanlı; kesin alt sürüm görünür değil.

**Adımlar/bağlam:** WBS-1/2, 40 eşleme/13 karar/19 fixture, ortak runner/AUTH/CRS/FILE, kullanıcının ilettiği Zehra/Sinem yazılı onayı, #149 GRD/IAssignmentQuery, önceki gerçek kaynak ve test kanıtları.

**Yapılan iş:** Onaylı arşiv+CLI/backfill entegrasyonu, kayıpsız metadata/içerik/puan sınırı koruması, gerçek snapshot’ta import/tekrar/iki process-kill/regresyon ve bu nihai rapor. Ekipkodları yeni main’den korundu; arşiv kişisel içerikleri Git’e konmadı.

**Düzeltmeler:** Kapalıcomments/wordlimit ayarının açık allowlist’i; gerçek numeric(10, 5)0 penalty için integer yerine decimal okuma; gizli/koşullu etkinlik ve desteklenmeyen gradingpolitikalarında güvenli durma. İlk iki gerçek başarısız deneme korundu. ÖncekiPG53300/CS0103/Sonar takip kayıtları tarihsel kalır; üretim pooling/kalite eşiği değişmedi.

**Harcanan süre:** İnsan: **Ölçülmedi**; aktif YZ:**Ölçülmedi**. Araç/test/CI sürelerinden süre türetilmedi, K17/COCOMO değiştirilmedi.

**İnsan incelemesi/karar:** Yazılı ekip kararı kullanıcı tarafından iletilmiştir; GitHub review uydurulmaz. Kullanıcı CI sonrası normal merge yetkisi verdi; teknik kabul gerçek kanıtla, merge CI ile izlenir.

**Kanıt:** [Kohort/kaynak özetleri][w4-tests], [gerçek rapor][w4-live], [kesinti][w4-kills], [ayrıntılıprotokol][w4-archive-report], [kendiYZkaydı](asg-wbs3/YZ-KAYDI.md).

### 5.6 Sınırlılıklar ve kaybolan bilgi

D09 arşivindeki dört eski bildirim ayarı, sonradan eklenen [ASG olay akışından](donusum/ASG.md) ayrıdır. Arşivden bildirim gönderilmedi. Yeni ödev oluştururken Notify students varsayılan olarak kapalıdır.

**Madde bazında bilgi durumu (08.12.2026).** Aşağıdaki sayılar #105’in [gerçek aktarım makbuzundan][w4-live], [arşiv bütünlük makbuzundan][w4-private-integrity] ve aynı onaylı arşivin `d03.json`, `d09.json`, `d13.json` kayıtlarından okunmuştur. Yeni aktarım veya işlevsel test çalıştırılmamıştır. “Canlı modelde/işlevde karşılık yok” ile “veri kayboldu” farklı durumlardır: kaynak değer özel arşivde korunuyorsa veri kaybı sayılmaz.

| Madde / bilgi | Doğrulanmış sayı | Canlı hedef / arşivde korunan bilgi | Davranışsal karşılık ve kabul sınırı | Arşivlenmeden kaybolan veri |
| --- | --- | --- | --- | --- |
| Aktarılan çekirdek kayıtlar | **58 satır:** 4 ödev, 10 içerikli teslim, 5 kural, 5 ödev notu, 3 kategori, 7 kalem, 24 öğrenci notu | Canlı hedefte aynı ID/ilişki ve doğrulanan değerlerle mevcut; kaynak sayıları §5.4’te | Aktarım, arşivde tutulan ek işlevleri yeni sistemde etkinleştirmez | **0 satır** (doğrulanan §5 kapsamı) |
| D03 — boş `new` teslimler | **4 kayıt**; kaynak teslim 14 = canlı 10 + arşiv 4 | Özgün `new` durumu ve tam kaynak alanları `d03.json` içinde; sahte içerik/draft yok | Canlı modelde içeriksiz `new` teslim karşılığı yok; kayıt canlı teslim yapılmadı | **0 kayıt**; dördü arşivde |
| D09 — öğrenci bildirim ayarı (`assign`) | **4 ödev ayarı**, dördünde kaynak değer 1 | Tüm kaynak ödev kaydı/ayar değeri `d09.json` içinde; ödevin kendisi canlıda | Öğrenci bildirimi gönderme davranışı uygulanmadı; ayar verisi kaybolmadı | **0 ayar** |
| D09 — modül metadata’sı (`modules`) | **23 kayıt** | `cron`, `search`, `visible`, `lastcron` ve kaynak kaydı arşivde | Bu 23 kayıt, 23 modülün bütün işlevlerinin taşındığı anlamına gelmez | **0 metadata kaydı** |
| D09 — bölüm ek metadata’sı (`course_sections`) | **15 kayıt** | Kaynak ad/özet/biçim/görünürlük/sıra/zaman bilgileri arşivde; canlı bölüm öncülleri §4 kapsamındadır | Arşiv sayısı bölüm aktarımının başarısız olduğu veya her alanın canlıda eksik olduğu anlamına gelmez | **0 metadata kaydı** |
| D09 — ders-etkinlik ek ayarları (`course_modules`) | **5 kayıt** | Kaynak etkinlik/bölüm ilişkisi ve ek ayarları arşivde; 4 ödevin aidiyeti canlıda ayrıca doğrulandı | Kaynak completion/görünüm/indirme vb. ayarlarının birebir çalışması iddia edilmez | **0 metadata kaydı** |
| D09 — bağlam metadata’sı (`context`) | **81 kayıt** | Kaynak `path`, `depth`, `locked` ve bağlam satırı arşivde; kaynak aidiyet kontrolleri yapılmıştır | Tüm Moodle bağlam/yetki modelinin yeniden kurulduğu iddia edilmez; 81 bir hata veya yetki testi sayısı değildir | **0 metadata kaydı** |
| D09 — eklenti yapılandırması (`assign_plugin_config`) | **28 kayıt:** 8 wordlimit/wordlimitenabled, 4 submission-comments, 16 feedback yapılandırması | Yedi yapılandırma türünün her birinden 4 kaynak satır; bu 28 satırın değerleri 0, özgün değerler arşivde | Wordlimit/comments/feedback işlevi geliştirildi sayılmaz. Bu 28 satır, 28 etkin davranış kaybı değildir | **0 yapılandırma kaydı** |
| D09 — kategori ek metadata’sı (`grade_categories`) | **3 kayıt** | Kaynak yol/derinlik/zaman ve aggregation/visibility ek ayarları arşivde; 3 kategori canlıda | Bütün kaynak aggregation seçeneklerinin davranışsal eşdeğerliği iddia edilmez | **0 metadata kaydı** |
| D09 — kalem ek metadata’sı (`grade_items`) | **7 kayıt**; bunların **4**’ünde `aggregationcoef2` sıfırdan farklı | Kaynak ağırlık/gösterim/pass/çarpan/zaman vb. ek metadata arşivde; 7 kalemin min/max sınırı canlıda aynı (6×0–100, 1×0–200) | Kaynak ağırlık/ayar davranışı aynı şekilde yeniden hesaplanmış sayılmaz; 4 ağırlık kaydı 7’nin alt kümesidir | **0 metadata kaydı** |
| D09 — öğrenci notu ek metadata’sı (`grade_grades`) | **24 kayıt** | Kaynak aggregation-status/ağırlık/raw-sınır/format/değiştiren vb. ek metadata arşivde; 24 raw/final puan canlıda korunur | Kaynak not hesaplama geçmişi ve tüm ek ayarlar canlı davranış eşdeğerliği olarak kabul edilmez | **0 metadata kaydı** |
| D09 — dosya ek metadata’sı (`files`) | **9 kayıt** | `pathnamehash` ve tam kaynak dosya satırı arşivde; aynı 9 satır D13’te de belgelenir | D13’e ayrıca eklenen 9 yeni dosya değildir; örtüşen metadata korumasıdır | **0 metadata kaydı** |
| D13 — `assignfeedback_editpdf/stamps` | **4 dosya + 1 dizin metadata satırı** | Özgün metadata ve 4 fiziksel dosyanın içeriği özel arşivde | Canlı teslim alanına çevrilmedi; editpdf/stamps özelliği eklenmedi | **0 dosya / 0 metadata satırı** |
| D13 — `mod_resource/content` | **1 dosya + 1 dizin metadata satırı** | Özgün metadata ve fiziksel içerik özel arşivde | Bu dosya canlı ASG teslimi olarak yeniden etiketlenmedi | **0 dosya / 0 metadata satırı** |
| D13 — `user/draft` | **1 dosya + 1 dizin metadata satırı** | Özgün metadata ve fiziksel içerik özel arşivde | Kaynak taslak alanı yeni sistemde canlı taslak olarak oluşturulmadı | **0 dosya / 0 metadata satırı** |

**Sayıların kapsamı ve mutabakatı:** D09 satırları **4+23+15+5+81+28+3+7+24+ 9 = 199 metadata/config kaydıdır**; alan sayısı değildir. Bildirim 4 ve sıfırdan farklı ağırlık 4 ilgili üst kümelerin içindedir. D13 **6 fiziksel dosya + 3 dizin metadata = 9 kaynak dosya satırıdır**; aynı 9 satır D09 `files` sayımında da bulunur ve tekrar toplanmaz. Altı dosyanın metadata’sı ayrı ayrı korunmuş, aynı içerik paylaşımı nedeniyle **5 benzersiz blob** saklanmıştır; bu tekilleştirme dosya kaybı değildir. Her fiziksel dosyada Moodle SHA-1, SHA-256 ve boyut eşleşmesi doğrulanmıştır.

**Gerçek veri kaybı:** Doğrulanan **§5’in 71 çekirdek kaynak satırı, 199 ek metadata/config kaydı ve 6 fiziksel dosyası içinde arşivlenmeden kaybolduğu tespit edilen kayıt/dosya sayısı 0’dır**. 71 = 58 canlı + 4 arşivlenmiş new + 9 arşivlenmiş dosya/dizin satırı; 199 örtüşen metadata kümesi bu toplama eklenmez. Bu sonuç, tüm 499 Moodle tablosunun yeni sisteme taşındığı veya AUTH/CRS’nin §4.6’da raporladığı profil/parola/rol vb. kayıpların 0 olduğu anlamına gelmez. §4’ün sahibi ve gerçek kayıp tablosu değiştirilmemiştir. Arşivlenen bilgi veri kaybı; davranışsal karşılık eksikliği de kayıt/dosya kaybı olarak etiketlenmemiştir.

Bu durum Zehra’nın konum/biçim/sayı/D13 SHA1 ve raporlama koşullarını ve Sinem’in veri kaybı olmadan arşivleme onayını uygular. ASG/FILE dönüşüm kayıtlarında da “yeni sistemde karşılığı olmayan veri arşivlendi” ile aktif davranış desteği ayrılmıştır.

Bilinmeyen alanlar, dolu desteklenmeyen feedbackpayload’ı, etkin yorum eklentisi, gizli/koşullu etkinlik, temsil edilemeyen kategori/puan dönüşümü, gerçek rich text/gömülü dosya/grup/çoklu deneme/ölçek vb. genel olarak desteklenmiş değildir; güvenli engel korunur. Arşivlemeye konu kaynak değerler silinmedi/kısaltılmadı/yeniden hesaplanmadı. İç kurtarma journal’ı onaylı özel arşivin yerine kullanılmadı.

**Kabulün sınırı:** Bu özgün izole Moodle snapshot’ının onaylı arşivle birlikte aktarımı ve kesinti/tekrar kabulü sağlandı. Kurum üretim cutover/dağıtımı bu görev değildir; arşivlenen davranışlar ürün özelliğine dönüşmedi. Önceki başarısız kaynak/test kayıtları ve özel DB/filedir/hedef/arşiv kopyaları korunur. #142 T-FILE-02/12 Zehra’nın kullanıcı tarafından iletilen yazılı kesin kabulüyle bilinçli tasarım farkıdır. K17 Ölçülmedi kayıtları kabul edildi. K8 tarayıcı 50 VU ölçülemedi/donanım sınırlılığı olarak kapatıldı; geçerli 5 VU sonuçları ve K10 DB RAM başarısızlığı korunur.

[w4-archive-report]: ../ortam/testler/asg-grd/aktarim-gercek/APPROVED-ARCHIVE.md
[w4-map]: ../ortam/testler/asg-grd/aktarim-gercek/mapping-bridge.json
[w4-decisions]: ../ortam/testler/asg-grd/aktarim-hazirlik/decisions-and-contracts.md
[w4-fixtures]: ../ortam/testler/asg-grd/aktarim-hazirlik/fixtures.json
[w4-private-integrity]: ../ortam/testler/asg-grd/aktarim-gercek/evidence/approved-archive-private-integrity.json
[w4-source]: ../src/Moodle.Infrastructure/Migration/Asg/AsgMigrationSource.cs
[w4-projection]: ../src/Moodle.Infrastructure/Migration/Asg/AsgMigrationProjection.cs
[w4-archive-code]: ../src/Moodle.Infrastructure/Migration/Asg/AsgMigrationArchive.cs
[w4-step]: ../src/Moodle.Infrastructure/Migration/Asg/AsgGrdFileMigrationStep.cs
[w4-cli]: ../src/Moodle.Migration/Program.cs
[w4-tests]: ../ortam/testler/asg-grd/aktarim-gercek/evidence/approved-archive-test-results.json
[w4-live]: ../ortam/testler/asg-grd/aktarim-gercek/evidence/approved-archive-live-final.json
[w4-kills]: ../ortam/testler/asg-grd/aktarim-gercek/evidence/approved-archive-live-interruptions.json
[w4-attempt1]: ../ortam/testler/asg-grd/aktarim-gercek/evidence/approved-archive-live-attempt1.json
[w4-attempt2]: ../ortam/testler/asg-grd/aktarim-gercek/evidence/approved-archive-live-attempt2.json

## 6. Dosya geri alma (Seray)

`POST /files/{id}/restore` (Y/C), çöp kutusu listeleme ucu, aynı adda dosya varsa `409`, `OrphanedAt` temizliği, kota kontrolü ve testler. Veri aktarımı 1'den sonra yapılır.

### 6.1 Kapsam ve gereksinimler

Silinen dosya (FILE-FR-05) `DeletedAt` ile çöpe taşınır; bu bölüm çöpteki kaydı bekleme süresi (`file_setting.TrashRetentionHours`, varsayılan 24 saat) dolmadan geri almayı ekler. Moodle'da kullanıcıya açık bir karşılığı yoktur (**Y** sınıfı, öncelik **C**, WBS-2 §3.6.6; WBS-1 K-07). Gereksinimler:

| No | Gereksinim | Kabul |
| --- | --- | --- |
| R1 | Alanın çöpü listelenir: ad, yol, boyut, silinme anı, kalıcı silinme anı (`purgeAt`) | Yalnızca süresi dolmamış kayıtlar, en son silinen önce |
| R2 | `POST /files/{id}/restore` kaydı aynı alan ve yola geri getirir | `200` meta veri; dosya listede ve indirilebilir |
| R3 | Aynı adda etkin dosya varsa geri yükleme reddedilir | `409 file_name_conflict`; listede `nameTaken` ve önerilen ad (`suggestedName`) |
| R4 | İstekte yeni ad verilebilir (aynı uzantı) | Uzantı değişirse veya ad geçersizse `400 invalid_name` |
| R5 | Süresi dolmuş ama temizlik henüz silmemiş kayıt | `410 restore_expired` (WBS-2 §3.6.4) |
| R6 | Yetkisiz kullanıcı, olmayan veya etkin kayıt | `404` (varlık sızdırılmaz, FILE-BR-11) |
| R7 | Özel dosya geri gelince kotaya sayılır | Kota aşılırsa `422 quota_exceeded` (FILE-FR-09, BR-10) |
| R8 | İçerik yeniden kullanımda sayılır | `file_blob.OrphanedAt` temizlenir (FILE-BR-03, BUG-04) |
| R9 | Taslaktan silinen dosya geri alınmaz | Taslak alanının çöp ucu ve geri yüklemesi `404` |

### 6.2 Tasarım

| Uç | İstek | Yanıt |
| --- | --- | --- |
| `GET /api/v1/file-areas/{contextId}/{component}/{area}/{itemId}/trash` | — | `200 { "files": [ { fileId, name, path, sizeBytes, mimeType, deletedAt, purgeAt, nameTaken, suggestedName } ] }`; `401`, `404` |
| `POST /api/v1/files/{fileId}/restore` | İsteğe bağlı `{ "name": "yeni ad.txt" }` | `200` meta veri; `400`, `401`, `404`, `409`, `410`, `422` |

- **Yetki:** iki uç da bileşen politikasının `CanWriteAsync`'ini kullanır (silme ile aynı). Özel dosyada sahibi, ders dosyasında düzenleyen öğretmen ve yönetici. Kayıtsız bileşen reddedilir.
- **Ayrı arayüz:** `IFileService`'e eklenmedi; `IFileTrashService` ayrı. Böylece `FakeFileService` ve testlerdeki taslak sahteleri değişmedi, İrem'in `FileService`'ine dokunulmadı.
- **Eşzamanlılık:** kayıt satırı `FOR UPDATE` ile kilitlenir. Temizliğin çöp silmesi (`PurgeExpiredTrash`) ve ikinci bir geri yükleme bu işlemi bekler, sonra koşulu yeniden değerlendirir (ikinci istek `404` alır). İçerik için yükleme/silme/temizlikle aynı `pg_advisory_xact_lock` anahtarı alınır, `file_blob` satırı kilitlenip `OrphanedAt = null` yapılır. Aynı anda aynı ada yükleme olursa etkin kayıtların benzersiz dizini (`DeletedAt IS NULL`) `409`'a çevrilir.
- **Süre sınırı:** temizlikle aynı kural (`FileRetentionRules.IsTrashExpired`): silinme anı + bekleme süresi anında dolmuş sayılır.

### 6.3 Uygulama

| Katman | Dosyalar |
| --- | --- |
| Application | `Files/IFileTrashService.cs` (arayüz, `TrashedFile`), `Files/FileTrashRules.cs` (saf kurallar: taslak çöpü yok, süre, ad, hata kodları) |
| Infrastructure | `Files/FileTrashService.cs`, `DependencyInjection.cs` (kayıt) |
| Api | `Files/FileTrashEndpoints.cs`, `Program.cs` (`MapFileTrashEndpoints`) |
| Web (08.12.2026) | `Files/FileTrash.razor` (çöp listesi, geri al, ad çakışmasında yeni ad), `Pages/CourseFileTrash.razor` (`/courses/{id}/files/trash`), `Pages/CourseFiles.razor` (çöp kutusu bağlantısı), `Files/FileApiClient.cs` (`TrashAsync`, `RestoreAsync`, 409/410/400 Türkçe mesajları), `wwwroot/file-api.js` (iki uç izin listesine eklendi) |

Veritabanı değişikliği yok (mevcut `DeletedAt`, `OrphanedAt` ve `DeletedAt IS NULL` süzgeçli benzersiz dizin yeterli).

### 6.4 Testler

| Test | Tür | Kapsam |
| --- | --- | --- |
| `FileTrashRulesTests` | Birim (13) | R4, R5 sınırı, R9, hata kodları |
| `FileTrashEndpointTests` | Entegrasyon, PostgreSQL (7) | R1–R3, R5–R8, R9; eşzamanlı iki geri yüklemeden yalnız biri `200` |
| `FileTrashBlazorTests` | bUnit (17) | Liste ve süreler, boş çöp, eski adla geri alma, önerilen adla yeni adla geri alma, 409/410/422, yetkisiz 404 (düğmeler gizlenir), başkası geri aldıysa 404, yükleme hataları, sayfa ve bağlantı, hata mesajları |
| `FileBlazorHostingTests` | Entegrasyon (gerçek host) | `/courses/1/files/trash` mevcut kabukla açılır; anonim çöp listesi ve geri alma `401` |
| `tests/web/file-api.test.mjs` | JS | Çöp listesi (`GET`) ve geri alma (`POST`) izinli; başka yöntemler reddedilir; restore/delete `X-CSRF-TOKEN` gönderir |
| `FileCsrfProtectionTests` | Birim (4) | Restore ve delete: jetonsuz istek işleyiciye ulaşmadan `400 invalid_csrf`, geçerli jetonla ulaşır (PR #192) |
| `asg-file.spec.mjs` çöp kutusu senaryosu | Playwright (CI `e2e`) | Öğretmen siler, öğrenci geri alamaz, öğretmen çöp sayfasından geri alır, dosya listede görünür |

Koşu (06.12.2026, `565aa5a` tabanı + bu değişiklik, bulut): birim 657/657; entegrasyon FILE + hata gövdesi + duman filtresi 130 başarılı, 1 atlanan (ClamAV, `CLAMAV_TEST_HOST` yok). Tam entegrasyon paketi bu oturumda koşulmadı.

Arayüz koşusu (08.12.2026, `e5270aa` tabanı + arayüz değişikliği, bulut): birim 790/790, `FileBlazorHostingTests` 5/5, JS `file-api.test.mjs` 36/36. Playwright çöp kutusu senaryosu (`tests/e2e/specs/asg-file.spec.mjs`, "FILE çöp kutusu: öğretmen sildiği dosyayı geri alır, öğrenci geri alamaz") aynı PR'da eklendi; yerelde koşulamadı, main CI'ının `e2e` işinde başarılı (10.12.2026 kontrolü, §4.1).

### 6.5 YZ kaydı

Model ve sürüm: Claude Opus 5.5 (Claude Code, bulut oturumu). Kullanılan adımlar: mevcut FILE kodu ve WBS-2 §3.6.4 tasarımının incelenmesi, kod üretimi, test yazımı ve koşusu, belge güncelleme. Düzeltmeler: ilk taslakta süresi dolmuş kayıt `404` dönüyordu; WBS-2'deki `410 restore_expired` ile uyumlu hale getirildi. Testler ilk koşuda geçti. API PR #126, arayüz PR #166 ile main'e birleşti. Ayrıntı: [yz-kaydi-seray.md §8](yz-kaydi-seray.md). Arayüz (08.12.2026): [yz-kaydi-seray.md §13](yz-kaydi-seray.md). CSRF testleri (10.12.2026): [yz-kaydi-seray.md §15](yz-kaydi-seray.md).

### 6.6 Sınırlılıklar

- Arayüz yalnızca ders dosyaları için var (`/courses/{id}/files/trash`); ödev ve kullanıcı alanlarının çöp sayfası yok (`FileTrash` bileşeni alan parametresiyle yeniden kullanılabilir). Playwright senaryosu yalnız ders dosyaları için var.
- ~~`DELETE /files/{id}` gibi `POST /files/{id}/restore` de `CookieWriteProtection` (antiforgery) süzgecinde değil; yalnızca taslak uçları süzgeçli.~~ **Düzeltildi (08.12.2026, İrem).** Bu bir tasarım kararı değil, eksik kalan bir uygulamaydı: `FileEndpoints.cs` (commit, delete), `FileTrashEndpoints.cs` (restore) ve `FileAdminEndpoints.cs` (ayarlar, bakım) grupları `CookieWriteProtection`'ı almıyordu; ASG/CRS/ADV'nin tamamı zaten alıyordu. Üçü de artık alıyor (`DraftEndpoints.cs` ile aynı desen). `file-api.js`'deki belirteç ekleme mantığı yalnızca `file-drafts` yoluna özeldi; artık `adv-api.js` ile aynı şekilde her GET-olmayan istekte çalışıyor (aksi halde sunucu artık tüm bu uçlarda `400 invalid_csrf` döneceğinden tarayıcıdaki gerçek commit/delete/restore/admin çağrıları kırılırdı). `SameSite=Lax` (`DependencyInjection.cs`) zaten POST/DELETE'te çerezi cross-site göndermeyerek ek bir koruma katmanıdır; antiforgery süzgeci bunun üstüne, uygulamanın geri kalanıyla tutarlı bir ikinci katmandır.
- Ders dosyaları (`component=course`) için ayrı entegrasyon testi yazılmadı; yetki aynı `CourseFilePolicy.CanWriteAsync` üzerinden gider. Ders silinince kayıtlar `FileCourseDeletedExtension` ile kaldırıldığından geri yüklenemez.
- Klasör kaydı (`"."`) geri yüklenir ama klasörün içindekiler tek tek geri yüklenmelidir; toplu geri yükleme yok.
- Geliştirme sahteleri açıkken (`FakeFileService`) çöp uçları yine gerçek veritabanını okur; sahte serviste çöp kavramı yok.

## 7. GRD-FR-04: Kilitli ve elle değiştirilmiş notların ayırt edilmesi (Sinem)

Kabul ölçütleri [WBS-1 §4.5.9](WBS-1-analiz.md) bölümündedir. T-GRD-06 karşılaştırması: [WBS-5 GRD](wbs5-grd-karsilastirma.md).

### 7.1 Kapsam ve kabul

GRD-FR-04, yetkili öğretmenin not defterindeki kilitli ve elle değiştirilmiş puanları renk algısına bağlı kalmadan ayırt edebilmesini ve durumları ekran okuyucuyla anlayabilmesini kapsar. Öğrencinin öğretmen not defterine erişimi engellenir. Gereksinim, WBS-1 §3.4 Tema 6'daki öğretmen anketiyle (2/2) desteklenir ve §4.5.9'da mevcut işlevin korunması (**K**) olarak sınıflandırılır.

**Mevcut uygulama.** WBS-3 [PR #23](https://github.com/fzzehra/moodle-modernization/pull/23) ile `GrdService.GetGradebookAsync` iki durumu ayrı API bayrakları olarak sağlar. `Gradebook.razor` ve `GrdFlags.razor` kilit ve kalem simgelerini açıklamalarıyla birlikte gösterir. Sinem, [PR #63](https://github.com/fzzehra/moodle-modernization/pull/63) (`0fdd4dd`) ile kabul ölçütlerini ve izlenebilirliği düzenledi. `GRD_FR_03_gradebook_shows_learners_items_flags_and_editor_links` bileşen testine aynı hücrede iki göstergeyi ve ekran okuyucu metinlerini, yalnız elle değiştirilmiş hücrede ise kilit simgesinin yokluğunu doğrulayan kontroller ekledi. Sinem'in bu PR'daki değişiklikleri test ve belge dosyalarıyla sınırlıydı.

| Doğrulama | Sonuç ve kanıt |
| --- | --- |
| Bileşen ve API | 03.12.2026 tarihli `GrdBlazorTests` koşusu 35/35 başarılı. Bileşen testi simgeleri ve metinleri, `GrdReportEndpointTests` API bayraklarını ve yetki sınırlarını kapsar. [İzlenebilirlik kaydı](izlenebilirlik.md) · [Bileşen testi](../tests/Moodle.UnitTests/GrdBlazorTests.cs) · [API testleri](../tests/Moodle.IntegrationTests/GrdReportEndpointTests.cs) |
| T-GRD-06, eski Moodle | 03.12.2026'da izole kopyada otomatik headless Chrome kontrolü, DOM, erişilebilirlik ağacı, ekran görüntüsü ve gri tonlama üzerinden normal, yalnız kilitli, yalnız elle değiştirilmiş ve birleşik durumları doğruladı. Öğrenci erişimi reddedildi (HTTP 404). Birleşik hücrenin erişilebilir adı “Overridden” olarak kaldı, kilit bilgisi alt görselin adında yer aldı. [PR #71](https://github.com/fzzehra/moodle-modernization/pull/71) · [Tarayıcı kaydı](../ortam/testler/legacy-comparison/evidence/t-grd-06-moodle.json) · [Gri tonlama kanıtı](../ortam/testler/legacy-comparison/evidence/t-grd-06-moodle-ogretmen-gri.png) |
| T-GRD-06, yeni sistem | Sinem'in 03.12.2026 tarihli manuel Chrome kontrolü dört durumu, renk dışı ayrımı, birleşik hücrenin erişilebilir adında iki açıklamanın bulunmasını ve öğrenci erişiminin reddini doğruladı. Manuel kontrolün sonucu WBS-5'te kayıtlıdır. Yeni sistem ekran görüntüleri depoya eklenmemiştir. [WBS-5 tarayıcı kaydı](wbs5-grd-karsilastirma.md#t-grd-06-tarayıcı-kontrolü) |

**Kabul durumu.** T-GRD-06 eski–yeni karşılaştırması başarılıdır (WBS-5 sonucu **Aynı**). Yeni sistem birleşik hücrede iki durumu erişilebilir adında birlikte verir. T-GRD-03, GRD-FR-03 kapsamındaki ayrı not defteri kalemi senaryosudur. Puanlanmamış ödev için kalem oluşturma ve mevcut kayıtları tamamlama düzeltmesi [PR #149](https://github.com/fzzehra/moodle-modernization/pull/149) ile main'e alındı. T-GRD-03'ün nihai karşılaştırmalı kabulü Zehra tarafından yapılacaktır.

### 7.2 YZ kaydı

**Model ve araç.** Mevcut GRD uygulamasının WBS-3 kaydında Claude Code (Claude Opus 5.5, Medium) ve istem hazırlama ile çıktı incelemesi için claude.ai kayıtlıdır. Sinem'in #63 ve T-GRD-06 çalışmalarında kullanılan YZ aracı ve model sürümü mevcut kayıtlardan doğrulanamadı. Bu §7 güncellemesinde Git geçmişi, PR, test ve belge kanıtlarını incelemek ve metni hazırlamak için Codex (GPT-6 tabanlı, kesin alt sürüm görünür değil) kullanıldı. [WBS-3 §1.5](WBS-3-gelistirme.md)

**Kullanılan adımlar ve yapılan düzeltmeler.** Gereksinim ve mevcut API/arayüz davranışı eşleştirildi, birleşik durum bileşen testi genişletildi ve tarayıcı kabulü belgelendi. Tarihsel doğrulamada bUnit, Chrome Accessibility paneli ve headless Chrome kullanıldı. §7 güncellemesinde mevcut kayıtlar incelendi, işlevsel testler yeniden çalıştırılmadı.

**İnsan incelemesi ve karar.** Sinem, yeni sistemin Chrome kontrolünü manuel olarak yaptı ve sonucunu bildirdi. Eski sistemin kontrolü otomatikti. #63 için ayrı bir GitHub inceleme onayı doğrulanamadı.

**Harcanan süre.** İnsan eforu ve aktif YZ eforu **ölçülmedi**. WBS-3'teki modül geneli süre kaydı GRD-FR-04'e paylaştırılmadı.
