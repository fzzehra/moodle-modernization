# PLAN dönüşüm kaydı

**Tarih:** 07.12.2026 · **Sorumlu:** İrem Nur Yavuz\
**İnceleme tabanı:** Moodle 5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1` · Yeni sistem main, `325fdca` (#75, #107).

Kaydın dayandığı belgeler: [WBS-1 §5](../WBS-1-analiz.md) (PLAN kullanıcı ihtiyaçları, girdi/çıktı, gereksinimler), [WBS-2 §3.3](../WBS-2-tasarim.md) (İrem'in bölümü; PLAN'ın §3.3.1/3.3.2'de ayrı bir alt başlığı yoktur, ADV'nin ürettiği verinin tüketicisi olarak orada geçer), [WBS-4 §3](../WBS-4-yeni-islevler-aktarim.md) (geliştirme ve YZ kaydı), [WBS-5 §8](../WBS-5-karsilastirmali-test.md) (PLAN kabul testleri) ve [izlenebilirlik][trace]. Moodle'da PLAN'ın doğrudan karşılığı yoktur; bu kayıtta "Eskide" bölümleri Moodle'ın en yakın yapı taşlarını (self-enrolment, `course_completions`) anlatır, birebir kaynak satırı değil.

## Dönüşümün kapsamı

PLAN, Moodle çekirdeğinde karşılığı olmayan yeni bir modüldür (Y sınıfı): öğrenciye önümüzdeki dönem alabileceği dersleri, zorunlu/yumuşak ön şart ve kontenjan durumuna göre sınıflandırıp öneren bir "otomatik eğitim planı" ([WBS-1 §5](../WBS-1-analiz.md)). Moodle'da öğrenci hangi derse kayıt olabileceğini kendisi self-enrolment listesinden anlar; sistem ona "şunu önce al" demez. PLAN kendi kısıt modelini icat etmez — ADV'nin (Sinem/Fatma Zehra) ürettiği ön şart/kontenjan/danışman verisini ve CRS'nin (Seray/Sinem) gerçek ders kataloğunu tüketen saf bir hesaplama katmanıdır; kalıcı veritabanı tablosu yoktur (PLAN-FR-01–04'ün hepsi "şu an hesapla ve göster" türünden).

Teknolojik dönüşümde PLAN, Moodle'ın hiçbir dosyasını taşımaz; yeni sistemde şu katmanlara yazılmıştır:

- **Application:** `PlanRecommendationService` ([PlanRecommendationService.cs][n-service]) — `BuildPlanAsync` (PLAN-FR-01–04), `SuggestAlternativesAsync` (ADV-FR-07); `PlanStatus`/`PlannedCourse`/`PlanResult` DTO'ları.
- **Api:** `PlanAuthorization` ([PlanAuthorization.cs][n-auth]), `PlanEndpoints` ([PlanEndpoints.cs][n-endpoints]) — `GET /students/me/plan`, `GET /students/me/plan/alternatives/{rejectedCourseId}`, `GET /students/{studentId}/plan`.
- **Web:** `Pages/Plan.razor` (öğrencinin kendi planı), `Pages/AdvisorPlan.razor` (danışman/yönetici salt okunur görünüm), `PlanApiClient`/`PlanPageBase` (`GrdApiClient`/`GrdPageBase` deseni).
- **Abstractions:** `IPrerequisiteQuery`, `ICapacityQuery` — Sinem'in yayımladığı [ADV ortak sözleşmeleri][contracts] §5.1/§5.2 ile birebir; `IAdvisorAssignmentQuery` — ADV'nin beş sözleşmesinde karşılığı olmadığı için PLAN'ın kendi küçük arayüzü ([bkz. Açık noktalar](#kapsam-sınırları-ve-açık-değerlendirmeler)).

PLAN ayrı bir DbContext kullanmaz (kalıcı durumu yok); AUTH'tan kimlik, CRS'den müfredat, ADV'den ön şart/kontenjan/danışman verisi okur. ADV henüz yazılmadığı dönemde (05.12.2026'dan önce) bu üç sorgu `Moodle.Infrastructure.Fakes.FakePrerequisiteQuery`/`FakeCapacityQuery`/`FakeAdvisorAssignmentQuery` ile karşılandı — CRS hazır olmadan önce `IEnrolmentQuery`'nin `FakeEnrolmentQuery` ile karşılanmasıyla aynı desen; tüketici kod (`PlanRecommendationService`, `PlanAuthorization`) hep arayüze bağlıydı, Fake'den gerçeğe geçiş tüketici tarafında değişiklik gerektirmedi.

### Kanıtların okunması

- **Tarihsel:** Daha önce kaydedilmiş koşu; bu kayıt için yeniden koşulmuş sayılmaz.
- **Yeni koşu:** Bu kayıt hazırlanırken (07.12.2026) çalıştırılan koşu; revizyon ve sonuç yazılır.
- **Kaynak testi:** Testin depoda bulunması; başarılı koşu kanıtı sayılmaz.
- **WBS-5:** Eski ve yeni sistemde aynı senaryoyla yapılan karşılaştırma. PLAN'ın Moodle'da karşılığı olmadığından WBS-5'te ayrı bir modül bölümü yoktur; kabul kriterleri doğrudan [WBS-5 §8](../WBS-5-karsilastirmali-test.md)'de (gerçek sistem üzerinde `curl` ile) sınandı.

## 1. Ders önerisi: ön şart ve kontenjana göre sınıflandırma (PLAN-FR-01–04)

### Eskide

Moodle'da en yakın yapı taşı self-enrolment listesidir: öğrenci `course/index.php`'de görünür her derse, ön şart kontrolü olmadan kayıt olmayı dener; ret yalnızca kayıt anında (kontenjan doluysa `enrol_self` reddeder) ya da ders içeriği "Restrict access" koşuluyla gizliyse ortaya çıkar — kaydolmadan önce "bu dersi alabilir misin" sorusuna yanıt veren bir ekran yoktur. Tamamlanan dersler `course_completions` tablosunda (`userid, course` çifti benzersiz, `timecompleted`) tutulur ama kayıt sırasında okunmaz (ADV-BUG-01, [WBS-1 §4.3.1](../WBS-1-analiz.md)).

### Yolu

YZ'ye verilen bağlam: WBS-1 §5 (PLAN kullanıcı ihtiyaçları ve gereksinimler), WBS-2 §3.3 taslağı, ADV henüz yazılmadığı için Sinem'in [ADV ortak sözleşmeleri][contracts]'inin ilk taslağı. İlk taslakta `IPrerequisiteQuery`/`ICapacityQuery` basit bir şekilde (`string Kind`, `bool IsFullAsync`) tasarlanmıştı; Sinem'in resmî sözleşme belgesi (PR #72) yayımlanınca kullanıcıyla birlikte karar verildi — hemen hizala, ayrı bir kısıt modeli icat etme. Arayüzler ve Fake'ler Sinem'in §5.1/§5.2'siyle birebir değiştirildi (PR #75 içindeki `irem/wbs4-plan-adv-contracts-alignment` birleşimi); `PlanRecommendationService` ön şart tatmin mantığını kendisi yorumlamayı bırakıp ADV'nin `EvaluateAsync`'ine devretti (`evaluation.HardSatisfied`, `UnmetSoft`). Tasarım kararı (insan onayı): tamamlanmış ders hiçbir listede görünmez — "bu ders önerilmeli mi" sorusu tamamlanmış bir ders için anlamsızdır; bu, PLAN-FR-01/02/03'ün açıkça ele almadığı bir boşluk için en güvenli okuma olarak seçildi ([PlanRecommendationService.cs:30-34][n-service]).

### Yenide

`PlanRecommendationService.BuildPlanAsync(studentId)` ([n-service]): CRS'nin `ICourseCatalogQuery.ListAllAsync`'inden tüm dersleri, ADV'nin `IPrerequisiteQuery.ListCompletedCoursesAsync`'inden tamamlananları okur; tamamlanmış dersi atlar. Kalan her ders için `IPrerequisiteQuery.EvaluateAsync(studentId, courseId)` çağrılır: `HardSatisfied=false` ise ders `Blocked` (asla önerilmez, PLAN-FR-01); zorunlu şart sağlanmış ama kontenjan doluysa (`ICapacityQuery.GetAsync(courseId).IsFull`) `Full`; `UnmetSoft` doluysa `SoftWarning` (listede kalır, uyarıyla, PLAN-FR-02); hiçbiri değilse `Recommended`. Her `PlannedCourse.Reasons` en az bir gerekçe cümlesi içerir (PLAN-FR-04). `SuggestAlternativesAsync(studentId, rejectedCourseId)` (ADV-FR-07): ayrı bir öneri mantığı icat etmez, `BuildPlanAsync`'in `Recommended` listesinden reddedilen ders dışındakileri döner — PLAN ile aynı kısıt sözlüğünü paylaşır. Uçlar: `GET /api/v1/students/me/plan`, `GET /api/v1/students/me/plan/alternatives/{rejectedCourseId}` ([PlanEndpoints.cs][n-endpoints]); kimlik her zaman oturumdan (`PlanAuthorization.RequireSessionUserId`), GRD-FR-02 deseniyle aynı.

### Kanıt

PLAN-FR-01–04; T-PLAN-01–04. Birim: `PlanRecommendationServiceTests.Student_with_completed_prerequisite_gets_the_next_course_recommended_and_the_rest_blocked`, `..._is_only_recommended_the_course_with_no_prerequisite`, `Unmet_soft_constraint_keeps_the_course_listed_but_flags_it_as_a_warning`, `Full_course_is_flagged_full_instead_of_recommended`, `SuggestAlternatives_returns_recommended_courses_other_than_the_rejected_one`, `Hidden_course_never_appears_for_a_caller_without_viewhidden_access`, `Hidden_course_appears_for_a_caller_with_viewhidden_access`, `Hidden_required_course_is_masked_for_a_caller_without_access_but_still_blocks`, `Hidden_required_course_is_shown_by_id_for_a_caller_with_access`, `Multiple_hidden_required_courses_collapse_into_a_single_masked_reason` ([test][t-service]). Kaynak testi + kaynak testindeki canlı doğrulama: `ogrenci1` oturumunda `GET /students/me/plan` → SENG201 önerildi, CENG301 (zorunlu ön şart sağlanmadı) engellendi; `alternatives/3` → SENG201 döndü (05.12.2026, [izlenebilirlik][trace] PLAN-FR-01/ADV-FR-07 satırları).

## 2. Danışman ve yönetici salt okunur erişimi (PLAN-FR-05, PLAN-NFR-01)

### Eskide

Moodle'da danışman rolü veya "başka bir öğrencinin planını gör" ekranı yoktur; en yakın şey bir yöneticinin `user/view.php?course=...` ile öğrencinin ders listesini görmesidir, bu da genel kayıt yetkisine (`moodle/course:viewparticipants`) bağlıdır, danışman ataması diye ayrı bir kavram taşımaz.

### Yolu

Bağlam: WBS-1 §5.1 (PLAN kullanıcı rolleri), mevcut `GrdAuthorization`/`GradeView`/`GradeViewAll` deseni (GRD-FR-02'nin "sahibi veya yetkili" ayrımı). İnsan kararı: PLAN'ın doğal bağlamı bir ders değil bir öğrenci olduğundan, genel `CapabilityRules`/`ContextRef.ForCourse` ders modeli yerine kendi dar kuralı yazıldı (ders bağlamı yok, danışman-öğrenci ataması var). Danışman kontrolü için ADV henüz yazılmadığından `IAdvisorAssignmentQuery.FindActiveAdvisorIdAsync` kendi küçük arayüzüm olarak eklendi (Sinem'in beş ortak sözleşmesinde "öğrencinin aktif danışmanı kim" sorusu yoktu); `FakeAdvisorAssignmentQuery` ile karşılandı. Yönetici erişimi için `CapabilityRules`'a yeni bir yetenek sabiti eklendi: `PlanViewAll = "plan.viewall"`, yalnızca site yöneticisine açık (`CapabilityRules.cs`, PLAN'a özgü, danışman rolünden bağımsız).

### Yenide

`PlanAuthorization.RequireCanViewAsync(studentId)` ([n-auth]): çağıran öğrencinin kendisiyse geç; `policy.HasCapabilityAsync(callerId, PlanViewAll, ContextRef.Site)` doğruysa (site yöneticisi) geç; `advisors.FindActiveAdvisorIdAsync(studentId) == callerId` ise (atanmış danışman) geç; aksi halde `403 forbidden`. AUTH sahteleriyle (`FakeCurrentUser`/`FakeAccessPolicy`) hiçbir ortamda açılmaz — GRD ile aynı kural, `auth_not_ready` 503. Uç: `GET /api/v1/students/{studentId}/plan` ([PlanEndpoints.cs][n-endpoints]); `Pages/AdvisorPlan.razor` danışman/yönetici salt okunur arayüzü.

### Kanıt

PLAN-FR-05, PLAN-NFR-01; T-PLAN-05, T-PLAN-06. Birim: `PlanAuthorizationTests.Student_can_view_their_own_plan`, `Assigned_advisor_can_view_their_students_plan`, `Site_manager_can_view_any_students_plan`, `Unrelated_user_is_rejected_with_403`, `Advisor_of_a_different_student_is_rejected`, `Anonymous_caller_is_rejected_with_401` ([test][t-auth]). Canlı doğrulama (05.12.2026): `danisman1` oturumunda öğrenci #6'nın planı `200`, kendi öğrencisi olmayan #8 `403`; `ogrenci2` oturumunda `ogrenci1`'in planına `403`.

## Kapsam sınırları ve açık değerlendirmeler

| Moodle davranışı / tasarım sorusu | Yeni sistem karşılığı / sınır |
| --- | --- |
| Moodle'da ders-arası ön şart veya danışman onayı yoktur | PLAN tamamen yeni (Y sınıfı); kısıt modeli ADV'ye ait, PLAN yalnızca tüketir |
| `IAdvisorAssignmentQuery` (PLAN'ın kendi arayüzü) | Sinem'in beş ortak sözleşmesinde karşılığı yoktu, PLAN-FR-05 için PLAN tarafında eklendi. ADV'nin K7/ADV2 geliştirmesiyle gerçek `AdvisorAssignment` varlığı geldi; `Moodle.Infrastructure.Advising.AdvAdvisorAssignmentQuery` artık üretimde gerçek veriyi döndürüyor (bkz. [ADV.md][adv-doc] §7, `GetAdviseeIdsAsync` ile genişletildi), PLAN'ın tarafı değişmedi — tüketici hep arayüze bağlıydı |
| ADV henüz yazılmadan önce Fake'lerle geliştirme | `DependencyInjection.cs`'te `useDevelopmentFakes` false iken (üretim) üç ADV sorgusu artık gerçek `Adv*Query` sınıflarına yönleniyor; Fake yalnızca Development/Testing'de çözülüyor, aksi halde açık `InvalidOperationException` (PR #107, Zehra/Sinem'in K4 incelemesi sonrası eklendi — önceden koşulsuz Fake'ti, üretimde sessizce uydurma veri dönebilirdi) |
| PLAN'ın kendi veri modeli/migration'ı | Yok; tasarım kararı (WBS-1 §5.7'de İrem onaylı): tüm çıktı "şu an hesapla ve göster", kalıcı durum PLAN'da tutulmaz |
| WBS-5 karşılaştırması | Moodle'da karşılığı olmadığından eski/yeni karşılaştırması yapılamaz; kabul kriterleri gerçek sistemde doğrudan sınandı (yukarıdaki "Kanıt" bölümleri) |
| Gizli ders sızıntısı (08.12.2026, Sinem'in ADV1'de bulduğu K9b ile aynı sınıf; 2. tur: Sinem'in "çağıranın yetkisi esas alınmalı" düzeltmesi; 3. tur: Sinem'in ADV'deki "toplam sayı bildirilmez" kararından esinlenerek bulduğumuz adet sızıntısı) | Düzeltildi: `BuildPlanAsync` artık (a) çağırana görünmeyen (`course.Visible=false` ve çağıranın o derste `course.viewhidden` yetkisi yoksa) dersi hiçbir listede (önerilen/uyarılı/engellenen) göstermez, (b) engellenme/uyarı nedeninde geçen `RequiredCourseId` çağırana görünmüyorsa kimliği maskelenir, yalnızca "erişiminiz olmayan bir ders" denir — zorunlu/yumuşak kısıt etkisi değişmez. **1. turda** görünürlük hedef öğrenciye (`studentId`) göre değerlendiriliyordu; Sinem'in haklı bulduğu düzeltmeyle **çağırana** (`callerId`, PLAN-FR-05'teki danışman/yönetici salt okunur görünümünde öğrenciden farklı biri) göre değerlendirilir — CRS'nin `/courses` listesindeki `course.Visible \|\| course.viewhidden` süzgeciyle aynı desen (`CrsEndpoints.cs`). **2. turda** (Sinem'in ADV'de "toplam sayı ayrıca bildirilmezse gizli kural adedi dolaylı sızmaz" prensibini duyurmasıyla fark edildi) her gizli gerekli ders için ayrı bir maskeli satır ekleniyordu — bu, `Reasons.Count`'u sayarak gizli ön koşul **adedini** dolaylı sızdırıyordu; artık aynı gruptaki (hard ya da soft) tüm gizli referanslar **tek bir** ortak satırda toplanıyor (`DescribeUnmetGroupAsync`), görünür olanlar hâlâ kendi adlarıyla ayrı satır. `BuildPlanAsync`/`SuggestAlternativesAsync` artık `callerId` parametresi alır; `PlanAuthorization.RequireCanViewAsync` çağıranın kimliğini döner (`PlanEndpoints.cs`) |

## YZ kullanımı ve doğrulanabilir insan katkısı

Kullanılan araç: Claude Code (Claude Sonnet 5 ailesi), WBS-2 §4.1 tablosundaki "Hedef dilde kod üretme" ve "Test senaryosu üretme" adımlarında. Verilen bağlam: WBS-1 §5, taslak WBS-2 §3.3, Sinem'in [ADV ortak sözleşmeleri][contracts]. Doğrulanabilir insan kararları: (1) tamamlanmış dersin hiçbir listede görünmemesi tasarım kararı onaylandı (PlanRecommendationService.cs:30-34 yorumunda gerekçesiyle yazılı); (2) ADV'nin v3 sözleşmesi yayımlanınca ilk taslak arayüzlerin hemen hizalanması kararı kullanıcıyla birlikte verildi (PR #75); (3) PLAN'ın ADV Fake'lerinin üretimde koşulsuz çözülmesinin güvenlik açığı olduğu ayrı bir kod incelemesinde (Zehra/Sinem, K4) fark edildi ve düzeltildi (PR #107) — bu, YZ'nin ilk yazdığı kodun insan incelemesinde yakalanan bir eksikliğiydi. Süre ayrıca ölçülmedi.

## WBS-5 karşılaştırma durumu

- **Eski sistem gözlemleri:** Yok — PLAN'ın Moodle'da karşılığı yok.
- **Yeni sistem kanıtı:** [WBS-5 §8](../WBS-5-karsilastirmali-test.md) (PLAN kabul testleri): geliştirme testleri + canlı `curl` doğrulaması, yukarıdaki "Kanıt" bölümlerinde tekrarlanan sonuçlarla.
- **WBS-5:** Modül bazında karşılaştırma yapılmadı (Moodle karşılığı yok); kabul kriterleri doğrudan gerçek sistemde sınandı.

## Gereksinim, kaynak, uygulama ve test eşleme tablosu

| Gereksinim / konu | Eski kaynak ve veri | Yeni uygulama ve veri | Test eşlemesi | Doğrulanmış sonuç / açık nokta |
| --- | --- | --- | --- | --- |
| PLAN-FR-01; §1 | Karşılığı yok (self-enrolment, ön şart kontrolü yok) | [n-service] `BuildPlanAsync` | [t-service]; T-PLAN-01 | Geçti; canlı doğrulama 05.12.2026 |
| PLAN-FR-02; §1 | Karşılığı yok | [n-service] `UnmetSoft` → `SoftWarning` | [t-service]; T-PLAN-02 | Geçti (geliştirme testi) |
| PLAN-FR-03; §1 | Moodle self-enrolment kontenjanı yalnızca kayıt anında (ADV-BUG-04) | [n-service] `capacity.IsFull` → `Full` | [t-service]; T-PLAN-03 | Geçti (geliştirme testi) |
| PLAN-FR-04; §1 | Karşılığı yok | [n-service] her `PlannedCourse.Reasons` | [t-service] (tüm testler) | Geçti (geliştirme testi) |
| PLAN-FR-05; §2 | Karşılığı yok (danışman rolü yok) | [n-auth] `RequireCanViewAsync` | [t-auth]; T-PLAN-05 | Geçti; canlı doğrulama 05.12.2026 |
| PLAN-NFR-01; §2 | Genel kayıt yetkisi (`moodle/course:viewparticipants`) | [n-auth] sahibi/danışmanı/yönetici dışı `403` | [t-auth]; T-PLAN-06 | Geçti; canlı doğrulama 05.12.2026 |
| ADV-FR-07; §1 | `public/enrol/self/lang/en/enrol_self.php:79` (ADV-BUG-04) | [n-service] `SuggestAlternativesAsync` | [t-service]; T-ADV-07 | Geçti; canlı doğrulama 05.12.2026 |

**YZ çalışma kaydı (07.12.2026):** Bu kayıt Claude Code ile hazırlandı; mevcut kaynak dosyalar (`PlanRecommendationService.cs`, `PlanAuthorization.cs`, `PlanEndpoints.cs`, test dosyaları) okunarak doğrulandı. Bu kayıt için `dotnet build` ve birim test paketi yeniden çalıştırıldı: **746/746 başarılı** (`PlanRecommendationServiceTests` 5, `PlanAuthorizationTests` 7 dahil, tek tek de doğrulandı), 0 hata.

[trace]: ../izlenebilirlik.md
[contracts]: ../ADV-Ortak-Sozlesmeler-v3.md
[adv-doc]: ADV.md
[n-service]: ../../src/Moodle.Application/Planning/PlanRecommendationService.cs
[n-auth]: ../../src/Moodle.Api/Planning/PlanAuthorization.cs
[n-endpoints]: ../../src/Moodle.Api/Planning/PlanEndpoints.cs
[t-service]: ../../tests/Moodle.UnitTests/PlanRecommendationServiceTests.cs
[t-auth]: ../../tests/Moodle.UnitTests/PlanAuthorizationTests.cs
