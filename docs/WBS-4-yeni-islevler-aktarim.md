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

**Durum (06.12.2026).** CRS `EnrolledBy`/`EnrolledAt` geliştirmesi yapıldı. K1–K7 kararlarıyla uyumlu ADV iskeleti de hazır ([ADV ortak sözleşmeleri](ADV-Ortak-Sozlesmeler-v3.md) §3, §6, §8); ayrıntı §1.7'de. İskelet şunları içerir: beş varlık, enum'lar, DTO'lar, beş arayüz, yalnızca geliştirme/test sahteleri, `AdvDbContext`, `InitialAdv` migration'ı ve K1 kilit yardımcısı. Gerçek CRS `ICourseEnrolmentCommand` ve K1 protokolü yapıldı (§1.8). ADV 1 gerçek servisleri (`IPrerequisiteQuery`, `ICapacityQuery`, `IEnrolmentRequestService`, `IAdvisorAssignmentQuery`) de yapıldı (§1.9). `course_completions` aktarım adımı ortak CLI'a bağlandı ve geçici PostgreSQL veritabanlarında örnek veriyle uçtan uca doğrulandı (§1.10). Gerçek Moodle verisiyle aktarım bekliyor. Kontenjan ve danışman onayı ayarı yönetimi servisi ve API'si yapıldı (§1.11, `adv.capacity.manage`). K2 güncellemesiyle ileri tarihli Student kayıtları da kontenjandan sayılıyor (§1.12). Henüz yapılmayanlar: öğrenci kayıt talebi API'si, ön şart yönetimi (ADV-FR-01, `adv.prerequisite.manage`), tamamlanan dersin öğretmen/yönetici tarafından işaretlenmesi ve ADV sayfaları. Bu üç iş ekip kararlarını bekliyor (§1.11).

### 1.1 Kapsam ve gereksinimler

| Kimlik | Sınıf | Öncelik | Bu bölümdeki durum |
| --- | --- | --- | --- |
| ADV-BR-01 | K | M | **Kısmen.** CRS tarafı yapıldı: kayıt satırında kaydı yapan ve kayıt zamanı tutuluyor. Otomatik onayda talep, karar zamanıyla `AutoApproved` olarak kaydedilir (§1.9). Danışman kararının bilgisi (karar veren, gerekçe) ADV 2'dedir. ADV-BR-01 karşılanmış sayılmaz. |
| ADV-FR-01 | Y | — | Başlanmadı: ön şart tanımlama servisi, API'si ve sayfası yok. |
| ADV-FR-02, 03, 06 | Y/K | — | **Kısmen.** Servisler ve PostgreSQL testleri hazır (§1.8, §1.9). API ve sayfa yok. |
| ADV-BR-02 | K | — | **Kısmen.** CRS kaydı benzersiz. Aynı derste ikinci bekleyen talep `409 adv_request_pending` ile reddediliyor, eşzamanlı gönderimde de (§1.9). |
| ADV-BR-03 | K | — | **Kısmen.** Kontenjan kontrolü K1 kilidi altında (§1.8, §1.9). Kontenjan yönetimi servisi ve API'si var (§1.11). Sayfa yok. |
| ADV-BR-04 | K | — | **Kısmen.** Talebi yalnız sahibi, atanmış danışmanı ve site yöneticisi görüyor (§1.9). `adv.request.create` kuralı ekip kararı bekliyor. `adv.capacity.manage` ayar uçlarında ders bağlamında uygulanıyor (§1.11). `adv.prerequisite.manage` uçları yok. Danışman kararı yetkisi ADV 2'dedir. |

Ekip kararı (§0, ADV-BR-01): CRS kayıt tablosuna `EnrolledBy` ve `EnrolledAt` eklenir. Aktarımda bu alanlar `user_enrolments.modifierid` ve `timecreated` ile doldurulur, eski kayıtlarda boş olabilir. Mevcut elle kayıt ucunun da bu alanları doldurması Sinem'in önerisidir (U-10) ve ekip cevabı bekliyor.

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
- **U-10 açık.** Elle kayıt ucunun da alanları doldurması ekip kararı değil, uygulanmış bir öneridir.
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

Gerçek Moodle verisiyle aktarım ve üretime geçiş bu doğrulamanın dışında kaldı.

### 1.11 Kontenjan ve danışman onayı ayarı yönetimi (06.12.2026)

**Kapsam:** Ders bazlı `MaxActiveStudents` ve `RequiresAdvisorApproval` (K5) için yönetim servisi ve API. Bu adımda yok: ön şart yönetimi, ders tamamlama yönetimi, öğrenci kayıt talebi API'si, sayfalar ve U-8.

| Katman | Dosya |
| --- | --- |
| Sözleşme | `src/Moodle.Application/Advising/ICourseAdvisingSettingsService.cs` (yeni dosya; beş ortak arayüz ve `AdvisingContracts.cs` değişmedi) |
| Servis | `src/Moodle.Infrastructure/Advising/AdvCourseAdvisingSettingsService.cs`; DI kaydı `DependencyInjection.cs` |
| API | `src/Moodle.Api/Advising/AdvEndpoints.cs` (`AdvAuthorization`, `AdvisingSettingsRequest`); `Program.cs` |

**API (geçici tasarım kararı):** WBS-2 §3.3.2 ve ADV ortak sözleşmeleri kontenjan yönetimi için yol tanımlamıyor. Aşağıdaki yollar geçici tasarım kararıdır ve ekip onayını bekler. Biçim mevcut sözleşmelere uyar: `/api/v1` öneki, `/courses/{courseId}/…` kaynak yolu, WBS-2 §3.6.4 hata gövdesi, GRD'deki gibi ilk kayıtta `version: 0` ve bilinmeyen alanda `400`.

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

## 2. ADV 2: Danışman onay akışı (Fatma Zehra)

ADV-FR-04, 05, ADV-NFR-01: danışman rolü, onay/red, karar kaydı (karar veren, zaman, gerekçe), yetkisiz kişinin karar verememesi; onayda kontenjanın `FOR UPDATE` ile yeniden kontrolü; onaylanan talebin `ICourseEnrolmentCommand` ile CRS'ye kaydı; danışmanın bekleyen talepler ve onay/red sayfası. ADV 1 iskeletine bağlıdır.

### 2.1 Kapsam ve gereksinimler

_Doldurulacak._

### 2.2 Tasarım

_Doldurulacak._

### 2.3 Uygulama

_Doldurulacak._

### 2.4 Testler

_Doldurulacak._

### 2.5 YZ kaydı

_Doldurulacak._

### 2.6 Sınırlılıklar

_Doldurulacak._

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
| ADV-FR-07 | Y | C | Reddedilen derse alternatif öneri (PLAN'ın kendi önerilen listesinden). |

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

**Durum (06.12.2026, main `565aa5a`).** Aktarım aracı (PR #121) ve AUTH/CRS adımları (PR #122) main'de. Sayı ve kaybolan bilgi raporunu araç her koşuda üretir; ancak **gerçek Moodle verisiyle koşu henüz yapılmadı**, bu yüzden aşağıda gerçek veri sayısı yoktur. `EnrolledBy ← modifierid` eşlemesi ilk sürümde eksikti, `seray/wbs4-enrolledby` dalında eklendi (§4.6). Regresyon paketi (Playwright ve JS testlerinin CI'a eklenmesi) başlanmadı.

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
| `EnrolledBy` ← `modifierid` (ekip kararı, ADV-BR-01) | Yapıldı (`seray/wbs4-enrolledby`, PR açılacak); #122'de eksikti | §4.6 |
| Tekrar çalıştırılabilirlik (ikinci koşuda ekleme/güncelleme yok, parola ezilmez) | Yapıldı, test verisiyle | §4.4 |
| Sayı karşılaştırma raporu | Kısmen: adım başına Moodle/eklenen/güncellenen/atlanan sayısı var; hedefte bağımsız sayım sorgusu yok; gerçek veriyle **ölçülmedi** | §4.4 |
| Kaybolan bilgi raporu | Kısmen: rapor bölümü ve maddeler kodda; gerçek veriyle **üretilmedi** | §4.6 |
| Regresyon paketi (Playwright, JS → CI) | Başlanmadı: `.github/workflows/ci.yml` yalnız .NET koşuyor | — |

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

**Gerçek Moodle verisiyle sayı karşılaştırma: ölçülmedi.** Araç eski Moodle'a (`moodle-docker`) karşı henüz çalıştırılmadı. Yapılınca bu bölüme `report.md` tablosu ve hedefte bağımsız sayım (ör. `SELECT count(*) FROM crs_enrolments` ↔ Moodle'da tekil ders-kullanıcı çifti sayısı) birlikte yazılmalı. Beklenen farklar: guest kullanıcı (−1), site dersi (−1) ve bölümleri, birden çok kayıt yöntemli ders-kullanıcı çiftleri.

### 4.5 YZ kaydı

**Model ve sürüm:** Claude Code (Claude Sonnet 5.5 / Opus 5.5).
**Kullanılan adım(lar):** Kod üretimi (iskelet, 6 aktarım adımı, CLI), test senaryosu üretme ve koşusu, bu bölümün yazımı.
**Verilen bağlam:** §0 ekip kararları, ADV ortak sözleşmeleri §7, Sinem'in `CourseCompletionsStep` adımı, Aslı Ceren'in aktarım kodunun `crs.sections` beklentisi, AUTH/CRS `DbContext` ve modelleri, Moodle 5.3.1 şeması.
**Yapılan düzeltmeler:** İlk testte kayıt sayısı beklentisi yanlıştı (aynı ders-kullanıcı çifti tek kayıt olduğu için 3, 4 değil); test düzeltildi. Bu bölüm yazılırken `EnrolledBy` eşlemesinin koda girmediği fark edildi (§4.6). İnsan düzeltmesi: yok.
**İnsan incelemesi:** PR #121 ve #122 main'e birleşti; döngüsel kurala göre inceleme İrem'de.
**Harcanan süre:** Ayrıntılı kayıt [yz-kaydi-seray.md §6](yz-kaydi-seray.md); bu bölüm için ölçülmedi.
**Kanıt:** PR #121, PR #122, `tests/Moodle.IntegrationTests/AuthCrsMigrationTests.cs`.

### 4.6 Sınırlılıklar ve kaybolan bilgi

**Kaybolan veya değişen bilgi.** Araç bu maddeleri her koşuda raporun "Kaybolan bilgi" bölümüne yazar. Gerçek veride kaç satırı etkilediği **ölçülmedi**.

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

1. **Uygulama (düzeltildi).** PR #122'deki ilk sürüm `modifierid`'yi okumuyor ve `EnrolledBy = null` yazıyordu. `seray/wbs4-enrolledby` dalında `CrsEnrolmentsStep` `modifierid`'yi `auth.users` eşlemesinden geçirir; `0` ise veya kullanıcı aktarılmamışsa (ör. guest) `null` bırakır ve sayılarını kaybolan bilgiye yazar. Eski sürümle aktarılmış satırlarda yeniden koşu boş `EnrolledBy`/`EnrolledAt`'i doldurur, dolu değeri ezmez.
2. **Anlam farkı kalır** (Sinem, §1.6). Moodle `modifierid`'yi kayıt oluşturulurken yazar ama `update_user_enrol()` her güncellemede üzerine yazar ([`enrollib.php:2145-2147`, `2261-2262`](https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/enrollib.php#L2145)). Yeni sistemde `EnrolledBy` yalnız ilk kaydı yapanı tutar. Bu yüzden sonradan güncellenmiş Moodle kayıtlarında aktarılan değer ilk kaydı yapanı değil son değiştireni gösterebilir. Moodle satırında ilk kaydı yapanı ayrıca tutan alan yok. Araç `timemodified > timecreated` olan kayıtları sayar ve bu uyarıyla rapora yazar. `timecreated → EnrolledAt` eşlemesinde bu sorun yok.

**Testler (06.12.2026, bulut, PostgreSQL 17 Testcontainers):** `AuthCrsMigrationTests` ilk koşuda `modifierid` → `EnrolledBy` (`0 → null`), `timecreated` → `EnrolledAt` ve iki kaybolan bilgi maddesini doğrular; yeni test `EnrolledBy_bos_olan_eski_aktarim_kaydi_yeniden_kosuda_doldurulur_dolu_deger_ezilmez`. Aktarım entegrasyon testleri 4/4, aktarım birim testleri 10/10 başarılı.

**Diğer sınırlılıklar**

- Gerçek Moodle verisiyle uçtan uca koşu ve sayı karşılaştırması yapılmadı (§4.4).
- Rapordaki sayılar adımın kendi sayımıdır; hedefte bağımsız doğrulama sorgusu yok.
- [WBS-2](WBS-2-tasarim.md) ders kısa adlarında görünmeyen karakterlerin aktarımdan önce tespitini ister; `crs.courses` yalnız baştaki/sondaki boşluğu siler, görünmeyen karakter denetimi yok.
- `enrol.customint3` → `CourseCapacity` kontenjan eşlemesi bu adımlarda yok (ekip kararı değil, Sinem'in önerisi; ADV sözleşmeleri U-9).
- Yalnız `$6$` biçimi tanınıyor; İrem'in notuna göre (§3.6) gerçek aktarımda tüm özetlerin biçimi kontrol edilmeli. Araç `$6$` dışı sayısını kaybolan bilgiye yazar.
- `crs.enrolments` yeniden koşuda `EnrolledAt`'i karşılaştırmıyor ve güncellemiyor; Moodle'da `timecreated` değişmediği için pratik etkisi beklenmez (tahmin).
- Regresyon paketi (Playwright, JS testleri CI'da) başlanmadı.

## 5. Veri aktarımı 2 (Aslı Ceren)

06.12.2026: önceki bağımsız hazırlık Seray'ın yayımlanan ortak altyapısına bağlandı. ASG/GRD/FILE adaptörü ve gerçek PostgreSQL/store/scanner testleri hazır. **Tam Moodle/CLI aktarımı ve WBS-4 kabulü açık**; destekli fixture altkümesi bütün veri kümesinin kabulü sayılmaz. [Gerçek yöntem ve kanıt](../ortam/testler/asg-grd/aktarim-gercek/README.md).

### 5.1 Kapsam ve gereksinimler

ASG-FR-01/02, ASG-BR-01/02; GRD-FR-01–04 ve GRD-BR-01; FILE-BR-01/02/03/06 ile ilgili mevcut verinin korunması hedeflenir. Bu hazırlık gereksinimleri karşılanmış saymaz. Yeni işlev, GRD ürün davranışı, ortak runner ve ASG arayüzü bu çalışmada geliştirilmedi.

**Taban ve kanıt:** başlangıç `origin/main=d2428d0bf5f787659a733885157b7ee0d227736e`; son bilinen taban `122643f` sonrasındaki #68 SonarCloud değişiklikleri incelendi. Hazırlık sırasında #101 K16/K18 belgeleri geldi ve dal `61c3bb0` main sürümüne fast-forward edildi; aktarım şeması değişmedi. Son fetch sırasında #99 ASG izole karşılaştırmaları `main=4dcc3d916410a74d6385b381f00dcc50adea6c4a` sürümüne alındı; dal bu tabana ilerletildi, ürün şema hash'leri değişmedi ve kontroller tekrarlandı. Yerel Moodle kaynağı `cfe123f26fc7071981fe949cb16cd5a08a8234f1`. Alan envanteri ve incelenen dosyaların SHA-256 değerleri [şema kanıtında](../ortam/testler/asg-grd/aktarim-hazirlik/schema-evidence.json) bulunur. Bunlar canlı veritabanı keşfi veya import kanıtı değildir.

**Ortak altyapı durumu — 06.12.2026:** Seray'ın #115 IMigrationStep/MigrationContext/Runner/NpgsqlIdMap ve rapor sözleşmeleri kullanıldı; ortak yürütücü değiştirilmedi. AUTH/CRS gerçek import adımları henüz CLI'ye kayıtlı değil; crs.sections map üretimi/nihai bölüm sözleşmesi gerekiyor. AddAsgGrdFileMigration uzantısı hazır; öncüller varmış gibi sahte üretim adımı eklenmedi. Önceki “altyapı yok” tespiti ilk hazırlığın tarihsel durumudur.

### 5.2 Tasarım: kaynak–hedef eşlemeleri

Aşağıdaki tabloların makine tarafından kontrol edilen karşılığı [mappings.json](../ortam/testler/asg-grd/aktarim-hazirlik/mappings.json). `Dxx` kararları §5.3'teki **onaylanmamış önerilerdir**. Fixture hedefleri bu kararlara tabidir.

Kaynak kanıt anahtarları, yukarıda sabitlenen Moodle commit'inin `public/` köküne göredir: **S1** `lib/db/install.xml`; **S2** `mod/assign/db/install.xml` ve `mod/assign/locallib.php`; **S3** `mod/assign/submission/onlinetext/db/install.xml`; **S4** `mod/assign/submission/file/db/install.xml` ve `locallib.php`; **S5** `lib/grade/constants.php`; **S6** `lib/grade/grade_grade.php` ve `grade_item.php`; **S7** `lib/filestorage/file_system_filedir.php`. Dağıtım tablo öneki sabit varsayılmaz.

Hedef kanıt: **T1** [ASG modelleri](../src/Moodle.Domain/Assignments/Assignment.cs), [teslim](../src/Moodle.Domain/Assignments/Submission.cs), [kural](../src/Moodle.Domain/Assignments/SubmissionRule.cs), [EF kısıtları](../src/Moodle.Infrastructure/Persistence/MoodleDbContext.cs) ve aynı klasördeki migration'lar; **T2** [GRD modelleri](../src/Moodle.Domain/Grading/GradingEntities.cs), [EF konfigürasyonu](../src/Moodle.Infrastructure/Grading/GrdDbContext.cs) ve `Grading/Migrations`; **T3** [FILE modelleri](../src/Moodle.Domain/Files/FileEntities.cs), [EF konfigürasyonu](../src/Moodle.Infrastructure/Files/FilesDbContext.cs), `Files/Migrations`, `AssignmentFilePolicy` ve `LocalDiskFileStore` (kesin dosya yolları şema kanıtında). Migration'lar ve EF tablo adları birlikte incelendi; ilk şema kanıtı gerçek DB testi değildir; güncel gerçek EF/DB testleri §5.7’dedir.

#### A. Ödevler

| Kaynak tablo | Kaynak alan | Hedef tablo | Hedef alan | Veri tipi ve dönüşüm kuralı | İlişki ve bağımlılık | Null ve varsayılan | Desteklenmeyen durum | Hata yönetimi gereksinimi | Kabul kriteri | Test ve kaynak kanıtı | Açık ekip kararı |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| assign | id, course | Assignments | Id, CourseId | int64 → int32; sınır kontrolü; kimlik koruma | Önce AUTH/CRS kullanıcı, ders ve bölüm aktarımı | Pozitif ve var olan kimlik; uydurma yok | Taşan veya çakışan ID | Birim engellenir ve kaynak anahtar raporlanır | ID=101, CourseId=41 | F01; S1/T1 | — |
| course_modules | module, instance, course, section | Assignments | SectionId | modules.name=assign; instance=assign.id; section=course_sections.id | Dersler eşit; bölüm aynı derse ait | Tek ve etkin modül ilişkisi gerekir | Eksik/çoklu modül veya silinmekte olan etkinlik | D06 ile durdur | SectionId=501; section sıra numarası 2 değildir | F01; S1/S2/T1 | D06 |
| course_sections | id, course, section | Assignments | SectionId | ID korunur; section yalnız sıra numarasıdır | CRS bölüm kimlik sözleşmesi gerekir | Pozitif ID; sıra 0 olabilir | Sadece bölüm adına/sırasına göre eşleme | Bölüm sözleşmesi gelmeden import yok | 501→501, hiçbir zaman 2 | F01; S1/T1 | D06 |
| assign | name, intro, introformat | Assignments | Title, Instructions | Metni koru; biçim kodunu yorumla; düz metin fixture güvenli altküme | Rich text sanitizer ve gömülü dosya envanteri | Boş intro=""; boş başlık reddedilir | HTML/@@PLUGINFILE@@ ve desteklenmeyen biçim | D04; kaynak metin kaybolmadan hata raporu | Başlık ve açıklama eşit | F01; S2/T1 | D04 |
| assign | allowsubmissionsfromdate, duedate, cutoffdate | Assignments | OpensAt, DueAt, CutoffAt | Unix saniye→UTC DateTimeOffset; 0→null; tarih sırasını doğrula | CK_Assignment_Dates | Kaynak 0 tarih yok demektir | Ters sıra, negatif/taşan tarih | Satırı engelle; now() ile doldurma | F01 UTC değerleri tam eşit | F01/F06; S2/T1 | — |
| assign | submissiondrafts | Assignments | RequiresConfirmation | 0→false, 1→true; hedef onaysız gönderim akışı ayrıca kabul testine bağlı | Teslim durum eşlemesi | Varsayılanla değiştirme yok | requiresubmissionstatement ayrı beyan özelliğidir | Desteklenmeyen beyan davranışını D09 raporuna koy | Kaynak draft onayı korunur | F01; S2/T1 | D09 |
| assign_plugin_config | assignment, plugin, subtype, name, value | Assignments | EnabledSubmissionTypes | assignsubmission/onlinetext ve file için enabled=1 → text/file | Ödev başına eklenti birleşimi | Kapalı eklenti eklenmez; otomatik text varsayma | Üçüncü taraf eklenti, boyut/sayı kısıtları | D09; bilinmeyen değerler raporlu engel | Fixture türleri text,file | F01/F03; S2/T1 | D09 |
| assign | id | Assignments | Version | Yeni yerel concurrency sürümü için 1 önerisi; kaynak sürümü değildir | Runner initial/version+identity sequence sözleşmesi | Hedef ASG Version>0; GRD yerel sürüm | Kaynak IDyi Version yapma | Sözleşme netleşmeden yazıcı yok | Tekrar koşu sürümü sebepsiz artırmamalı | F01/F18; T1/T2 | Ortak sözleşme |

#### B. Öğrenciye özel teslim kuralları

| Kaynak tablo | Kaynak alan | Hedef tablo | Hedef alan | Veri tipi ve dönüşüm kuralı | İlişki ve bağımlılık | Null ve varsayılan | Desteklenmeyen durum | Hata yönetimi gereksinimi | Kabul kriteri | Test ve kaynak kanıtı | Açık ekip kararı |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| assign_user_flags | assignment, userid | SubmissionRules | AssignmentId, LearnerId | Kaynak kimlikleri korunur | AUTH öğrenci ve Assignments varlığı; bileşik PK | Eksik referans doldurulmaz | Kaybolmuş kullanıcı/ödev, yinelenen anahtar | D06; referans anahtarlarıyla engelle | İlişkiler var ve tekil | F05/F13; S2/T1 | D06 |
| assign_user_flags | locked, extensionduedate | SubmissionRules | Locked, ExtendedUntil | locked 0/1→bool; Unix→UTC; 0→null | Ödev ve öğrenci bazında | Kilit ve uzatma birbirinden bağımsız | mailed/workflowstate hedefte yok | Desteklenmeyen alanı kayıp raporunda belirt | Locked=true ve uzatma korunur | F05; S2/T1 | D09 |

#### C. Ödev teslimleri

| Kaynak tablo | Kaynak alan | Hedef tablo | Hedef alan | Veri tipi ve dönüşüm kuralı | İlişki ve bağımlılık | Null ve varsayılan | Desteklenmeyen durum | Hata yönetimi gereksinimi | Kabul kriteri | Test ve kaynak kanıtı | Açık ekip kararı |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| assign_submission | id, assignment, userid | Submissions | Id, AssignmentId, LearnerId | int aralık kontrolü; bireysel referansları koru | AUTH, ASG; (AssignmentId,LearnerId,Attempt) tekil | userid=0 için sahte kullanıcı yaratma | Grup teslimi, eksik kullanıcı | D02/D06 ile engelle | Geçerli bireysel teslim | F02/F13/F15; S2/T1 | D02,D06 |
| assign_submission | attemptnumber, latest, groupid | Submissions | Attempt | Yalnız attemptnumber=0 ve groupid=0 destekli altküme | latest tek başına tarihçeyi atma izni değildir | 0 korunur | Çoklu deneme veya grup | Sıfıra indirgeyip birleştirme yok | F14/F15 sıfır önerilen hedef satır | F14/F15; S2/T1 | D01,D02 |
| assign_submission | status | Submissions | Status, SubmittedAt | draft→draft/null; submitted için doğrulanmış gönderim zamanı şart | CK_Submission_State ve Values | new/boş satır hedefe uydurulmaz | new,reopened,boş,kanıtsız submitted zamanı | D03/D05 ile engelle | Draft içerik korunur; gerçek gönderim zamanı uydurulmaz | F02/F06; S2/T1 | D03,D05 |
| assign_submission | timecreated, timemodified, timestarted | Submissions | UpdatedAt | timemodified→UTC UpdatedAt; oluşturulma/başlama zamanı hedefte ayrı yok | Tarih aralığı doğrulaması | 0 ve eksik için now() yok; engel | timemodified gerçek SubmittedAt kanıtı değildir | D05; ek kaynak günlük kanıtı ve kararı gerekir | 1 ve 2000000000 saniye tam dönüşür | F06; S2/T1 | D05 |
| assignsubmission_onlinetext | assignment, submission, onlinetext, onlineformat | Submissions | Text | submission.id üzerinden birleştir; biçim doğrula; ham HTML düz metin sayılmaz | Ödev eşleşmeli; bir teslimde tek kayıt | Eklenti kaydı yoksa Text="" | Zengin metin/gömülü dosya | D04; güvenli metin altkümesi dışında kabul yok | F02 metin aynı | F02/F04; S3/T1 | D04 |
| assignsubmission_file | assignment, submission, numfiles | Submissions | FileCount | FileCount=onaylı etkin normal file_entry sayısı; numfiles kontrol toplamı | G eşlemesi tamamlanmalı; klasör . sayılmaz | Dosyasız 0; uyumsuzluğu gizleme | Eksik/bozuk/atlanan dosya | Bütün teslimin kabulünü durdur | F09 metadata=2/FileCount=2/blob=1 | F03/F09/F10; S4/T1 | D12 |
| assign_submission | id | Submissions | Version | Yeni yerel concurrency sürümü için 1 önerisi; kaynak sürümü değildir | Runner initial/version+identity sequence sözleşmesi | Hedef ASG Version>0; GRD yerel sürüm | Kaynak IDyi Version yapma | Sözleşme netleşmeden yazıcı yok | Tekrar koşu sürümü sebepsiz artırmamalı | F01/F18; T1/T2 | Ortak sözleşme |

#### D. Ödev puanları

| Kaynak tablo | Kaynak alan | Hedef tablo | Hedef alan | Veri tipi ve dönüşüm kuralı | İlişki ve bağımlılık | Null ve varsayılan | Desteklenmeyen durum | Hata yönetimi gereksinimi | Kabul kriteri | Test ve kaynak kanıtı | Açık ekip kararı |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| assign_grades | id, assignment, userid, grader, attemptnumber | grd_assignment_grades | Id, AssignmentId, LearnerId, GraderId, Attempt | Kimlik koruma; int sınırı; yalnız destekli deneme | AUTH öğrenci/değerlendirici; ASG ödev; çapraz FK DBde yok | grader yoksa mevcut öğretmenle doldurma yok | Silinmiş değerlendirici ve çoklu deneme | D01/D06; açık eşleme olmadan engelle | Tüm kullanıcı ve ödev referansları gerçek | F07/F13/F14; S2/T2 | D01,D06 |
| assign_grades | grade | grd_assignment_grades | Score | decimal(10,5); null≠0; kaynak -1 ungraded sentinelini yalnız doğrulanmış kural+onayla null yap | assign.grade>0 sayısal aralık; grade<0 ölçek | Nullable extraction null→null; 0→0 | Ölçek, geçersiz/aralık dışı değer, hassasiyet kaybı | D07; clamp/yuvarlama/sıfıra dönüşüm yok | Null ve sıfır ayrı | F07; S2/T2 | D07 |
| assign_grades | timemodified, timecreated | grd_assignment_grades | GradedAt | timemodified→son değerlendirme zamanı UTC; ilk değerlendirme iddiası yok | Değerlendirme satırı geçerli olmalı | 0/eksik zamanı now() ile doldurma yok | İlk tarih kaybı | Kayıp raporunda timecreated tut | F07 zaman eşit | F07; S2/T2 | D05 |
| assign_grades | penalty | grd_assignment_grades | Feedback | Penalty için doğrudan hedef yok; Feedback bu alandan üretilmez | Feedback ayrı feedback eklentileriyle gelir | Feedback fixture null; gerçek dolu feedback envanteri şart | Ceza, rubrik, yorum eklentileri | D09; bilinmeyen veriyi sessiz atma | Desteklenmeyen bilgi gerekçeli rapor | F07; S2/T2 | D09 |
| assign_grades | id | grd_assignment_grades | Version | Yeni yerel concurrency sürümü için 1 önerisi; kaynak sürümü değildir | Runner initial/version+identity sequence sözleşmesi | Hedef ASG Version>0; GRD yerel sürüm | Kaynak IDyi Version yapma | Sözleşme netleşmeden yazıcı yok | Tekrar koşu sürümü sebepsiz artırmamalı | F01/F18; T1/T2 | Ortak sözleşme |

#### E. Not defteri

| Kaynak tablo | Kaynak alan | Hedef tablo | Hedef alan | Veri tipi ve dönüşüm kuralı | İlişki ve bağımlılık | Null ve varsayılan | Desteklenmeyen durum | Hata yönetimi gereksinimi | Kabul kriteri | Test ve kaynak kanıtı | Açık ekip kararı |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| grade_categories | id, courseid, parent, fullname | grd_categories | Id, CourseId, ParentId, Name | ID koru; parent null kök; ebeveynler önce | Aynı ders bileşik FK; döngü kontrolü | Null parent korunur; boş ad açıklanır | Döngü/çapraz ders kategori | D06; topolojik sıralama sağlanmazsa engel | F08 kategori 801 ders41 | F08; S1/T2 | D06 |
| grade_categories | aggregation | grd_categories | Aggregation | 0 Mean;2 Median;4 Lowest;6 Highest;10 WeightedMean;13 Natural; sayısal enum cast yok | Moodle constants.php; GRD toplama davranışı ayrıca doğrulanır | Bilinmeyene Natural varsayma yok | 8/11/12 ve ağırlık, keephigh/droplow varyantları | D07/D09; aynı isim aynı sonuç kanıtı değildir | F08 13→Natural | F08; S1/S5/T2 | D07,D09 |
| grade_items | id, courseid, categoryid, itemtype, itemmodule, iteminstance, itemnumber | grd_items | Id, CourseId, CategoryId, AssignmentId, Type | course/category/manual; mod+assign+itemnumber=0→Assignment; iteminstance=assign.id | Aynı ders kategori; tek ödev ana kalemi | Manual AssignmentId=null; course/category özel semantik için GRD kararı | Diğer modül/çoklu kalem | D09; olmayan kategori/ödev için D06 | Her kaynak kalem sınıflanır; yanlış FK üretilmez | F08; S1/T2 | D06,D09 |
| grade_items | itemname, grademin, grademax, gradetype | grd_items | Name, MinScore, MaxScore | Sayısal gradetype=1 decimal(10,5); min≤max | assign.grade=0 ise var olan kalem taranır, otomatik not kalemi uydurulmaz | Nullable itemname için kaynak ilişki+onay gereklidir | gradetype=0/2/3; ölçek; puanlanmamış ödev | D07; kalem var/yok durumu kayıp raporunda | F08 0..100 korunur | F08; S1/S5/T2 | D07 |
| grade_items | hidden, locked, locktime | grd_items | Hidden, HiddenUntil, Locked, LockAt | hidden=0 false/null;1 true/null;>1 false/UTC; locked!=0→true; locktime=0 null,>0 UTC | GRD görünürlük/kilit değerlendirmesi | 0/1 ile tarih ayrılır | Kilitlenme anı hedefte yok | D08; kaynak kilit zamanı kayıp raporuna | Anlık gizlilik/kilit ve planlı tarihler korunmalı | F08; S1/S6/T2 | D08 |
| grade_items | calculation, sortorder, aggregationcoef, aggregationcoef2, weightoverride | grd_items | Karşılığı yok | Hedefte formül/sıralama/ağırlık alanı yok | GRD sahibinin kapsam kararı gerekir | Boş formül sayısal kalem altkümesi | Hesaplanan kalem, özel ağırlık, sıralama | D07/D09; recalculation yapıp kaynak finali ezme | Her taşınmayan alan raporlu | F08; S1/T2 | D07,D09 |
| grade_grades | id, itemid, userid | grd_grades | Id, ItemId, LearnerId | ID ve tekil item/user çifti korunur | Not kalemi ve AUTH kullanıcıları önce | Eksik kullanıcıyı silme yok | Bozuk FK/çift satır | D06; açık hata | F08 ilişkiler tekil | F08/F13; S1/T2 | D06 |
| grade_grades | rawgrade, finalgrade | grd_grades | RawScore, FinalScore | decimal(10,5); raw ve final ayrı, nullable; 0 geçerli | Kaynak aralık ve ölçekler denetlenir | Null aynen null; final hamdan türetilmez | rawscaleid ve hassasiyet kaybı | D07; kaynak değeri değiştirme yok | F08 raw0 final12 | F07/F08; S1/T2 | D07 |
| grade_grades | hidden, locked, locktime, overridden, timemodified | grd_grades | Hidden, HiddenUntil, Locked, LockAt, Overridden, UpdatedAt | Gizlilik/kilit E kuralı; overridden!=0 bool; timemodified UTC | Hedef ürün override/lock davranışı GRD sahibine ait | 0→false/null; override tarihini raporda sakla | excluded, feedback/information ve override zamanı hedefte yok | D08/D09; aktarım sonrası yeniden hesaplama ile ezme yok | F08 raw0/final12/locked/overridden korunur | F08; S1/S6/T2 | D08,D09 |
| grade_grades | id | grd_grades | Version | Yeni yerel concurrency sürümü için 1 önerisi; kaynak sürümü değildir | Runner initial/version+identity sequence sözleşmesi | Hedef ASG Version>0; GRD yerel sürüm | Kaynak IDyi Version yapma | Sözleşme netleşmeden yazıcı yok | Tekrar koşu sürümü sebepsiz artırmamalı | F01/F18; T1/T2 | Ortak sözleşme |

#### F. Fiziksel dosya aktarımı

| Kaynak tablo | Kaynak alan | Hedef tablo | Hedef alan | Veri tipi ve dönüşüm kuralı | İlişki ve bağımlılık | Null ve varsayılan | Desteklenmeyen durum | Hata yönetimi gereksinimi | Kabul kriteri | Test ve kaynak kanıtı | Açık ekip kararı |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| files | contenthash, filesize | file_blob | ContentHash, SizeBytes, StorageKey | Kaynak40hex SHA1; filedir/ab/cd/SHA1 oku; boyut+SHA1 doğrula; akışta SHA256 üret; hedef64hex | Salt okunur kaynak kökü; hedef IFileStore sözleşmesi | Boş/eksik hash kabul edilmez | Eksik/bozuk dosya; boyut uyuşmazlığı | D12; metadata commit edilmeden birimi engelle | Kaynak SHA1 ve hedef SHA256 aynı byte dizisini doğrular | F03/F11/F12; S1/S7/T3 | D12 |
| files | contenthash | file_blob | ContentHash, StorageKey, OrphanedAt | SHA256 anahtarına tekilleştir; hedef ab/cd/SHA256; etkin referansta OrphanedAt=null | IFileStore ve FILE ortak hash kilidi; cleanup ile yarışmama | Her metadata için fiziksel kopya üretme | Kesinti, çakışma, yarım içerik | Runner rollback/checkpoint ve staged blob sözleşmesi gerekir | F09 iki metadata tekblob; F19 tanımsız artık yok | F09/F18/F19; S7/T3 | D12 |

#### G. Dosya metadata ve referansları

| Kaynak tablo | Kaynak alan | Hedef tablo | Hedef alan | Veri tipi ve dönüşüm kuralı | İlişki ve bağımlılık | Null ve varsayılan | Desteklenmeyen durum | Hata yönetimi gereksinimi | Kabul kriteri | Test ve kaynak kanıtı | Açık ekip kararı |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| context | id, contextlevel, instanceid | file_entry | ContextId | contextlevel=70; instanceid=course_modules.id; modules assign; cm.instance=assign.id→ContextId | Kaynak contextID901 hedef assignmentID101 ile aynı alan değildir | Doğrudan contextid kopyalama yok | Yanlış bağlam/modül/ders | D06; zincir tam değilse engel | 901→301→101; hedef101 | F03; S1/S4/T3 | D06 |
| files | id, component, filearea, itemid | file_entry | Id, Component, Area, ItemId | assignsubmission_file/submission_files/itemid=assign_submission.id → mod_assign/submission/SubmissionId | assignsubmission_file.assignment/submission ilişkileri ve context zinciri | ID koruma; itemid açık teslim IDsi | draft/intro/feedback veya diğer alan | D13; ayrı envanter, otomatik submission sayma yok | F03 Id401, Context101, Item201 | F03/F16; S1/S4/T3 | D13 |
| files | filepath, filename | file_entry | Path, Name | Kaynak yolu/adı kayıpsız koruma önerisi; max1024/255, traversal ve unicode/çakışma kontrolü | Etkin tuple(Context,Component,Area,Item,Path,Name) tekil | Root /; Name=. klasör ayrı envanter; FileCounta katılmaz | Nested path canlı upload politikasıyla farklı; çakışma | D10; flatten/rename/sanitize ile sessiz kayıp yok | F17 /a/same ve /b/same ayrı; karar bekliyor | F17; S1/T3 | D10 |
| files | userid, filesize, mimetype | file_entry | OwnerUserId, SizeBytes, MimeType | Owner kaynak kullanıcı; bytes blob ile aynı; MIME uzunluk/içerik doğrulaması | AUTH sahiplik; owner ile learner farkı yetkiyle incelenir | Owner null mümkün ama eksik IDyi null yapma; MIME bilinmiyorsa raporlu öneri | Kayıp sahip, farklı kullanıcı, geçersiz MIME | D06; yetki kararı olmadan kullanıcının üstüne yazma yok | Boyut blob ile eşit; sahiplik doğru | F03/F13; S1/T3 | D06 |
| files | timecreated, timemodified, source, author, license, sortorder, status | file_entry | CreatedAt, UpdatedAt, Source, Author, License, SortOrder, Status, DeletedAt | Unix→UTC; nullable metadata ve sortorder koru; status=0→active,DeletedAt=null önerisi | Hedef uzunluklar 255; kaynak status semantiği kontrol edilir | Kaynak null metadata korunur; otomatik tarih yok | Nonzero status ve taşan metadata | D09; truncation yok; kaynak PII ürün loglarına kopyalanmaz | F03 metadata/tarih birebir | F03; S1/T3 | D09 |
| files | referencefileid | file_entry | ReferenceId | Kaynak files_reference anahtarı hedefte kullanılır referans değildir | Dış depo nesnesi ve erişilebilir byte çözümü gerekir | Normal yerel dosyada null | Harici reference ve erişilemeyen içerik | D11; referans IDsini doğrudan kopyalama yok | Dış referans sınıflanır; çözülmeden blob üretilmez | S1/T3 | D11 |

Tüm kaynak alanları [şema envanterinde](../ortam/testler/asg-grd/aktarim-hazirlik/schema-evidence.json) listelenir. Tablolarda doğrudan eşlenmeyen alanların otomatik atılması onaylanmış değildir: özellikle `assign` takım/anonim/marking/statement ayarları, kategori ağırlık ve görünürlüğü, kalem hesaplamaları/sırası, not açıklamaları ve dosya dış referansları gerçek veri envanterinde raporlanmalıdır. `grade_items.sortorder` hedef modelde yoktur; varmış gibi eşlenmedi. `grade_items.itemtype=category` için kaynak `iteminstance` kategori toplamını ifade eder; hedefte ayrı kategori-toplam ilişkisi yoktur, GRD kararı gerektirir.

### 5.3 Hata, bilgi kaybı ve açık kararlar

Karar sahibi, kararsız yapılabilecek/yapılamayacak işler, doğrulama kanıtı ve **yalnız ilgili kayıt türüne etkisi** [D01–D13 ve ortak sözleşmeler tablosunda](../ortam/testler/asg-grd/aktarim-hazirlik/decisions-and-contracts.md) ayrıntılıdır. Her D kararı bütün aktarımı durdurmaz; ortak runner/bağlantı/ID sözleşmesi yokluğu bütünleşik yazımı engeller.

Aşağıdaki tercihler **ekipçe onaylanmadı**. Önerilen engelleme davranışı, kaynağı koruyup import kabulünü durdurmayı ifade eder; ortak runner'ın transaction sınırını belirlemez.

| Karar | Durum | Seçenekler | Risk | Öneri ve karar sahibi |
| --- | --- | --- | --- | --- |
| D01 | Çoklu teslim denemesi | Hedef modeli genişlet / yalnız son denemeyi ayrı onayla aktar / engelle | Tarihçe ve not-deneme ilişkisi kaybı; unique çakışması | ASG+GRD kararı gelene dek engelle; attempt'i 0'a çevirmeme |
| D02 | Grup teslimi | Grup modeli ekle / onaylı bireyselleştirme / engelle | Sahiplik ve puan çoğaltılması | ASG kararı bekle; userid=0 için sahte kullanıcı yok |
| D03 | new veya boş teslim | Model genişlet / gerekçeli dışlama / engelle | Hedef içerik CHECK ihlali ve geçmiş kaybı | ASG açık kararı; boş metin/dosya uydurma yok |
| D04 | Rich text ve gömülü dosya | Biçim+URL dönüşümü / ayrı arşiv / engelle | XSS, kırık @@PLUGINFILE@@ ve açıklama kaybı | ASG+FILE biçim/alan envanterini onaylasın; düz metin fixture dışında kabul yok |
| D05 | Gerçek teslim zamanı | Güvenilir olay günlüğüyle ilişkilendir / açık belirsiz zaman modeli / engelle | timemodified son düzenleme olabilir; ilk gönderim iddiası yanlış | Kaynak kanıtı ve ASG kararı olmadan SubmittedAt üretme |
| D06 | Eksik referans | Kaynağı düzelt / belgeli dışlama / engelle | Yetkisiz sahiplik, yetim kayıt, yanlış ders/bölüm | AUTH/CRS/ASG/GRD sahipleri eşlemeyi netleştirsin; sahte ID veya öğretmen atama yok |
| D07 | Puan/ölçek/geçersiz aralık | Modeli genişlet / onaylı dönüşüm / engelle | null/0/-1 karışması, ölçek/precision/formül kaybı | GRD sayısal altküme ve sentinel politikasını onaylasın; clamp/yuvarlama yok |
| D08 | Gizli/kilitli/override not | Bayrak+tarih koru / ek kayıp raporu / engelle | Gizli notun açılması; final notun yeniden hesaplamayla ezilmesi | GRD kabulü; mevcut ürün davranışını değiştirme; sıra/override zamanını raporda tut |
| D09 | Desteklenmeyen eklenti/ayar | Ek alan/step / belgeli kapsam dışı / engelle | Yorum, rubrik, ceza, anonimlik, ağırlık ve davranış kaybı | ASG+GRD+FILE sahipleri satır/alan envanteri üzerinden karar versin |
| D10 | Alt yol ve ad çakışması | Kayıpsız path destekleme / açık ad eşleme / engelle | Flatten ile aynı tuple; traversal ve unicode çakışması | FILE sahibi politikayı netleştirene kadar nested path engeli; sessiz ad değiştirme yok |
| D11 | Dış dosya referansı | Yetkili byte çözümleme / ayrı arşiv / engelle | Ulaşılamayan içerik ve anlamsız reference ID | FILE+altyapı kararı; çözmeden file_blob üretme |
| D12 | Eksik/bozuk fiziksel dosya | Kaynağı onar / gerekçeli dışlama / engelle | Metadata mevcutken içerik kaybı; FileCount tutarsızlığı | İlgili teslimi kabul etme; kaynak SHA1+boyut hatasını raporla |
| D13 | Kapsam dışı dosya alanı | Sahibinin ayrı step'i / açık arşiv / engelle | intro/feedback/draft dosyasını öğrenci teslimi sanma | FILE+ilgili modül sahibi sınıflandırsın; otomatik submission dönüşümü yok |

### 5.4 Fixture, kabul ve mutabakat tasarımı

[19 sentetik fixture](../ortam/testler/asg-grd/aktarim-hazirlik/fixtures.json) birbirinden bağımsızdır; her biri kaynak tablo satırları, önce var olması gereken hedef kullanıcı/ders/bölüm kimlikleri, önerilen hedef kayıtları, tablo sayıları, benzersiz içerik hash'leri ve kabul koşullarını içerir. `executed_import=false`: bunlar import çıktısı değildir. F01 normal ödev; F02 metin; F03 dosya; F04 ikisi; F05 kilit/uzatma; F06 eski/gelecek tarih; F07 null/0 not; F08 kilit/override; F09 aynı içerik iki metadata; F10 iki ayrı içerik; F11 eksik dosya; F12 bozuk SHA1; F13 eksik FK; F14 çoklu deneme; F15 grup; F16 kapsam dışı alan; F17 yol/ad çakışması; F18 ikinci koşu; F19 fiziksel aşamadan sonra kesinti tasarımı. F19'da hata enjekte edilmedi.

[Manifest](../ortam/testler/asg-grd/aktarim-hazirlik/manifest.json): iki geçerli küçük içerik, bir bilerek bozulmuş içerik ve bir bilerek eksik dosya. Eksik/bozuk olanların tespit edilmesi fixture doğrulamasının beklenen sonucudur; başarılı dosya aktarımı sayılmaz. F09 iki metadata / bir blob / FileCount=2; F10 iki metadata / iki blob / FileCount=2. F11–F17 ve F19 için sıfır hedef satır önerisi, izole fixture biriminin preflight engelidir; ortak runner adına bütün veritabanı rollback kararı değildir. F08'de korunamayan sıra/override zamanı açık karara tabidir. Geçmiş submitted zamanının doğrulanamaması D05 olarak açık kalır.

**Gerçek uygulama sırası ve bağımlılıklar:**

1. Seray'ın yayımlanmış runner/step ve bağlantı sözleşmesini incele; ortak altyapıyı yeniden yazma. Boş, seed kapalı hedef ve salt okunur/sabitlenmiş kaynak snapshot şartlarını doğrula.
2. AUTH kullanıcı/rol; CRS kategori/ders/kayıt ve özellikle bölüm-ID sonuçlarını al. Ödev/öğrenci/değerlendirici referanslarını ve kimlik aralıklarını preflight ile doğrula. Kaynak ID koruma ve hedef sequence ilerletme sorumluluğu netleşmeli.
3. D01–D13 için gerçek kaynak envanterini üret; yalnız ekipçe onaylı altkümenin yazıcısını tasarla. Rich text/gömülü içerik, submitted zamanı ve unsupported eklentiler çözülmeden ilgili kayıtları kabul etme.
4. Ödevler ve öğrenci kuralları; ardından bireysel destekli teslimler. Not kategorilerini ebeveyn önce, not kalemlerini ve öğrenci notlarını daha sonra; ödev değerlendirmelerini ödev/öğrenci/değerlendirici/deneme ilişkisi doğrulanarak aktar. Puanlanmamış ödeve otomatik kalem ekleme.
5. Dosya metadata preflight; kaynak fiziksel SHA1/boyut kontrolü; SHA256 üretimi ve FILE store üzerinden içerik; metadata ve FileCount mutabakatı. Dosyalı teslimin nonempty CHECK'i nedeniyle Submissions/FileEntries/Count yazma biriminin ortak runner sözleşmesinde birlikte ele alınması gerekir; yarım teslim kabul edilmez.
6. İzole kopyada ortak runner'a bağlı entegrasyon; tekrar koşu ve farklı aşamalarda kesinti testleri; sayı/ilişki/not/hash mutabakatı; insan incelemesi. Ardından aktarılmış veriyle ASG/GRD/FILE kabul testleri; WBS-7 V maddeleri ancak gerçek kanıtla değerlendirilir.

**Runner'dan gerekenler (Seray adına seçilmemiştir):** kaynak/hedef bağlantı sağlayıcısı ve sürüm/snapshot kimliği; step adı/sırası ve bağımlılık sonucu; ID koruma/eşleme API'si ve bölüm sözleşmesi; transaction sahibi ve çapraz DbContext paylaşımı; fiziksel staging ile DB commit ilişkisinin tanımı; checkpoint'in kalıcılık zamanı, resume/rollback ve yeniden koşu anahtarı; iptal/timeout/yeniden deneme davranışı; kaynak anahtarı+gerekçe içeren başarılı/atlanan/başarısız/bekleyen satır raporu; kişisel veri içermeyen sayısal mutabakat çıktısı. FILE ortak hash kilidi, antivirüs, kota ve temizlik görevleriyle yarışma sözleşmesi ayrıca gereklidir. Yeni alternatif framework yazılmadı.

**Mutabakat ve kabul planı:**

- Her tablo için aynı snapshot'taki kapsamlı kaynak sayısı = başarılı + gerekçeli/onaylı atlanan + başarısız + karar bekleyen; kümeler ayrık olmalı. Hedef artışı ve source-ID eşlemesi başarılı satırlara karşılaştırılır. Kapsam dışı kaynak satırları ayrı envanterde tutulur; açıklanamayan fark kabulü durdurur. Engellenen bağımlı satırlar başarı sayılmaz.
- Ödev→ders/bölüm, kural/teslim→ödev/öğrenci, not→ödev/öğrenci/değerlendirici ve kalem→kategori zincirleri ayrı sorgularla denetlenir; çapraz modül EF FK yokluğu doğrulama ihtiyacını kaldırmaz. Kategori ağacında döngü ve çapraz ders yoktur. Bütün IDler ve sequence'ler kontrol edilir.
- Her notun raw/final/null/0, numeric aralık/precision, gizlilik/kilit/override ve kaynak-kayıp raporu kontrol edilir. Sonradan GRD recalculation değerleri sessizce değiştiremez. Kapsam dışı ölçek/formül ve notsuz ödev sayısı gerekçelendirilir.
- Metadata sayısı, normal etkin dosya sayısı, klasör sayısı ve benzersiz fiziksel içerik sayısı ayrı tutulur. Her kabul edilen dosyanın source SHA1+size ve target SHA256+size doğrulaması; her entry→blob→store zinciri; her submission.FileCount = doğru context/item altındaki etkin normal entry sayısı. Aynı içerik N metadata için tek blob olabilir; fiziksel sayı eşitsizliği tek başına hata değildir.
- İkinci koşuda sabit ID ve hash, sıfır duplicate/istenmeyen update ve sabit sonuç; checkpoint öncesi/sonrası ve fiziksel staging/DB commit arasında kontrollü kesinti; yeniden başlatınca referanssız/izlenemeyen dosya veya yarım teslim olmaması. Bunlar gelecek runner testleridir, henüz yapılmadı.

**Çalıştırılan kontroller:** yalnız fixture yapısı/beklenen sayılar ve hedef alanları, şema alanlarının varlığı, manifestin yeniden hesaplanması, yerel bağlantılar ve diff kapsamı. Ayrıntılı tekrar üretim [README](../ortam/testler/asg-grd/aktarim-hazirlik/README.md); sonuç [validation.json](../ortam/testler/asg-grd/aktarim-hazirlik/validation.json). Uçtan uca import, gerçek migration runner, performans, gerçek veri doğruluğu ve kesinti testi çalıştırılmadı.

**Taslak PR öncesi güncel kontrol:** `dd8ca18` tabanında #100/#103/#104 gerçek belge/CI farkları incelendi; ASG/GRD/FILE şemaları değişmedi. Orijinal 774 kontrolün raporu korundu; yeni koşu [ayrı raporda](../ortam/testler/asg-grd/aktarim-hazirlik/validation-prepr-dd8ca18.json) tutulur. Kontroller yalnız statiktir, gerçek import/kesinti/rollback testi değildir. D01–D13'ün kapsamı ve dokuz ortak sözleşme ihtiyacı [ayrıntılı tabloda](../ortam/testler/asg-grd/aktarim-hazirlik/decisions-and-contracts.md) yer alır. Gerçek aktarım ve bütünleşik üretim uygulaması açık; bu paket taslak hazırlık PR'ıdır.

**Son main etkisi:** #102 GRD karşılaştırmaları `45955b2` sürümüne alındı; üretim şeması aynı. Yeni taban üzerinde [ayrı son doğrulama](../ortam/testler/asg-grd/aktarim-hazirlik/validation-prepr-45955b2.json) üretildi. T-GRD-03 notsuz ödev/kalem oluşturma sorunu ürün tarafında açık; D07/D09 ile ilişkili ve bu import hazırlığında düzeltilmedi. #102 karşılaştırmaları D08 göç eşlemesinin onayı veya gerçek import testi değildir.

### 5.5 YZ kaydı

Aşağıdaki ilk hazırlık kaydı tarihseldir. Güncel uygulama/gerçek test kaydı [adaptör rehberindedir](../ortam/testler/asg-grd/aktarim-gercek/README.md#yz-kaydı). Kullanıcı yeniden insan incelemesi/onay beklenmemesini yetkilendirdi; aktif efor ölçülmedi.

**Model ve sürüm:** Codex oturumu (GPT-6 tabanlı; kesin alt sürüm bilgisi görünür değil).
**Kullanılan adımlar:** kaynak kodu/şema okuma, alan eşleme ve kayıp analizi, sentetik test tasarımı, fixture ve yerel doğrulama betiği hazırlama, dokümantasyon.
**Verilen bağlam:** kullanıcının onayladığı WBS-4 bağımsız hazırlık kapsamı; WBS-4 §0/§5; yerel Moodle XML/PHP; hedef ASG/GRD/FILE modelleri, EF ve migration'lar; yayımlanmış ekip dalları ve PR durumları.
**Yapılan iş:** yedi kapsamda 40 eşleme satırı; 13 açık karar; 19 bağımsız sentetik senaryo; hash manifesti, şema kanıtı ve yeniden üretilebilir kontroller.
**İnsan kararları:** kullanıcı yalnız hazırlığı onayladı; veri kaybı/sadeleştirme önerileri ekip onayı değildir. Ortak altyapı ve ürün davranışı değiştirilmedi.
**Yapılan düzeltmeler:** kaynak bölüm sırası ile kimliği ayrıldı; SubmittedAt için timemodified varsayımı yapılmadı; hedef Attempt=0/nonempty kısıtları ve kayıp alanlar açıklandı.
**İnsan incelemesi:** bu hazırlık henüz incelenmedi; döngüsel inceleme tamamlanmış sayılmaz.
**Harcanan süre:** aktif YZ eforu ölçülmedi; süre uydurulmadı.
**Kanıt:** bu bölüm ve bağlı sentetik hazırlık dosyaları; bu hazırlık taslak PR olarak sunulur; gerçek import ve bütünleşik üretim aktarım uygulaması açık kalır.

### 5.6 Sınırlılıklar ve gerçek uygulama ön koşulları

Teknik engeller: AUTH/CRS gerçek import kayıtları ve bölüm eşlemesi; kaynakta karşılığı olmayan dolu alanlar; D01–D13'ün temsil edilemeyen veri türlerine ilişkin kararları. Eski izole kopyada 4 ödev, 14 teslim (9 submitted, 1 draft, 4 new) ve 9 gerçek teslim olayı bulundu. SubmittedAt yalnız benzersiz olayın kimlik/ders/bağlam eşleşmesinden alınır; timemodified veya now kullanılmaz. Belirsiz olay, new/boş satırlar, rich text, tarihçe/grup, ayarlar ve flag zamanları onaysız sadeleştirilmez. #105 bu nedenle Draft; engel insan incelemesi beklemek değildir. Genel aktarım/cutover kabulü açık.

### 5.7 Gerçek adaptör ve doğrulama — 06.12.2026

| Kapsam | Gerçek sonuç | Sınır |
| --- | --- | --- |
| Ortak asg.grd_file step | 40 eşleme/13 karar/19 özgün fixture korunarak runner/map/store'a bağlandı | AUTH/CRS fixture eşlemeleri gerçek upstream import değildir |
| Test | 55 entegrasyon +8 runner birim geçti,0 hata/0 skip | Kontrol scanner'ı ve ayrı gerçek ClamAV/EICAR kanıtı açıkça ayrıldı |
| 19 fixture | 10 destekli import/tekrar/devam;9 gerekçeli engel | F07/F08 kayıplı dönüşümleri yeşile çevrilmedi |
| Bütünlük | Metadata/sayı/FK, kaynak SHA-1+size / hedef SHA-256, dedup, tekrar koşuda0 yeni satır | Temsil edilemeyen gerçek kaynak kayıtları kabul edilmedi |
| Kesinti | Kontrollü rollback ve iki gerçek child-process kill/resume geçti | Yerel staging/journal kanıtı genel cutover/geri dönüş değildir |
| İlk hazırlık |788 statik kontrol geçti | Gerçek import testi sayısı değildir |

[Gerçek test sonuçları ve kaynak hashleri](../ortam/testler/asg-grd/aktarim-gercek/evidence/test-results.json), [eski veri envanteri](../ortam/testler/asg-grd/aktarim-gercek/evidence/legacy-inventory.json), [tam protokol/yeniden üretim/YZ kaydı](../ortam/testler/asg-grd/aktarim-gercek/README.md). İlk başarısız derleme/bağlantı/null-ID koşuları özel loglarda korundu. Aktif YZ/insan eforu ölçülmedi. WBS-5/6 özgün kanıtları, stash ve yedekler değiştirilmedi; diğer ekip §0–4/§6–7 alanları korunur.


### 5.8 Gerçek AUTH/CRS sonrası tam kaynak denemesi — 06.12.2026

Seray #122/#127 gerçek adımları ve CLI ile62kaynak ID eşlemesi doğrulandı:16kullanıcı,4kategori,3ders,15bölüm,24kayıt;2sistem rolü. AUTH/CRS ilk koşu başarılı, tekrar0insert/update. Altyapı bekleme engeli kalktı. Yeni kaynakta78entegrasyon+8birim geçti;19gerçek öncül fixture, ortak CLI dry/import/tekrar ve iki gerçek süreç kesinti kanıtı vardır. Önceki55kanıtı ayrı korunur.

Özgün Moodle soğuk kopyasında499tablo hashleri dry/ilk/tekrar aynı; ASG adımı D09 nedeniyle her üçünde başarısız, modülün9hedef tablosu0satır.4new,10HTML teslim,7not sırası ve dolu eşlenmeyen alanlar/onaysız alan kapsamı var.6fiziksel dosya SHA1/size/SHA256 geçti,gerçek submission_files0; diğer alanlar teslim diye taşınmadı.9submitted/9eşleşen gerçek olay var. D01/D02/D07/D08/D10/D11 bu kaynakta oluşmadı; D03/D04/D09 ve ilgiliD13 gerçek engellerdir. Tam kaynak kabulü/cutover kapatılmadı; Draft105 insan incelemesi değil bu veri temsili nedeniyle açık.

[Gerçek kaynak ve test kanıtı](../ortam/testler/asg-grd/aktarim-gercek/README.md). Üretim/test source hashleri kayıtlı; aktif YZ/insan eforu ölçülmedi, hiçbir eski test yeni revizyonde çalışmış sayılmadı.


**06.12.2026 son görev denetimi:** [Güncel sahiplik/gerçek sonuç tablosu](asli-ceren-gorev-denetimi.md). Seray gerçek AUTH/CRS ve62 IDeşleme doğrulandı; altyapı engeli kalktı. #105'te78 entegrasyon+8 birim,gerçekCLI/19 fixture geçti; özgün Moodle499 tablo hashleri dry/ilk/tekrar aynı. Tam ASG aktarımı üçünde exit1 ve kendi9 tabloda0 satır;4new/10 HTML/dolu eşlenmeyen ayarlar/not sırası/alan kapsamı nedeniyle D03/D04/D09/ilgiliD13 kabulü açık. Kaynak değiştirilmedi veya kapsam onaysız daraltılmadı. K8/K9 son geçerli5 VU'da geçti;K10 DB RAM geçmedi,50 VU için yeterli üretici yok; aynı8 CPUhostta geçersiz yük tekrar edilmedi. Ölçüm revizyonu1209694 olarak korunur, yeni main'e atfedilmez. K11/K12 başkasının işi. Aktif YZ/insan eforu ölçülmedi, ek insan incelemesi beklenmiyor. Başka sahiplerin bölümleri korunur.


### Son kayıpsız uyumluluk tekrarı — 06.12.2026

[92 entegrasyon+8 birim ve gerçek tekrar](../ortam/testler/asg-grd/aktarim-gercek/COMPATIBLE-RETRY.md). Önceki10 HTML biçim etiketli teslimin tamamı düz literal metin; birebir metin+özgün biçim günlüğüyle D04 bu kaynakta çözüldü.7not kaleminin mevcut ID sırası kaynakla aynı; sıralama/şema değiştirilmedi. Pasif ayarlar yalnız açık eşdeğer değerler için arşivlenir; aktif/bilinmeyen değerler engellenir. Yeni14test dahil92+8 geçti,0fail/skip;19 özgün fixture/gerçek öncül/CLI/ClamAV/iki process-kill tekrarı korundu.

Yeni boş hedefte gerçek Moodle dry/ilk/tekrar exit1: `assign.sendstudentnotifications=1` mevcut ürün davranışında temsil edilmiyor.499 kaynak tablosu hashleri önceki ve yeni önce/sonra aynı; kendi9hedef tablosu0satır.4boşnew için kayıpsız temsil, aktif bildirim/diğer eşlenmeyen davranış ve stamps/resource/draft alanlarının kapsam/yetki kararı gerekir (D03/D09/D13). Genel rich text desteği eklenmedi; kanıtlar/yerel eski hedef korunur. Tam kaynak sayı/hash/FK/kesinti kabulü verilemedi; fixture başarısı bunun yerine geçirilmedi. #105 Draft. Yeterli bağımsız50VU üreticisi yok; K10 başarısızlıkları ve eski geçerli ölçümler korunur. Aktif YZ/insan eforu ölçülmedi; diğer sahiplerin bölümleri değişmedi.

### Güncel kalan engeller — 06.12.2026

[Son gerçek tekrar ve karar ayrımı](asli-ceren-kalan-engeller.md). Draft #105 ec204a8 kaynaklarında92 entegrasyon+8 birim geçti,0fail/skip.10HTML biçim etiketli teslim aslında literal düz metin; birebir metin ve özgün biçim günlüğüyle bu kaynakta D04 çözüldü.7not kaleminin mevcut ID sırası kaynak sırasıyla aynı; şema/sıra değişmedi. Pasif/eşdeğer ayarlar açık listeyle korunur; aktif/bilinmeyen değerler engellenir.

Yeni boş hedefte gerçek Moodle dry/ilk/tekrar exit1/`assign.sendstudentnotifications`;499kaynak tablo önceki/yeni önce-sonra aynı, kendi9hedef tablo0satır. Kalan ekip kararları D03 dört boşnew kaydın kayıpsız temsili, D09 aktif bildirim/diğer eşlenmeyen davranış, D13 stamps/resource/draft alan-kapsam-yetki eşlemesidir. Genel rich text desteği eklenmedi. Tam kaynak sayı/hash/FK/kesinti kabulü verilemedi; fixture başarısı yerine geçirilmedi. #105 Draft. Eski kanıt/yerel hedef korundu. Bağımsız kalibre50VU üreticisi yok; yeni geçersiz yük yok, K10 başarısızlığı korunur. Aktif YZ/insan eforu ölçülmedi. Önceki denetim kayıtları tarihseldir; güncel engel listesi bu kayıttır.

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

Veritabanı değişikliği yok (mevcut `DeletedAt`, `OrphanedAt` ve `DeletedAt IS NULL` süzgeçli benzersiz dizin yeterli).

### 6.4 Testler

| Test | Tür | Kapsam |
| --- | --- | --- |
| `FileTrashRulesTests` | Birim (13) | R4, R5 sınırı, R9, hata kodları |
| `FileTrashEndpointTests` | Entegrasyon, PostgreSQL (7) | R1–R3, R5–R8, R9; eşzamanlı iki geri yüklemeden yalnız biri `200` |

Koşu (06.12.2026, `565aa5a` tabanı + bu değişiklik, bulut): birim 657/657; entegrasyon FILE + hata gövdesi + duman filtresi 130 başarılı, 1 atlanan (ClamAV, `CLAMAV_TEST_HOST` yok). Tam entegrasyon paketi bu oturumda koşulmadı.

### 6.5 YZ kaydı

Model ve sürüm: Claude Opus 5.5 (Claude Code, bulut oturumu). Kullanılan adımlar: mevcut FILE kodu ve WBS-2 §3.6.4 tasarımının incelenmesi, kod üretimi, test yazımı ve koşusu, belge güncelleme. Düzeltmeler: ilk taslakta süresi dolmuş kayıt `404` dönüyordu; WBS-2'deki `410 restore_expired` ile uyumlu hale getirildi. Testler ilk koşuda geçti. İnsan incelemesi: henüz yapılmadı. Ayrıntı: [yz-kaydi-seray.md §8](yz-kaydi-seray.md).

### 6.6 Sınırlılıklar

- Arayüz sayfası (çöp kutusu / geri al düğmesi) yok; yalnızca API.
- Ders dosyaları (`component=course`) için ayrı entegrasyon testi yazılmadı; yetki aynı `CourseFilePolicy.CanWriteAsync` üzerinden gider. Ders silinince kayıtlar `FileCourseDeletedExtension` ile kaldırıldığından geri yüklenemez.
- Klasör kaydı (`"."`) geri yüklenir ama klasörün içindekiler tek tek geri yüklenmelidir; toplu geri yükleme yok.
- Geliştirme sahteleri açıkken (`FakeFileService`) çöp uçları yine gerçek veritabanını okur; sahte serviste çöp kavramı yok.

## 7. GRD-FR-04: Kilitli ve elle değiştirilmiş notların ayırt edilmesi (Sinem)

Kabul ölçütleri [WBS-1 §4.5.9](WBS-1-analiz.md) bölümündedir. T-GRD-06 karşılaştırması: [WBS-5 GRD](wbs5-grd-karsilastirma.md).

### 7.1 Kapsam ve kabul

_Doldurulacak._

### 7.2 YZ kaydı

_Doldurulacak._
