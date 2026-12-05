# WBS-4: Yeni Fonksiyonların Geliştirilmesi

Ortak iskelet (bu dosyanın tüm bölüm başlıkları, karşılaştırmalı test çatısı) Fatma Zehra'nın ilk PR'ında
gelecek (bkz. WBS-4-7-is-bolumu). Bu bölüm yalnızca İrem'in kendi kapsamını içerir; diğer bölümler
kendi sahipleri tarafından eklenir.

## PLAN modülü, alternatif ders önerisi ve Moodle parola doğrulayıcı (İrem)

**Kapsam:** PLAN-FR-01–05, PLAN-NFR-01, ADV-FR-07 (WBS-1 §5.5, §4.3.9).

### Yazılanlar

| Katman | Dosyalar |
| --- | --- |
| Arayüzler (ADV henüz yok, sahte ile karşılanır) | `src/Moodle.Application/Abstractions/IPrerequisiteQuery.cs`, `ICapacityQuery.cs`, `IAdvisorAssignmentQuery.cs`, `ICourseCatalogQuery.cs` (gerçek: CRS'nin `CrsService`'i) |
| Sahte gerçeklemeler | `src/Moodle.Infrastructure/Fakes/FakePrerequisiteQuery.cs`, `FakeCapacityQuery.cs`, `FakeAdvisorAssignmentQuery.cs`, `FakeCourseCatalogQuery.cs` (yalnızca testlerde) |
| Öneri motoru | `src/Moodle.Application/Planning/PlanRecommendationService.cs` — `BuildPlanAsync` (PLAN-FR-01–04), `SuggestAlternativesAsync` (ADV-FR-07) |
| API | `src/Moodle.Api/Planning/PlanEndpoints.cs` (`GET /students/me/plan`, `GET /students/me/plan/alternatives/{id}`, `GET /students/{studentId}/plan`), `PlanAuthorization.cs` (PLAN-NFR-01, PLAN-FR-05) |
| Sayfa | `src/Moodle.Web/Pages/Plan.razor` (kendi planım), `AdvisorPlan.razor` (danışman salt okunur), `src/Moodle.Web/Plan/` (API client, page base, bileşenler) |
| Yetki | `src/Moodle.Application/Auth/CapabilityRules.cs`'e `plan.viewall` eklendi (site yöneticisi her öğrencinin planını görebilir) |

**Testler:** 5 birim testi (`PlanRecommendationServiceTests`, saf öneri motoru), 7 birim testi (`PlanAuthorizationTests`, sahip/danışman/yönetici/yabancı/anonim dallanması). Gerçek çalışan sitede (`localhost:8080`) `curl` ile uçtan uca doğrulandı: `ogrenci1` (SENG101 tamamlanmış) → SENG201 önerildi, CENG301 engellendi; `danisman1` kendi öğrencisinin (#6) planını görebildi, atanmadığı öğrencinin (#8) planında 403 aldı; `ogrenci2` başka öğrencinin planında 403 aldı.

### Tasarım kararları ve belgeden sapmalar

- **PLAN'ın kendi veritabanı tablosu yok.** PLAN-FR-01–04'ün hepsi "şu an hesapla ve göster" türünden; kalıcı durum gerektiren bir gereksinim yok. Saf bir hesaplama servisi olarak tasarlandı (CapabilityRules.cs'teki gibi: EF Core/HTTP'ye bağımlı değil, doğrudan birim test edilir).
- **ADV henüz yazılmadığından (Sinem/Fatma Zehra, bu WBS-4 dağılımında ayrı görevler) `IPrerequisiteQuery`/`ICapacityQuery`/`IAdvisorAssignmentQuery` geçici olarak sahte gerçeklemeyle karşılandı** — tıpkı CRS hazır olmadan önce `IEnrolmentQuery`'nin `FakeEnrolmentQuery` ile karşılanması gibi (bkz. WBS-3 §1.2). Sahteler örnek veri setindeki gerçek kimliklerle tutarlı (SENG101=1→SENG201=2→CENG301=3 zinciri, `ogrenci1`=6 SENG101'i tamamlamış, `danisman1`=5 `ogrenci1`/`ogrenci2`'nin (6/7) danışmanı). ADV'nin gerçek servisi bağlanınca yalnızca `DependencyInjection.cs`'teki üç kayıt değişecek, `PlanRecommendationService` değişmeyecek.
- **`IPrerequisiteQuery`/`ICapacityQuery` Sinem'in yayımladığı `docs/ADV-Ortak-Sozlesmeler-v3.md` §5.1/§5.2 sözleşmesiyle birebir hizalandı** (PR #72, main `2ccf485`). İlk taslağımda basit bir `string Kind`/`bool IsFullAsync` kullanmıştım; Sinem'in yayımladığı gerçek şekil (`PrerequisiteEvaluation.EvaluateAsync`, `CourseCapacityInfo`) kabul edilip `PlanRecommendationService` buna göre yeniden yazıldı — artık ön şart tatmin mantığını kendisi yorumlamıyor, ADV'nin `EvaluateAsync`'ine devrediyor. Sözleşmenin gerektirdiği tek Domain tipi (`Moodle.Domain.Advising.PrerequisiteKind` enum'u) minimal şekilde eklendi; diğer dört ADV varlığı ve migration Sinem'in iskelet PR'ının kapsamında kalır, buraya eklenmedi.
- **K-4/U-6 (ADV yetkisinin `CapabilityRules`'a nereye ekleneceği) — açık bırakıldı, erken karar verilmedi.** `plan.viewall` yalnızca PLAN'a özgü, danışman rolünden bağımsız bir site-yöneticisi yeteneğidir. "Danışman" rolünün kendisi ve ona ait karar/onay yetenekleri (ADV-FR-04/05) iş bölümünde Fatma Zehra'nın ADV 2 görevine yazılı; o rol modeli netleşmeden `CapabilityRules`'a ADV'ye özgü bir yetenek eklemek erken olur ve muhtemelen Fatma Zehra'nın kararıyla çakışır. Öneri: K-4'e ekip cevabı, Fatma Zehra'nın ADV 2 PR'ında (danışman rolünü tanımladığı yerde) verilsin.
- **`IAdvisorAssignmentQuery` (danışman ataması sorgusu) Sinem'in 5 sözleşmesinde yoktur**, çünkü "öğrencinin aktif danışmanı kim" sorusu onun listesindeki hiçbir arayüzün kapsamında değil (`IAdvisorDecisionService` yalnızca bekleyen talepleri/kararları yönetir). PLAN-FR-05 için bu sorguya ihtiyaç olduğundan kendi küçük arayüzüm olarak bırakıldı; ADV gerçek `AdvisorAssignment` varlığını (§4) sunduğunda bu arayüzün gerçek gerçeklemesi oraya bağlanabilir ya da ekip bunu 6. ortak arayüz olarak ADV'nin kendi listesine eklemeyi tercih edebilir — ekibe açık bir not olarak bırakılıyor.
- **`ICourseCatalogQuery` CRS'ye eklendi (`CrsService.ListAllAsync`), sahte değil.** CRS zaten gerçek olduğundan (`IEnrolmentQuery`'nin basitleştirilmiş kaydıyla aynı gerekçe) müfredat verisi doğrudan CRS'den okunur.
- **PLAN'ın yetkilendirmesi genel `CapabilityRules`/`ContextRef.ForCourse` ders modelini kullanmaz.** PLAN'ın doğal bağlamı bir öğrencidir, ders değil; `ContextRef.ForCourse`'un karşılığı olan bir "öğrenci bağlamı" yetki motoru yoktu. Bunun yerine `PlanAuthorization` kendi dar kuralını uygular: sahibi, atanmış danışmanı (ADV verisi) veya `plan.viewall` yetkisine sahip site yöneticisi. `plan.viewall`, `CapabilityRules`'a eklenen tek yeni (site düzeyi, yalnızca yönetici) yetenektir; danışman erişimi `CapabilityRules`'tan değil doğrudan `IAdvisorAssignmentQuery`'den gelir.
- **Tamamlanmış bir ders hiçbir listede görünmez** (ne önerilir ne engellenir) — PLAN-FR-01/02/03'ün hiçbiri bunu açıkça ele almadığından, "bu ders önerilmeli mi" sorusunun tamamlanmış bir ders için anlamsız olduğu kabul edildi.
- **ADV-FR-07 (alternatif ders önerisi) ayrı bir öneri mantığı icat etmedi** — PLAN'ın zaten hesapladığı önerilen listeden, reddedilen dersi çıkararak döner (WBS-1 §5.4'teki "PLAN ile ortak kısıt sözlüğü" notuyla tutarlı).

### Yapay zekâ kaydı

**Model ve sürüm:** Claude Code (Claude Sonnet 5).
**Kullanılan adım(lar):** Kodun anlaşılması (GRD'nin my-grades/authorization/API-client deseni, CRS'nin ICourseDirectory/IEnrolmentQuery deseni), gereksinim eşleştirmesi (WBS-1 §5.5, §4.3.9), hedef dilde kod üretme, test senaryosu üretme.
**Verilen bağlam:** WBS-1 §5 (PLAN), §4.3 (ADV), WBS-2 §3.3 (ADV veri/API tasarımı, İrem'in kendi önceki tasarımı), mevcut `GrdEndpoints.cs`/`GrdAuthorization.cs`/`GrdService.cs`/`MyGrades.razor`/`GrdApiClient.cs`/`GrdPageBase.cs` (desen), `CrsService.cs`, `DependencyInjection.cs`'teki Fake/DI deseni.
**Yapılan iş:** 4 yeni arayüz + 4 sahte gerçekleme, `CrsService`'e `ICourseCatalogQuery` eklenmesi, öneri motoru, API+yetki, Blazor sayfaları, 12 birim testi; tamamı tek oturumda üretildi.
**Yapılan düzeltmeler:** İlk kapasite testinde (`Full_course_is_flagged_full_instead_of_recommended`) `AlwaysFullCapacity` sahtesinin TÜM dersleri dolu saydığı unutulup yalnızca tek bir "dolu" ders beklenmişti; test, CENG301'in zaten hard ön şart yüzünden engellendiğini de hesaba katacak şekilde düzeltildi. İlk `PlanRecommendationServiceTests` taslağında kullanılmayan/derlenmeyen bir yardımcı arayüz (`ICapacityQueryOverride`) kalmıştı, temizlendi.
**İnsan incelemesi:** Henüz tamamlanmadı (bu PR'ın kod incelemesi sırada diğer ekip üyelerine düşüyor, döngüsel kural: Seray → İrem → Sinem → Aslı Ceren → Fatma Zehra → Seray).
**Harcanan süre:** Ayrıntılı ölçülmedi.
**Kanıt:** 521 birim + 510 entegrasyon testi (tüm paket) yeşil; canlı sistemde (`localhost:8080`) `curl` ile uçtan uca doğrulama (yukarıda).

**Takip (05.12.2026, aynı gün): ADV sözleşme hizalaması.** PLAN ilk kez main'e birleştirildikten kısa süre sonra Sinem'in `docs/ADV-Ortak-Sozlesmeler-v3.md` (PR #72) push'landığı fark edildi — benim `IPrerequisiteQuery`/`ICapacityQuery` taslağım onun yayımladığı gerçek sözleşmeden farklıydı. Kullanıcıyla (İrem) birlikte karar verildi: hemen hizala. `IPrerequisiteQuery`/`ICapacityQuery`/ilgili Fake'ler Sinem'in §5.1/§5.2'siyle birebir değiştirildi, `PlanRecommendationService` ADV'nin `EvaluateAsync`'ine devredecek şekilde sadeleştirildi, `PlanRecommendationServiceTests`'teki iki yardımcı test sahtesi yeni arayüze uyarlandı. Tüm testler (521 birim) tekrar yeşil. K-4/U-6 ve `IAdvisorAssignmentQuery` boşluğu yukarıdaki "Tasarım kararları" bölümünde ekibe açık not olarak bırakıldı. **Kanıt:** dal `irem/wbs4-plan-adv-contracts-alignment`.
