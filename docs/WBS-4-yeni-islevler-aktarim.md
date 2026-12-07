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

**Durum (06.12.2026, main `565aa5a`).** Aktarım aracı (PR #121) ve AUTH/CRS adımları (PR #122) main'de. Sayı ve kaybolan bilgi raporunu araç her koşuda üretir. **07.12.2026'da gerçek Moodle 5.3.1 kurulumunda (ekip örnek verisi) deneme, ilk ve tekrar koşusu yapıldı**; sayılar Moodle'da ve hedefte bağımsız sorgularla karşılaştırıldı, fark yok (§4.4). `EnrolledBy ← modifierid` eşlemesi ilk sürümde eksikti, PR #127 ile eklendi (§4.6). Regresyon paketi (Playwright ve JS testlerinin CI'a eklenmesi) başlanmadı.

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

1. **Uygulama (düzeltildi).** PR #122'deki ilk sürüm `modifierid`'yi okumuyor ve `EnrolledBy = null` yazıyordu. `seray/wbs4-enrolledby` dalında `CrsEnrolmentsStep` `modifierid`'yi `auth.users` eşlemesinden geçirir; `0` ise veya kullanıcı aktarılmamışsa (ör. guest) `null` bırakır ve sayılarını kaybolan bilgiye yazar. Eski sürümle aktarılmış satırlarda yeniden koşu boş `EnrolledBy`/`EnrolledAt`'i doldurur, dolu değeri ezmez.
2. **Anlam farkı kalır** (Sinem, §1.6). Moodle `modifierid`'yi kayıt oluşturulurken yazar ama `update_user_enrol()` her güncellemede üzerine yazar ([`enrollib.php:2145-2147`, `2261-2262`](https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/enrollib.php#L2145)). Yeni sistemde `EnrolledBy` yalnız ilk kaydı yapanı tutar. Bu yüzden sonradan güncellenmiş Moodle kayıtlarında aktarılan değer ilk kaydı yapanı değil son değiştireni gösterebilir. Moodle satırında ilk kaydı yapanı ayrıca tutan alan yok. Araç `timemodified > timecreated` olan kayıtları sayar ve bu uyarıyla rapora yazar. `timecreated → EnrolledAt` eşlemesinde bu sorun yok.

**Testler (06.12.2026, bulut, PostgreSQL 17 Testcontainers):** `AuthCrsMigrationTests` ilk koşuda `modifierid` → `EnrolledBy` (`0 → null`), `timecreated` → `EnrolledAt` ve iki kaybolan bilgi maddesini doğrular; yeni test `EnrolledBy_bos_olan_eski_aktarim_kaydi_yeniden_kosuda_doldurulur_dolu_deger_ezilmez`. Aktarım entegrasyon testleri 4/4, aktarım birim testleri 10/10 başarılı.

**Diğer sınırlılıklar**

- Gerçek Moodle koşusu ekip örnek verisiyle yapıldı (§4.4); üretim büyüklüğünde veriyle koşulmadı. Birden çok kayıt yöntemi, rolsüz kayıt, `$6$` dışı parola gibi durumlar bu veride olmadığından gerçek koşuda sınanmadı.
- Bağımsız doğrulama sorguları araca gömülü değil; ayrı SQL dosyalarıyla elle koşuldu (§4.4).
- [WBS-2](WBS-2-tasarim.md) ders kısa adlarında görünmeyen karakterlerin aktarımdan önce tespitini ister; `crs.courses` yalnız baştaki/sondaki boşluğu siler, görünmeyen karakter denetimi yok.
- `enrol.customint3` → `CourseCapacity` kontenjan eşlemesi bu adımlarda yok (ekip kararı değil, Sinem'in önerisi; ADV sözleşmeleri U-9).
- Yalnız `$6$` biçimi tanınıyor; İrem'in notuna göre (§3.6) gerçek aktarımda tüm özetlerin biçimi kontrol edilmeli. Araç `$6$` dışı sayısını kaybolan bilgiye yazar.
- `crs.enrolments` yeniden koşuda `EnrolledAt`'i karşılaştırmıyor ve güncellemiyor; Moodle'da `timecreated` değişmediği için pratik etkisi beklenmez (tahmin).
- Regresyon paketi (Playwright, JS testleri CI'da) başlanmadı.

## 5. Veri aktarımı 2 (Aslı Ceren)

**07.12.2026 durum kaydı:** Dokümantasyon tabanı main `d734aee`; uygulama ve tarihsel test kanıtı [Draft #105](https://github.com/fzzehra/moodle-modernization/pull/105), `8844d56`. Bu bölümün main’e alınması aktarım kodunun veya kabulünün main’e alındığı anlamına gelmez. **Destekli altküme adaptörü uygulanmış/test edilmiş; D03/D09/D13 arşivleme yaklaşımı ekipçe onaylanmış, arşivleme henüz uygulanmamış; gerçek tam aktarım kabulü açık.** Yeni main’de aktarım/test koşusu yapılmadı. Kanıtlar sabit revizyonlara bağlanır; #105 Draft korunur.

### 5.1 Kapsam ve gereksinimler

Ödev, teslim, teslim kuralı, ödev puanı, not kategorisi/kalemi/öğrenci notu ve dosya metadata/içeriği ortak aktarım aracı üzerinden taşınır. Seray’ın gerçek AUTH/CRS adımları ve kimlik eşlemeleri kullanılır; başka bir runner veya sahte üretim öncülü kurulmaz. [40 eşleme köprüsü][w4-map], [13 özgün karar ve sorumluluk][w4-decisions], [19 özgün fixture][w4-fixtures] korunur; hazırlık belgesindeki eski altyapı bekleme ifadeleri güncel uygulama durumu değildir.

| Kapsam / gereksinim | Koruma ve kabul koşulu | Gerçek durum |
| --- | --- | --- |
| ASG-FR-01/02, ASG-BR-01/02 (mevcut K davranışı) | Ödev/teslim ID’leri, kullanıcı-ders-bölüm aidiyeti, kurallar, UTC zamanları ve gerçek gönderim olayı | Destekli bireysel/ilk deneme altkümesi testli; tüm kaynak kabul edilmiş değil |
| GRD-FR-01–04, GRD-BR-01; gizlilik/koruma davranışı | Null ile0 ayrımı, puan hassasiyeti, raw/final değer, kategori/kalem ilişkisi ve temsil edilebilir görünürlük/flag bilgisi | Clamp/yuvarlama/yeniden hesaplama yok; temsil edilemeyen değer engellenir |
| FILE-BR-01/02/03/06 ve §0 özet kararı | Kaynak SHA-1/boyut, hedef SHA-256/boyut, metadata, alan/sahiplik, tekrar okuma ve antivirüs | Destekli fixture’da gerçek hedef doğrulaması var; tam kaynağın FILE aktarımı kabul edilmedi |
| Aktarım güvenliği | Boş/seed kapalı offline hedef, sabit salt okunur kaynak, ortak ID map, sayı/FK/hash, tekrar ve kesinti doğrulaması | Alt paket testli; üretim kesme-geçişi/geri dönüş ve arşiv kabulü tamamlanmadı |

Gereksinim sınıfı/önceliği [WBS-1](WBS-1-analiz.md) tanımlarından alınır; bu aktarım belgesi bunları değiştirmez veya yeni ürün özelliği tanımlamaz.

### 5.2 Tasarım

`asg.grd_file`, ortak `IMigrationStep`/`MigrationContext`/`MigrationRunner`/`NpgsqlIdMap` sözleşmelerini kullanır. Doğrudan bağımlılıklar `auth.users`, `auth.roles`, `crs.courses`, `crs.sections`, `crs.enrolments`; kategoriler transitiftir. Ödev/teslim/not/dosya sayısal ID’leri korunur; kullanıcı/ders/bölüm ID’leri ortak eşlemeden çözülür, gerçek yazımda hedef varlığı ve aidiyeti ayrıca sorgulanır. Bölüm sıra numarası kimlik sayılmaz, bileşik `SubmissionRules` anahtarına sahte ID verilmez, açık ID’lerden sonra sayaçlar ilerletilir.

Kaynak repeatable-read/read-only snapshot olarak okunur. Aynı kaynak tekrarında farklı hedef veri ezilmez; desteklenmeyen değer sessiz atılmaz. ASG/GRD/FILE ürün satırları modülün tek transaction’ında yazılır; bu, öncül AUTH/CRS adımlarının ayrı commit’lerini bütün aktarım için tek transaction yapmaz. Mevcut FILE SHA-256 danışma kilidi fiziksel yazımdan DB commit’ine kadar tutulur. Özel hedef DB’deki `migration_asg_batches`, kaynak snapshot’ı ve hash/boyut manifestiyle staging/committed durumunu tutar; crash sonrası dosyanın sahipliği bu günlükten belirlenir. **Bu iç kurtarma günlüğü, D03/D09/D13 için onaylanan nihai arşivin uygulanmış olduğu anlamına gelmez.**

Kaynak içerik Moodle SHA-1 adresi ve boyutuyla doğrulanır, hedef içerik SHA-256 ile adreslenir; gerçek `LocalDiskFileStore` ve `IVirusScanner` kullanılır, hedef bytes yeniden okunup özetlenir. Dosya adı/yol/alan/sahip/MIME/zaman ve diğer destekli metadata korunur; nested yol, dış referans veya farklı dosya alanı sessiz yeniden adlandırılmaz. `SubmittedAt` yalnız benzersiz, kullanıcı/ders/course-module bağlamı eşleşen gerçek assessable_submitted olayından alınır; `timemodified` veya `now` ile uydurulmaz.

### 5.3 Uygulama

Aşağıdaki dosyalar **#105’te uygulanmıştır; bu belge PR’ı bunları main’e taşımaz**:

| Parça | Kod / işlev |
| --- | --- |
| Kaynak okuma | [AsgMigrationSource.cs][w4-source]: kaynak tabloları, context/ilişki ve gönderim olayları |
| Kayıpsız izdüşüm/korumalar | [AsgMigrationProjection.cs][w4-projection]: ID/puan/metadata/alan kontrolleri; bilinmeyen dolu alan için güvenli durma |
| Ortak adım | [AsgGrdFileMigrationStep.cs][w4-step]: öncüller, hedef FK, journal, içerik kilidi, transaction ve tekrar/kesinti kurtarma |
| CLI | [Moodle.Migration/Program.cs][w4-cli]: `--only asg.grd_file`, ayrı `--source-filedir`/`--target-filedir`, `--offline-target`, `--clamav-host`/`--clamav-port`; eksik/çakışan dizinler reddedilir |
| Test araçları | [AsgMigrationTests.cs][w4-tests], [Moodle.MigrationProbe][w4-probe]: gerçek PostgreSQL/EF/CLI ve test-only süreç kesinti noktaları; üretim öncülleri yerine geçmez |

Güncel gerçek envanterde format1 etiketli10teslimin tamamı literal düz metindir: metin birebir, özgün format snapshot’ta korunur; genel HTML/render/sanitization desteği eklenmedi.7not kaleminin3ders içindeki kaynak sırası mevcut hedef ID sırasıyla aynıdır; yeniden numaralandırma yok, farklı sıra engellenir. Yalnız açıkça listelenen pasif/eşdeğer ayarlar korunur. Bu D04 ve sıra düzeltmeleri aktif bildirimleri veya diğer desteklenmeyen alanları otomatik kabul ettirmez. [Uyumluluk envanteri][w4-compatible].

D03/D09/D13 kararının gerektirdiği ayrı arşiv üretimi, nihai arşiv konumu/biçimi, arşiv kayıt mutabakatı ve D13 arşiv içeriği–Moodle SHA-1 doğrulaması **henüz uygulanmış/test edilmiş değil** (§5.6).

### 5.4 Testler ve aktarım raporları

Aşağıdaki koşular **06.12.2026 tarihsel kanıtıdır**; bu dokümantasyon görevinde gereksiz işlevsel/aktarım test tekrarı yapılmadı. Son yerel kohortta **92 entegrasyon +8 runner birim,0fail/0skip**; [test sayıları, TRX ve8kaynak dosya SHA-256 kaydı][w4-test-results] vardır. Bunlar100başarılı tam veri geçişi anlamına gelmez. Önceki55+8,78+8 ve ilk92+8 kohortları ayrı tutulur; toplam tek koşu gibi birleştirilmez.

| Gerçek test/kanıt | Sonuç | Sınır |
| --- | --- | --- |
|19özgün fixture + gerçek AUTH/CRS öncülleri |10destekli import/tekrar/devam;9beklenen güvenli engel, özgün beklentiler değişmedi |19kayıpsız üretim aktarımı değildir; [F01 örneği][w4-f01] ve aynı kohorttaki F01–F19 |
| Gerçek ortak CLI |Eksik/çakışan dizin exit2; destekli fixture dry/ilk/tekrar exit0, kaynak aynı |[CLI kanıtı][w4-cli-proof]; tam kaynak sonucu ayrı |
| Metadata, sayı/FK/hash ve idempotent tekrar |Destekli fixture’da birebir metadata/ilişki; SHA-1/boyut→SHA-256/tekrar okuma; ikinci koşu0insert/update |Tam kaynağın hedef mutabakatı değildir |
| Gerçek ClamAV/EICAR |Temiz dosya geçti; EICAR depoya kabul edilmedi, ürün satırı0 |[AV kanıtı][w4-av]; deterministik vakalarda kontrollü scanner ayrıca kullanılır |
| İki gerçek process-kill/resume |after-staging ve after-commit-before-map noktalarında exit137; journal içeriği tanıdı, devam başarılı |[Staging][w4-kill-staging] / [commit sonrası][w4-kill-commit]; fixture recovery, genel cutover geri dönüş kabulü değil |
| Sonar takip |Kendi döngü/tarih tipi/test sabiti bulguları düzeltildi; son92+8yeniden geçti |İlk yanlış test sabiti CS0103 ve önceki PG53300 başarısızlık logları korundu; eşik/suppress düşürülmedi |

**Gerçek özgün Moodle denemesi:** `ec204a8` uygulama ikilileri, kapalı özgün Moodle hacminin salt okunur soğuk kopyası, yeni boş/seed kapalı izole hedef ve gerçek ClamAV kullanıldı; benchmark parola değişiklikli DB kullanılmadı. [Dry/ilk/tekrar raporu][w4-live]:499kaynak tablosunun tüm önce/sonra hashleri aynı; AUTH/CRS16kullanıcı,4kategori,3ders,15bölüm,24kayıt ve2sistem rolü işledi. [62IDeşleme][w4-ids] korunmuş; tekrar bu adımlarda0insert/update. AUTH/CRS lost-info sayıları raporda tutulur; başkasının §4 test kaydı bu bölümde yeni koşuyla değiştirilmez.

Buna karşılık ASG dry/ilk/tekrar **exit1**, `D09: unrepresented source field assign.sendstudentnotifications; no value discarded`. Kendi9ürün hedef tablosunun tamamı0satır: Assignments, Submissions, SubmissionRules, grd_assignment_grades, grd_categories, grd_items, grd_grades, file_blob, file_entry.6gerçek fiziksel kaynak dosyanın SHA-1/boyut/SHA-256 envanteri başarılıdır; bunlar stamps/resource/draft alanındadır, gerçek ASG submission_files0’dır. Bu, hedef FILE aktarımı veya yeni karar arşiviyle mutabakat başarısı değildir. [Kaynak karar/dosya envanteri][w4-inventory].

`8844d56` Sonar takip düzeltmesinde92+8yeniden koşuldu; davranış eşdeğer statik analiz düzeltmesi için tam Moodle yeniden çalıştırılmadı. Güncel main `d734aee` üzerindeki yeni AUTH/GRD/FILE/ADV değişiklikleri üzerinde bu tarihsel sonuçlar alınmış gibi sunulmaz. [Yeniden üretim protokolü ve live_validate.py][w4-protocol] ayrı isimli boş hedef/çıktı ister; kaynak satırlar, sırlar, özel DB/filedir/TRX/loglar Git dışında korunur. Arşiv uygulandıktan sonraki yeni tam kaynak koşusu ve kabul kanıtı henüz yoktur.

### 5.5 YZ kaydı

**Model ve sürüm:** Codex, GPT-6 tabanlı; kesin alt sürüm görünür değil.

**Kullanılan adımlar:** Kaynak/sözleşme inceleme, eşleme ve koruma tasarımı, #105 kod/test üretimi ve gerçek koşular (tarihsel); bu görevde mevcut kanıt/karar inceleme ve §5 belgeleme.

**Verilen bağlam:** WBS-1 ASG/GRD/FILE, WBS-2 §4.3 şablonu,40eşleme/13karar/19fixture, Seray ortak runner/AUTH/CRS/ID sözleşmeleri, FILE depo/kilit/ClamAV protokolü ve Moodle kaynak envanteri; ayrıca kullanıcının ilettiği Zehra/Sinem yazılı ekip mesajları (§5.6).

**Yapılan iş:** #105’te destekli altküme adaptörü, gerçek CLI/öncül/ilişki/hash/AV/tekrar/kesinti testleri; bu main belgesinde uygulama, tarihsel test, onaylı karar ve eksik kabul ayrımı. Arşiv üretimi bu görevde yapılmadı.

**Yapılan düzeltmeler:** Nullable ID/zaman türü, metadata/puan/ilişki korumaları, journal/map recovery; test DB’lerinde biriken havuzlar için yalnız test bağlantısında Pooling=false. İlk CS0103 test sabiti yerleşimi düzeltildi; ilk başarısız kayıtlar silinmedi. Sonar düzeltmelerinde üretim pooling/iş kuralı/kalite eşiği değiştirilmedi. Önceki “10HTML” ifadesi biçim etiketiyle gerçek HTML içeriğini karıştırıyordu; literal altküme ve kaynakla aynı not sırası ayrı doğrulandı.

**Harcanan süre:** İnsan: **Ölçülmedi**; aktif YZ: **Ölçülmedi**. Test/CI/araç bekleme veya eski ortak işlem toplamından süre türetilmedi, COCOMO değiştirilmedi.

**İnsan incelemesi ve karar:** Yeni bağımsız insan kod incelemesi yapılmış sayılmadı. Kullanıcı tarafından aktarılan yazılı ekip onayı, arşiv yaklaşımı içindir; uygulanmış arşiv/kod/test kabulü değildir.

**Kanıt:** [Son hashli test kaydı][w4-test-results], [gerçek kaynak raporu][w4-live], [#105 protokol/çalışma kaydı][w4-protocol] ve [kendi YZ kaydı](asg-wbs3/YZ-KAYDI.md). Bu belge için yalnız kapsam/bağlantı/kanıt tutarlılığı ve diff kontrolü yapılır; uzak CI ayrıca izlenir.

### 5.6 Sınırlılıklar ve kaybolan bilgi

**Yazılı ekip kararı — onaylandı, uygulama bekliyor.** Kullanıcı, bu göreve07.12.2026’da Zehra ve Sinem’in ekip içi yazılı mesajlarını aktardı; özgün mesajlaşma GitHub’da değildir. Zehra “arşivleyelim ve aktarım raporunda belirtelim” diyerek konum/biçim, kayıt sayıları ve D13 Moodle SHA-1 metadata/içerik doğrulamasını istedi; Sinem D03/D09/D13 için veri kaybı olmadan arşivleme ve raporlama yaklaşımını uygun buldu. Bu kayıt **kullanıcı tarafından iletilen yazılı ekip kararıdır**; GitHub onay bağlantısı veya review uydurulmaz. Önceki06.12kanıtlarındaki “karar bekleniyor” durumu bu politika onayı bakımından güncellenmiştir; uygulama engeli kendiliğinden kalkmamıştır.

| Karar / kaynak | Onaylanan yaklaşım ve gerçek sayı | Uygulama / kabul durumu |
| --- | --- | --- |
| D03 new/boş teslim |4boş `new` satır veri kaybı olmadan arşivlenir, aktarım raporunda belirtilir; draft’a dönüştürülmez/silinmez |Karar onaylı; yeni karar arşivi ve4kayıt mutabakatı henüz üretilmedi |
| D09 desteklenmeyen davranış/ayar |Karşılığı olmayan bilgi kayıpsız arşivlenir/raporlanır. Mevcut kanıtta sendstudentnotifications=1 olan4ödev var; diğer dolu alanların nihai arşiv satır/adet dökümü henüz yok |Karar onaylı;4ödev sayısı tüm D09 arşiv kayıt sayısı gibi sunulmaz. Aktif davranış sessizce kapatılmaz; mevcut guard hâlâ bu alanda durur |
| D13 farklı dosya alanları |6fiziksel dosya stamps/resource/draft olarak arşivlenir; kaynak kimlik/context/alan/metadata ve Moodle SHA-1 korunur; arşiv içeriğinin bu SHA-1 ile eşleşmesi doğrulanır |Karar onaylı; kaynak6dosya envanteri geçse de yeni arşiv kopyası/metadata/SHA-1 eşleşme ve sayı mutabakatı henüz yok. Teslim alanına yeniden etiketleme yapılmadı |
| Ortak arşiv teslimi |Arşivin gerçek konumu ve biçimi, konu bazında kayıt/dosya sayıları aktarım raporuna yazılır; ASG/FILE dönüşüm kayıtlarına son durum eklenir |Nihai arşiv konumu/biçimi uygulanıp raporlanmadı. Mevcut özel kaynak yedeği veya source_snapshot bu teslim yerine geçirilmez; “arşivlendi” ancak gerçek uygulama/doğrulama sonrası yazılabilir |

Zehra’nın #105’in birleştirilebileceğine ilişkin mesajı bu koşulları içerir; gerçekleşmemiş uygulama/kabul yerine kullanılamaz. **Bu dokümantasyon PR’ı #105’i değiştirmez, Draft’tan çıkarmaz veya birleştirmez.**

Desteklenmeyen gerçek rich text/gömülü dosya, çoklu deneme, grup, timestamp flag, ölçek/sentinel veya farklı sıra gibi genel korumalar devam eder. D01/D02/D07/D08/D10/D11’in bu gerçek kaynakta oluşmaması genel destek değildir. Sessiz kırpma/yuvarlama/varsayılan kimlik veya kayıpsız arşiv yerine veri atlama yapılmaz. Son kaynak denemesinde kendi adımındaki ürün yazımı0olması “bilgi kaybı0ve geçiş kabul edildi” demek değildir; AUTH/CRS kaybolan bilgi raporları da görünür kalır.

**Final raporu için durum:** Hazırlık ve destekli altküme uygulama/testleri kanıtlıdır; arşivleme politikası onaylıdır; arşivleme uygulaması, D09 tam kayıt dökümü, arşiv konum/biçim/metadata/hash mutabakatı ve ardından gerçek tam aktarımın sayı/FK/tekrar/kesinti/kesme-geçiş kabulü **tamamlanmamıştır**. Belgesel boşluk kapatılmıştır; teknik kabul açıkça raporlanır.

[w4-map]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-gercek/mapping-bridge.json
[w4-decisions]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-hazirlik/decisions-and-contracts.md
[w4-fixtures]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-hazirlik/fixtures.json
[w4-source]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/src/Moodle.Infrastructure/Migration/Asg/AsgMigrationSource.cs
[w4-projection]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/src/Moodle.Infrastructure/Migration/Asg/AsgMigrationProjection.cs
[w4-step]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/src/Moodle.Infrastructure/Migration/Asg/AsgGrdFileMigrationStep.cs
[w4-cli]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/src/Moodle.Migration/Program.cs
[w4-tests]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/tests/Moodle.IntegrationTests/AsgMigrationTests.cs
[w4-probe]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/tests/Moodle.MigrationProbe/Program.cs
[w4-compatible]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-gercek/evidence/compatible-retry-decisions.json
[w4-test-results]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-gercek/evidence/sonar-fix-test-results.json
[w4-f01]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-gercek/evidence/sonar-fix/F01.json
[w4-cli-proof]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-gercek/evidence/sonar-fix/shared-cli.json
[w4-av]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-gercek/evidence/sonar-fix/real-clamav.json
[w4-kill-staging]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-gercek/evidence/sonar-fix/kill-after-staging.json
[w4-kill-commit]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-gercek/evidence/sonar-fix/kill-after-commit-before-map.json
[w4-live]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-gercek/evidence/live-moodle-compatible-retry.json
[w4-ids]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-gercek/evidence/identity-maps-live-20261206.json
[w4-inventory]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-gercek/evidence/decisions-live-20261206.json
[w4-protocol]: https://github.com/fzzehra/moodle-modernization/blob/8844d56a68df8534821f84c45e8d92bd10c93f8b/ortam/testler/asg-grd/aktarim-gercek/README.md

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
