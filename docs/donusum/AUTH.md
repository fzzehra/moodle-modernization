# AUTH dönüşüm kaydı

**Tarih:** 05.12.2026 · **Sorumlu:** İrem Yavuz
**İnceleme tabanı:** Moodle 5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1` · Yeni sistem main, `3da13b12c41f4c73c65fd9e1df2b46e6ddcb96d4` (#71).

Ortak şablon henüz yayımlanmadığı için bu kayıt, Sinem'in [CRS dönüşüm kaydındaki](CRS.md) ve son WBS-4–7 iş dağılımındaki **Eskide / Yolu / Yenide / Kanıt** yapısını kullanır. Moodle dosya/satır referansları sabit revizyondan okunmuştur.

## Dönüşümün kapsamı

İşlevsel dönüşüm; giriş/çıkış, hesap durumu (askıya alınmış/silinmiş/kilitli), rol+bağlam+yetenek tabanlı yetkilendirme, zorunlu parola değişikliği ve oturum kalıcılığını kapsar. Moodle'da AUTH tek bir modül değildir — kimlik doğrulama eklentileri, oturum yönetimi ve `accesslib` rol-yetenek sistemi birlikte çalışır ([WBS-1 §4.1.1](../WBS-1-analiz.md#41-kimlik-ve-yetkilendirme-sinem)). Hangi iş kurallarının korunduğu (AUTH-BR-01–14) ve hangi davranışın yeni eklendiği (AUTH-NFR-03 adayı) [WBS-1 §4.1.4](../WBS-1-analiz.md) ve [§4.1.3](../WBS-1-analiz.md)'te ayrıca kayıtlıdır.

Teknoloji dönüşümünde Moodle'ın `moodlelib.php`/`accesslib.php` içindeki prosedürel giriş ve yetki kontrolü, ASP.NET Core Identity (`AddIdentityCore<AppUser>`) ve saf bir yetki motoru (`CapabilityRules`) ile yeniden kuruldu. Domain yalnızca çerçeveden bağımsız `SecurityEvent` günlük kaydını taşır; `AppUser` (Identity kullanıcısı) bilinçli olarak Infrastructure'da tutulur çünkü `IdentityUser<int>`'ten türemesi Domain'in çerçeveden bağımsızlık kuralını bozar ([WBS-3 §1.2](../WBS-3-gelistirme.md)). [WBS-2 §3.1](../WBS-2-tasarim.md)

## 1. Giriş, çıkış ve hesap durumu

### Eskide

`authenticate_user_login()` kullanıcı adı ve parolayı denetler, ilgili doğrulama eklentisini çağırır, hesabın silinmiş/askıya alınmış veya kilitli olduğunu kontrol eder ve başarısız denemeleri kaydeder. Başarılı doğrulamadan sonra `complete_user_login()` oturumu oluşturur, giriş zamanını günceller ve giriş olayını tetikler. `require_login()` korunan sayfalara erişimde oturum ve ders erişim koşullarını denetler, `moodlelib.php:2259`'daki çıkış akışı oturumu sonlandırır. [`moodlelib.php:3795`][m-authn] · [`moodlelib.php:4074`][m-complete] · [`moodlelib.php:2259`][m-logout]

### Yolu

AUTH-BR-01–05, 07 (giriş, oturum oluşturma, çıkış, başarısız giriş kaydı, erişim zorunluluğu) ve AUTH-BR-03 (hesap kilitleme) WBS-1 §4.1.4'te korunacak olarak sınıflandırıldı. Davranış birebir aktarıldı: yanlış parola ve askıya alınmış hesap **aynı genel hata mesajını** döner (bilgi sızdırmama, AUTH-NFR-01/02) — bu, gerçek Moodle'da da doğrulanan davranıştır (T-AUTH-04). `/logout` oturumsuz çağrıda da `204` döner (idempotent REST), Moodle'ın oturum olmadan çıkışı reddetmemesiyle tutarlıdır. Hesap kilitleme eşiği (5 deneme, 5 dakika) `authenticate_user_login()`'daki kilitleme kavramının ASP.NET Core Identity karşılığıdır. [WBS-3 §1.2](../WBS-3-gelistirme.md)

### Yenide

`AuthService.LoginAsync` kullanıcıyı `UserManager.FindByNameAsync` ile bulur, `Suspended`/`Deleted` ise reddeder, `SignInManager.PasswordSignInAsync(lockoutOnFailure: true)` ile doğrular. Kilitlenme eşiği `DependencyInjection.cs`'te (`Lockout.MaxFailedAccessAttempts=5`, `DefaultLockoutTimeSpan=5 dk`) yapılandırılır. `POST/GET /api/v1/auth/login, logout, session`, düz `GET /logout` (sayfa gezintisi) [`AuthEndpoints.cs`][endpoints] üzerinden sunulur; `Login.razor` giriş ekranıdır. Başarısız girişler `SecurityEvent` (çerçeveden bağımsız Domain varlığı) olarak kaydedilir. [AuthService][service] · [AppUser][appuser]

### Kanıt

AUTH-BR-01–05, 07 ve AUTH-FR-01, 04, 05, 06, 08 için eski sistem gözlemi T-AUTH-01, 04, 05, 06, 08'dir (`docs/izlenebilirlik.md`: hepsi "Geçti"). Yeni sistemde `AuthEndpointTests.Login_succeeds_and_session_reflects_it_until_logout`, `Suspended_account_is_rejected_with_the_same_generic_error`, `Wrong_password_and_unknown_username_return_the_same_generic_error`, `Account_locks_out_after_repeated_failed_attempts`, `Logout_is_idempotent_for_an_anonymous_caller` bu davranışları doğrular (gerçek PostgreSQL + gerçek HTTP çerezi). [İzlenebilirlik][trace] · [AuthEndpointTests][endpoint-tests]

## 2. Rol ve bağlam tabanlı yetkilendirme

### Eskide

`has_capability()` kullanıcının bağlam hiyerarşisindeki rollerini ve bu rollerin yetenek izinlerini değerlendirir; `CAP_PROHIBIT` gibi engelleyici izinler dikkate alınır. `require_capability()` yetki yoksa istisna fırlatır. `is_siteadmin()` site yöneticisi durumunu ayrıca kontrol eder. Yetki her zaman kullanıcı+bağlam ikilisine göre değerlendirilir, yalnızca role göre değil. [`accesslib.php:432`][m-hascap] · [`accesslib.php:872`][m-reqcap] · [`accesslib.php:702`][m-siteadmin]

### Yolu

AUTH-BR-08, 09, 12 (bağlama göre yetki, `CAP_PROHIBIT`, istisna ile durdurma) korunacak olarak işaretlendi. Ders bağlamlı rol için WBS-2 §3.1.2'nin önerdiği ayrı `CourseRoleAssignments` tablosu açılmadı — CRS (Sinem) zaten kendi `crs_enrolments.Role` alanını ürettiğinden, `IEnrolmentQuery`'ye tek bir salt okunur sorgu (`FindActiveRoleAsync`) eklendi; AUTH, CRS'nin **arayüzüne** bağlanır, uygulamasına değil (ortak kural, [WBS-3 §1.2](../WBS-3-gelistirme.md)). Moodle'daki düzenleme yetkisiz öğretmen (`teacher`) ile düzenleme yetkili öğretmen (`editingteacher`) ayrımı korundu: yalnızca `EditingTeacher` ders ayarlarını ve kayıtları yönetebilir.

### Yenide

`CapabilityRules.Evaluate(capability, systemRoles, courseRole)` — EF Core/HTTP'ye bağımlı olmayan saf bir anahtar+yetenek motoru — sistem rollerini (`SiteAdmin`/`Manager`) ve ders bağlamındaki rolü (CRS'den) birlikte değerlendirir. `AuthAccessPolicy.HasCapabilityAsync` gerçek `IAccessPolicy`'dir: askıya alınmış/silinmiş/parola değişikliği bekleyen kullanıcıyı önce eler, sonra `CapabilityRules`'a devreder. `GET /api/v1/auth/permissions` ucu mevcut kullanıcının yetkilerini döner. [CapabilityRules][caprules] · [AuthAccessPolicy][accesspolicy]

### Kanıt

AUTH-FR-02, 03, 07 ve AUTH-BR-08, 09, 12 için eski sistem gözlemi T-AUTH-02, 03, 07 (hepsi "Geçti"). Yeni sistemde 17 birim testi (`CapabilityRulesTests`, saf rol/bağlam/yetenek mantığı) ve `AuthEndpointTests.Protected_endpoints_reject_anonymous_requests`, `Permissions_reports_manager_only_capabilities_correctly` bu davranışı kapsar. [İzlenebilirlik][trace] · [CapabilityRulesTests][caprules-tests]

## 3. Zorunlu parola değişikliği

### Eskide

`complete_user_login()` zorunlu parola değişikliği koşulu varsa kullanıcıyı normal iş akışına devam ettirmeden parola değiştirme sürecine yönlendirir (AUTH-BR-06). [`moodlelib.php:4074`][m-complete]

### Yenide

`AuthService.RequiresPasswordChangeAsync`/`ChangePasswordAsync` (`UserManager.ChangePasswordAsync` üzerinden) ve `POST /api/v1/auth/change-password`. `PasswordChangeRequiredMiddleware`, değişikliği tamamlamamış bir kullanıcının `/api/v1/auth/*`, `/health` ve `/openapi.json` dışındaki **tüm** API uçlarını `403 password_change_required` ile reddeder — bazı uçlar (ör. kullanıcının kendi dosyaları) `IAccessPolicy` yerine yalnızca oturum kimliğine baktığı için yetki politikasındaki ret tek başına yetmiyordu, bu yüzden ayrı bir ara katman olarak eklendi. `Login.razor` zorunlu değişiklik durumunda `ChangePassword.razor`'a yönlendirir. [PasswordChangeRequiredMiddleware][middleware] · [AuthService][service]

### Kanıt

AUTH-FR-09 için eski sistem gözlemi T-AUTH-09 ("Geçti"). Yeni sistemde birim testi `AuthFr09ForcedPasswordTests` (`tests/Moodle.UnitTests/`), entegrasyon testleri `AuthEndpointTests.Change_password_requires_the_correct_current_password` ve `tests/Moodle.IntegrationTests/AuthFr09ForcedPasswordTests.cs` (29/29 başarılı, zorunlu değişiklik akışı için odaklı koşu). [İzlenebilirlik][trace]

## 4. Oturum kalıcılığı ve güvenlik (AUTH-NFR-03, aday)

### Eskide

Moodle'ın oturum çerezi kalıcıdır; kullanıcı anketinde (§3.4 tema 4, 3 öğrenci) "sürekli tekrar tekrar giriş yapmak" şikâyeti bağımsız olarak çıktı. Bu, **mevcut Moodle** deneyimine dair bir şikâyettir; yeni uygulamada doğrulanmış bir hata değildir — anket yeni sistemin davranışını sormaz. [WBS-1 §4.1.3][wbs1-auth]

### Yolu

İnceleme, yeni uygulamada aynı belirtiyi doğurabilecek iki yapılandırma eksiği buldu: (1) oturum çerezini şifreleyen Data Protection anahtarlarının konteyner yeniden oluşturulunca kaybolması, (2) parola değişikliğinin diğer oturumları sonlandırmaması. Bu bulgulara dayanan AUTH-NFR-03 (aday) gereksinimi WBS-1 §4.1.3'e eklendi; ekip onayı Sinem'in `sinem/auth-session-persistence` dalında (#56, merge 24.11.2026) alındı. [WBS-1 §4.1.3][wbs1-auth]

### Yenide

`DependencyInjection.cs`: çerez şifreleme anahtarları `DataProtection:KeysPath` (ör. Docker'da `/var/moodle-keys`, kalıcı birim) altında saklanır, böylece yeniden başlatma/yeniden oluşturma oturumu sonlandırmaz. `SecurityStampValidatorOptions.ValidationInterval = 30 dk`; `AuthService.ChangePasswordAsync` parolayı değiştiren oturumu `SignInManager.RefreshSignInAsync` ile yeniler, diğer oturumlar en geç bir sonraki 30 dakikalık doğrulamada reddedilir. Oturum çerezi kalıcı, 14 gün kayan süreli. `docker-compose.yml`'daki `modern-dp-keys` birimi ve `Dockerfile`'daki `/var/moodle-keys` (700 izinli) anahtar dizinini kalıcı kılar. [DependencyInjection.cs][di]

### Kanıt

AUTH-NFR-03 henüz **aday** statüsünde (yeni gereksinim, eski sistemde doğrudan karşılığı yok). Yeni sistemde birim testi `AuthSessionConfigurationTests` (4/4), entegrasyon testi `AuthSessionPersistenceTests` (5/5): kalıcı çerez süresi, aynı anahtar dizinini kullanan iki host arasında oturumun korunması, farklı dizinde reddedilmesi, parola değişikliği sonrası eski çerezin reddi ve değiştiren oturumun yenilenmesi. Tam entegrasyon regresyonu 508 testte 507 geçti (1 atlanan), 0 başarısız. [İzlenebilirlik][trace]

## 5. Aktarılan kullanıcılar için eski parola doğrulayıcı (ekip kararı: "Parolalar")

### Eskide

Moodle'ın çekirdek `hash_internal_user_password()` fonksiyonu (`public/lib/moodlelib.php`) PHP'nin `password_hash($password, PASSWORD_DEFAULT)`'ını çağırır; `PASSWORD_DEFAULT` PHP 5.5'ten (dolayısıyla Moodle 3.x'ten) beri bcrypt'tir (`$2y$` önekli, 60 karakter). Bu özet biçimi ASP.NET Core Identity'nin kendi (PBKDF2 tabanlı, base64) biçimiyle uyumsuzdur.

### Yolu

Ekip kararı: "Moodle'daki parola özetleri ASP.NET Identity biçimine uymuyor. Eski özeti tanıyan özel bir parola doğrulayıcı yazılacak: kullanıcı ilk girişte eski parolasıyla girer, doğrulayıcı `SuccessRehashNeeded` döndürür ve parola kendiliğinden yeni biçimle yeniden kaydedilir. Moodle'daki özetin biçimi (`$6$` mı, bcrypt mi) önce eski veritabanından kontrol edilecek." Bu oturumda gerçek Moodle veritabanına erişim yoktu (ayrı `moodle-docker` ortamı kurulu değildi); bu yüzden yalnızca bcrypt desteklendi, bu açıkça **doğrulanmamış bir varsayım** olarak kod ve bu kayıtta işaretlendi. Aktarım sırasında gerçek özetlerin öneki doğrulanmalı; `$6$` (glibc crypt) çıkarsa bu sınıfa ikinci bir dal eklenmesi gerekir — bu, Seray'ın veri aktarımı işiyle birlikte netleşecek bir açık nokta.

### Yenide

`MoodleLegacyPasswordHasher<TUser> : IPasswordHasher<TUser>` — `VerifyHashedPassword`, özet 60 karakter ve `$2a$`/`$2b$`/`$2y$` ile başlıyorsa (`IsLegacyMoodleBcryptHash`) `BCrypt.Net.BCrypt.Verify` ile doğrular, başarılıysa `PasswordVerificationResult.SuccessRehashNeeded` döner; aksi hâlde normal `PasswordHasher<TUser>`'a devreder. `HashPassword` her zaman Identity'nin kendi biçimini üretir (yeni kullanıcılar hiç bcrypt görmez). DI kaydı (`DependencyInjection.cs`) bilerek `AddIdentityCore<AppUser>(...)`'dan **önce** yapılır — Identity kendi varsayılanını `TryAddScoped` ile ekler, bu yüzden sonradan eklenen bir kayıt etkisiz kalırdı. `SuccessRehashNeeded` dönüşü `UserManager<AppUser>.CheckPasswordAsync`'in kendi içinde otomatik olarak işlenir; `AuthService.LoginAsync`'e hiçbir ek kod eklenmedi. [MoodleLegacyPasswordHasher.cs][password-hasher]

### Kanıt

Gereksinim kimliğine bağlı değil (ekip kararı, formal bir AUTH-FR/BR değil). **Yeni koşu:** 10 birim testi (`MoodleLegacyPasswordHasherTests`: doğru/yanlış eski parola, önek tanıma, zaten taşınmış özetin normal yoldan çalışması), 2 entegrasyon testi (`MoodleLegacyPasswordHasherIntegrationTests`, gerçek PostgreSQL + gerçek HTTP: `/api/v1/auth/login`'e doğrudan veritabanına yazılmış bir bcrypt özetiyle giriş yapılıyor, başarılı girişten sonra özetin artık bcrypt olmadığı ve aynı parolayla ikinci girişin hâlâ çalıştığı doğrulanıyor; yanlış parolayla özetin **değişmediği** ayrıca doğrulanıyor). WBS-5 bekliyor (gerçek Moodle veritabanı erişimi olmadığından eski sistemle doğrudan karşılaştırma yapılamadı).

## YZ kullanımı ve doğrulanabilir insan katkısı

WBS-3 §1.2, Claude Code (Claude Sonnet 5) kullanımını kaynak/gereksinim analizi, C# ve test üretimi, hata incelemesi için kaydeder: araştırma+kod yazımı ~35-40 dk, test çalıştırma/düzeltme döngüleri ~20 dk (19.11.2026). YZ'nin kendi düzelttikleri: eksik `using` ifadeleri, CRS/GRD'nin "auth_not_ready" varsayan 3 testi + 1 birim testi, test fixture'ında birincil anahtar çakışması, kilitlenme eşiği yanlış varsayımı, `/permissions`'ın CRS bağımlılığı. **Elle geliştirme yapılmadı**; karşılaştırma çifti (hesap durumu+başarısız giriş kaydı, ~65 satır) için COCOMO II tahmini kullanıldı (~29 adam-saat, A=2,94/E=1,0) — bu bir alt sınırdır, gerçek ölçüm değildir ([WBS-3 §3](../WBS-3-gelistirme.md)). İnsan (İrem) incelemesi: AUTH'un ilk teslimi Seray'ın kod inceleme sırasına girdi; AUTH-NFR-03 (oturum kalıcılığı) Sinem tarafından ayrı bir dalda (#56) geliştirildi ve kullanıcı tarafından bildirilen test sonuçlarıyla kayda geçti.

## WBS-5 karşılaştırma durumu

- **Eski sistem gözlemleri:** T-AUTH-01–10, Moodle 5.3.1'deki giriş, kilitlenme, yetki ve parola değişikliği senaryoları için referans sonuçlardır (hepsi "Geçti", [WBS-1 §4.1.10](../WBS-1-analiz.md)).
- **Yeni sistem kanıtı:** Yukarıdaki test sınıfları ve izlenebilirlikteki koşu kayıtları güncel main'deki kanıtlardır.
- **WBS-5 bekliyor:** Aynı örnek veri ve kabul ölçütleriyle iki sistemde eşleştirilmiş, ayrı bir WBS-5 koşucusu üzerinden çalıştırılmış karşılaştırma henüz yok (bağımsız doğrulama kuralı gereği bu, AUTH'u yazmayan birinin işidir — bkz. [izlenebilirlik][trace] AUTH-NFR-03 satırındaki "kullanıcı tarafından bildirilen" notu, henüz bağımsız değil).

**YZ çalışma kaydı (05.12.2026):** Claude Code (Claude Sonnet 5) ile mevcut `AuthService.cs`, `CapabilityRules.cs`, `AuthAccessPolicy.cs`, `PasswordChangeRequiredMiddleware.cs`, `DependencyInjection.cs` okunarak derlendi; `docs/WBS-1-analiz.md` §4.1 ve `docs/izlenebilirlik.md` AUTH satırlarıyla çapraz kontrol edildi. Bu belge hazırlanırken build veya test çalıştırılmadı (salt dokümantasyon). Ayrıntılı süre ölçülmedi.

**YZ çalışma kaydı (05.12.2026, takip — §5 eski parola doğrulayıcı):** Claude Code (Claude Sonnet 5) ile `MoodleLegacyPasswordHasher<TUser>` yazıldı, `BCrypt.Net-Next` 4.2.0 NuGet paketi eklendi, DI kaydının `AddIdentityCore`'dan önce gelmesi gerektiği (Identity'nin `TryAddScoped`'ı yüzünden) `UserManager`/`PasswordHasher<TUser>` kaynak kodu okunarak doğrulandı. 10 birim + 2 entegrasyon testi yazılıp çalıştırıldı (hepsi geçti); tüm paket (531 birim + AUTH entegrasyon alt kümesi 61) yeniden koşuldu, regresyon yok. İnsan incelemesi henüz tamamlanmadı.

[m-authn]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/moodlelib.php#L3795
[m-complete]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/moodlelib.php#L4074
[m-logout]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/moodlelib.php#L2259
[m-hascap]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/accesslib.php#L432
[m-reqcap]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/accesslib.php#L872
[m-siteadmin]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/accesslib.php#L702
[wbs1-auth]: ../WBS-1-analiz.md
[endpoints]: ../../src/Moodle.Api/Auth/AuthEndpoints.cs
[service]: ../../src/Moodle.Infrastructure/Auth/AuthService.cs
[appuser]: ../../src/Moodle.Infrastructure/Auth/AppUser.cs
[caprules]: ../../src/Moodle.Application/Auth/CapabilityRules.cs
[accesspolicy]: ../../src/Moodle.Infrastructure/Auth/AuthAccessPolicy.cs
[middleware]: ../../src/Moodle.Api/Auth/PasswordChangeRequiredMiddleware.cs
[di]: ../../src/Moodle.Infrastructure/DependencyInjection.cs
[trace]: ../izlenebilirlik.md
[endpoint-tests]: ../../tests/Moodle.IntegrationTests/AuthEndpointTests.cs
[caprules-tests]: ../../tests/Moodle.UnitTests/CapabilityRulesTests.cs
[password-hasher]: ../../src/Moodle.Infrastructure/Auth/MoodleLegacyPasswordHasher.cs
