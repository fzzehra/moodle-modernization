using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Assignments;
using Moodle.Application.Courses;
using Moodle.Application.Files;
using Moodle.Application.Seeding;
using Moodle.Infrastructure.Auth;
using Moodle.Infrastructure.Courses;
using Moodle.Infrastructure.Fakes;
using Moodle.Infrastructure.Files;
using Moodle.Infrastructure.Grading;
using Moodle.Infrastructure.Notifications;
using Moodle.Infrastructure.Persistence;

namespace Moodle.Infrastructure;

public static class DependencyInjection
{
    /// <summary>AUTH-NFR-03 (aday): güvenlik damgasının yeniden doğrulanma aralığı (Identity varsayılanı, açıkça sabitlendi).</summary>
    public static readonly TimeSpan SecurityStampValidationInterval = TimeSpan.FromMinutes(30);

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, bool useDevelopmentFakes = false)
        => services.AddInfrastructure(_ => useDevelopmentFakes);

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, Func<IServiceProvider, bool> useDevelopmentFakes)
    {
        // AUTH (İrem): gerçek kimlik ve yetki. Geliştirmede sahteler açıkça istenirse (Development:UseFakeIdentity)
        // diğer modüller AUTH'tan bağımsız denenebilir; aksi hâlde — Production dâhil — her zaman gerçek AUTH kullanılır.
        services.AddDbContext<AuthDbContext>(AuthDatabaseConfiguration.Configure);
        services.AddHttpContextAccessor();
        // Ekip kararı ("Parolalar"): aktarılmış kullanıcılar Moodle'ın eski parola özetiyle gelir. Bu kayıt
        // AddIdentityCore'dan ÖNCE yapılmalı — Identity kendi varsayılanını TryAddScoped ile ekler, bu yüzden
        // önceden eklenmiş bir kayıt varsa onu geçersiz kılmaz (AddIdentityCore'dan SONRA eklenen bir kayıt
        // ise etkisiz kalır, çünkü TryAdd zaten yer tutmuş olur).
        services.AddScoped<IPasswordHasher<AppUser>, MoodleLegacyPasswordHasher<AppUser>>();
        services.AddIdentityCore<AppUser>(options =>
        {
            // Örnek veri kuralı (ortam/ornek-veri.feature): şifre kullanıcı adıyla aynıdır (ör. "ogrenci1").
            // Bu yalnızca geliştirme/test fikstürü için bir kolaylıktır, üretim şifre politikası değildir.
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredLength = 4;
            options.User.RequireUniqueEmail = true;
            // AUTH-BR-03: etkin hesap kilitleme kuralları.
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            options.Lockout.AllowedForNewUsers = true;
        })
            .AddRoles<IdentityRole<int>>()
            .AddEntityFrameworkStores<AuthDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        // AUTH-NFR-03 (aday): oturum çerezini şifreleyen Data Protection anahtarları DataProtection:KeysPath
        // (ör. Docker'da DataProtection__KeysPath=/var/moodle-keys, kalıcı volume) altında saklanır; böylece konteyner
        // yeniden oluşturulunca oturumlar düşmez. Ayar yoksa çerçevenin varsayılan anahtar deposu kullanılır.
        // Linux'ta anahtarlar dosyada şifresiz durur; dizin yalnızca uygulama kullanıcısına açık olmalıdır (Dockerfile: 700).
        services.AddDataProtection().SetApplicationName("Moodle.Modernization");
        services.AddOptions<KeyManagementOptions>().Configure<IServiceProvider>((options, sp) =>
        {
            var path = sp.GetService<IConfiguration>()?["DataProtection:KeysPath"];
            if (!string.IsNullOrWhiteSpace(path))
                options.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(path),
                    sp.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance);
        });
        // AUTH-NFR-03 (aday): parola değişince güvenlik damgası değişir; bu kullanıcının diğer çerezleri en geç
        // ValidationInterval sonra yapılan ilk istekte reddedilir (anında değil). Parolayı değiştiren oturum
        // AuthService.ChangePasswordAsync içinde yenilenir.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = SecurityStampValidationInterval);

        services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddCookie(IdentityConstants.ApplicationScheme, options =>
            {
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromDays(14);
                options.SlidingExpiration = true; // Çerçeve varsayılanı; davranış değişmedi, açıkça yazıldı.
                options.Events.OnValidatePrincipal = SecurityStampValidator.ValidatePrincipalAsync;
                // Uçlar kendi 401/403'ünü ApiErrorMiddleware ile döner; çerez tabanlı 302 yönlendirmesi istenmez.
                options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
                options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
            })
            // SecurityStampValidator bir çerezi reddederken bu şemadan da çıkış yapar; AddIdentityCookies kullanılmadığı
            // için şema kayıtlı değildi ve ret yanıtı 500 oluyordu. İki adımlı doğrulama yoktur; şema yalnızca bu çağrı için kayıtlıdır.
            .AddCookie(IdentityConstants.TwoFactorRememberMeScheme);
        services.AddAuthorization();

        services.AddScoped<AuthService>();
        services.AddScoped<ICurrentUser>(sp => useDevelopmentFakes(sp) ? new FakeCurrentUser() : sp.GetRequiredService<AuthCurrentUser>());
        services.AddScoped<AuthCurrentUser>();
        services.AddScoped<IAccessPolicy>(sp => useDevelopmentFakes(sp) ? new FakeAccessPolicy() : sp.GetRequiredService<AuthAccessPolicy>());
        services.AddScoped<AuthAccessPolicy>();
        services.AddScoped<ISeedContributor, AuthSeedContributor>();
        services.AddScoped<ISeedContributor, ConfiguredSiteAdminSeedContributor>();   // AUTH örnek verisi: kullanıcılar ve sistem rolleri

        services.AddDbContext<CrsDbContext>(CrsDatabaseConfiguration.Configure);
        services.AddScoped<CrsService>();
        services.AddScoped<ICourseDirectory>(sp => sp.GetRequiredService<CrsService>());
        services.AddScoped<IEnrolmentQuery>(sp => sp.GetRequiredService<CrsService>());
        services.AddScoped<ICourseTeacherQuery>(sp => sp.GetRequiredService<CrsService>());
        services.AddScoped<IAssignmentLearnerQuery>(sp => sp.GetRequiredService<CrsService>());

        // PLAN: İrem (WBS-4). Müfredat girdisi CRS'nin gerçek ICourseCatalogQuery'sindendir. ADV henüz
        // yazılmadığından (Sinem/Fatma Zehra, WBS-4) IPrerequisiteQuery/ICapacityQuery/IAdvisorAssignmentQuery
        // şimdilik sahte gerçeklemeyle karşılanır — tıpkı CRS hazır olmadan önce IEnrolmentQuery'nin
        // FakeEnrolmentQuery ile karşılanması gibi. ADV'nin gerçek servisi bağlanınca bu üç kayıt ona
        // yönlendirilecektir; tüketiciler (PlanRecommendationService) zaten arayüze bağlıdır.
        services.AddScoped<ICourseCatalogQuery>(sp => sp.GetRequiredService<CrsService>());
        // Zehra/Sinem'in K4 görüşü (05.12.2026): ADV'nin gerçek sınıfı yokken bu üç kayıt koşulsuz Fake'ti;
        // bu da üretimde (useDevelopmentFakes=false) PLAN'ın gerçek kullanıcılara sahte veri sunması
        // demekti. Diğer Fake/gerçek çiftleriyle (ICurrentUser, IAccessPolicy, IFileService) aynı desene
        // getirildi: üretimde ADV'nin gerçek servisi bağlanana kadar PLAN açıkça başarısız olur.
        // ADV 1 (Sinem): üretimde gerçek ADV servisleri; geliştirme sahteleri açıkken sahte veri (sessiz düşüş yok).
        services.AddScoped<PrerequisiteVisibility>();
        services.AddScoped<IPrerequisiteQuery>(sp => useDevelopmentFakes(sp)
            ? new FakePrerequisiteQuery(sp.GetRequiredService<FakePrerequisiteState>(), sp.GetRequiredService<FakeAdvisingState>())
            : ActivatorUtilities.CreateInstance<Moodle.Infrastructure.Advising.AdvPrerequisiteQuery>(sp));
        services.AddScoped<ICapacityQuery>(sp => useDevelopmentFakes(sp) ? new FakeCapacityQuery()
            : ActivatorUtilities.CreateInstance<Moodle.Infrastructure.Advising.AdvCapacityQuery>(sp));
        services.AddScoped<IAdvisorAssignmentQuery>(sp => useDevelopmentFakes(sp) ? new FakeAdvisorAssignmentQuery()
            : ActivatorUtilities.CreateInstance<Moodle.Infrastructure.Advising.AdvAdvisorAssignmentQuery>(sp));
        // ADV iskeleti (Sinem, docs/ADV-Ortak-Sozlesmeler-v3.md §3): kayıt komutu ve ADV servislerinin bellek içi
        // sahteleri yalnızca geliştirme sahteleri açıkken çözülür. Gerçek gerçeklemeler (CRS komutu, ADV 1, ADV 2)
        // bu aşamada yoktur; sahteler kapalıyken bu arayüzleri istemek açık bir hata verir, sahte asla devreye girmez.
        // useDevelopmentFakes yalnızca Development/Testing ortamında açıkça istenirse true olur (DevelopmentConfiguration).
        // ADV kalıcılığı (K6). Gerçek servisler sonraki aşamada bu bağlamı ve AdvCourseCapacityLock'u (K1) kullanır.
        services.AddDbContext<Moodle.Infrastructure.Advising.AdvDbContext>(
            Moodle.Infrastructure.Advising.AdvDatabaseConfiguration.Configure);
        // K1: ADV kontenjan kapısı. Aynı veritabanı şartını kapı her çağrıda bağlantı dizeleri üzerinden doğrular.
        services.AddScoped<IStudentCapacityGate, Moodle.Infrastructure.Advising.AdvStudentCapacityGate>();
        // ADV 1 yönetimi (Sinem): kontenjan ve danışman onayı ayarı; aynı ADV kilidi (K1). Sahtesi yok: API, AUTH yer
        // tutucularıyla açılmaz (AdvAuthorization).
        services.AddScoped<ICourseAdvisingSettingsService, Moodle.Infrastructure.Advising.AdvCourseAdvisingSettingsService>();
        services.AddScoped<ICompletionManagementService>(sp => useDevelopmentFakes(sp)
            ? ActivatorUtilities.CreateInstance<FakeCompletionManagementService>(sp)
            : ActivatorUtilities.CreateInstance<Moodle.Infrastructure.Advising.AdvCompletionManagementService>(sp));
        services.AddSingleton<FakeAdvisingState>();
        // ADV 1 ön koşul yönetimi (Sinem): grafik kilidi → K1 → yaşam döngüsü. Sahte, sahte ön koşul sorgusuyla aynı
        // bellek içi kuralları paylaşır.
        services.AddSingleton<FakePrerequisiteState>();
        services.AddScoped<IPrerequisiteManagementService>(sp => useDevelopmentFakes(sp)
            ? ActivatorUtilities.CreateInstance<FakePrerequisiteManagementService>(sp)
            : ActivatorUtilities.CreateInstance<Moodle.Infrastructure.Advising.AdvPrerequisiteManagementService>(sp));
        // Gerçek CRS komutu; geliştirme sahteleri açıkken sahte ADV servisleriyle aynı bellek içi durumu paylaşan sahte.
        services.AddScoped<ICourseEnrolmentCommand>(sp => useDevelopmentFakes(sp)
            ? ActivatorUtilities.CreateInstance<FakeCourseEnrolmentCommand>(sp)
            : ActivatorUtilities.CreateInstance<CrsCourseEnrolmentCommand>(sp));
        services.AddScoped<IEnrolmentRequestService>(sp => useDevelopmentFakes(sp)
            ? ActivatorUtilities.CreateInstance<FakeEnrolmentRequestService>(sp)
            : ActivatorUtilities.CreateInstance<Moodle.Infrastructure.Advising.AdvEnrolmentRequestService>(sp));
        // ADV 2 (Fatma Zehra): gerçek danışman kararı; geliştirme sahteleri açıkken sahte (sessiz düşüş yok).
        services.AddScoped<IAdvisorDecisionService>(sp => useDevelopmentFakes(sp)
            ? ActivatorUtilities.CreateInstance<FakeAdvisorDecisionService>(sp)
            : ActivatorUtilities.CreateInstance<Moodle.Infrastructure.Advising.AdvAdvisorDecisionService>(sp));
        // Gösterim için toplu kullanıcı adı (Fatma Zehra): AUTH kullanıcı tablosunu salt okur.
        services.AddScoped<IUserNameQuery>(sp => useDevelopmentFakes(sp) ? new FakeUserNameQuery()
            : ActivatorUtilities.CreateInstance<Moodle.Infrastructure.Grading.GrdUserNameQuery>(sp));
        // CRS-FR-11 / CRS-NFR-06: Crs:BackgroundDeletion:Enabled (varsayılan false) / PollIntervalMilliseconds / MaxAttempts.
        services.AddSingleton(sp => CrsBackgroundDeletionOptions.FromConfiguration(sp.GetRequiredService<IConfiguration>()));
        services.AddScoped<ICourseDeletionGuard, Moodle.Infrastructure.Advising.AdvCourseDeletionGuard>();
        services.AddScoped<CrsCourseDeletionJobs>();
        services.AddScoped<CrsCourseDeletionProcessor>();
        services.AddHostedService<CrsCourseDeletionWorker>();
        // CRS-FR-05 / NFR-02 / FR-10: diğer modüller ICrsEventExtension kaydederek course.deleted vb. olayları alır.
        services.AddScoped<CrsEventExtensionPipeline>();
        services.AddScoped<CrsEventDispatcher>();
        services.AddHostedService<CrsEventDispatchWorker>();
        // FILE: course.deleted olayında ders dosyalarını çöpe taşır (Seray). ASG ve GRD kendi uzantılarını aynı şekilde kaydeder.
        services.AddScoped<ICrsEventExtension, FileCourseDeletedExtension>();
        services.AddScoped<ICrsEventExtension, Moodle.Infrastructure.Advising.AdvCourseDeletedExtension>();

        // Real CRS data must never inherit the synthetic evaluator-2/learner-3..5 grants.
        services.AddScoped<ISubmissionAccessPolicy, Moodle.Infrastructure.Assignments.AssignmentSubmissionAccessPolicy>();
        // CRS has no section model yet; do not infer ownership from synthetic IDs.
        services.AddScoped<CourseSectionService>();
        services.AddScoped<ICourseSectionQuery>(sp => sp.GetRequiredService<CourseSectionService>());
        services.AddScoped<IAssignmentQuery, AssignmentQuery>();
        services.AddScoped<IAssignmentStore, AssignmentStore>();
        services.AddScoped<Moodle.Infrastructure.Assignments.AssignmentFileWriteScope>();
        services.AddScoped<IFilePolicy, Moodle.Infrastructure.Assignments.AssignmentFilePolicy>();
        services.AddScoped<AssignmentService>();
        services.AddScoped<ICrsEventExtension, Moodle.Infrastructure.Assignments.AsgCourseDeletedExtension>();
        services.AddScoped<ICrsEventExtension, Moodle.Infrastructure.Grading.GrdCourseDeletedExtension>();
        services.AddSingleton(TimeProvider.System);

        // GRD: Fatma Zehra. TimeProvider yukarıda (ASG) kaydedilir; GRD gizleme ve kilit hesaplarında onu kullanır.
        services.AddDbContext<GrdDbContext>(GrdDatabaseConfiguration.Configure);
        services.AddScoped<GrdService>();
        // T-GRD-03 (Sinem): ödev kalemini idempotent açan ortak arayüz. AssignmentStore yeni ödevin kalemini aynı
        // transaction'da bununla açar; ASG ve GRD aynı veritabanını göstermelidir (aksi hâlde ödev oluşturma 503).
        services.AddScoped<GrdItemProvisioner>();
        services.AddScoped<IGradeItemProvisioner>(sp => sp.GetRequiredService<GrdItemProvisioner>());
        // T-GRD-03: eksik ödev kalemlerini tamamlayan idempotent backfill; aktarım adımı grd.item_backfill de bunu çağırır.
        services.AddScoped<GrdItemBackfill>();

        // FILE: Seray (altyapı), İrem, Aslı Ceren, Fatma Zehra. Gerçek gerçeklemeler hazır olunca sahteler silinir.
        services.AddDbContext<FilesDbContext>(FilesDatabaseConfiguration.Configure);
        services.AddScoped<IFilePolicyRegistry, FilePolicyRegistry>();      // modüller IFilePolicy kaydeder; kayıtsız bileşende erişim reddedilir
        services.AddScoped<IFilePolicy, UserFilePolicy>();                  // İrem: taslak ve özel dosyalar yalnızca sahibine (component="user")
        // İçerik deposu: gerçek yerel disk gerçeklemesi (Seray, FILES_ROOT). Dosya servisi: geliştirmede açık istekle sahte.
        services.AddSingleton(FileStoreOptions.FromEnvironment());
        services.AddSingleton<IFileStore, LocalDiskFileStore>();
        services.AddScoped<FileConsistencyChecker>();
        services.AddSingleton(sp => sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()
            .GetSection("FileUpload").Get<UploadLimits>() ?? new UploadLimits());
        services.AddSingleton(sp => sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()
            .GetSection("ClamAv").Get<ClamAvOptions>() ?? new ClamAvOptions());
        services.AddSingleton<IVirusScanner, ClamAvVirusScanner>();
        services.AddScoped<DraftUploadService>();
        services.AddScoped<FileService>();                                  // İrem: gerçek dosya servisi (FR-02, 03, 04, 05, 09)
        services.AddScoped<IFileService>(sp => useDevelopmentFakes(sp)
            ? new FakeFileService(sp.GetRequiredService<IFileStore>()) : sp.GetRequiredService<FileService>());
        services.AddScoped<IFileTrashService, FileTrashService>();          // Seray: çöp kutusu ve geri yükleme (WBS-4 §6; WBS-2 §3.6.4, Y sınıfı, öncelik C)
        // Fatma Zehra: temizlik görevi (FILE-FR-12). Files:CleanupEnabled / Files:CleanupIntervalMinutes.
        services.AddScoped<IFileMaintenance, FileMaintenanceService>();
        services.AddSingleton(sp => FileCleanupOptions.FromConfiguration(sp.GetRequiredService<IConfiguration>()));
        services.AddHostedService<FileCleanupWorker>();
        // Fatma Zehra: yönetici dosya ayarları ve ders dosyaları (FILE-FR-13, component="course").
        services.AddScoped<IFileSettingsService, FileSettingsService>();
        services.AddScoped<ISiteAdminQuery, IdentitySiteAdminQuery>();
        services.AddScoped<IFilePolicy, CourseFilePolicy>();
        // Örnek dosyaların virüs taraması için ClamAV'ı bekleme süresi (Seed:ScannerWaitSeconds, varsayılan 60).
        services.AddSingleton(sp => SeedScannerWait.FromConfiguration(sp.GetRequiredService<IConfiguration>()));
        services.AddScoped<ISeedContributor, CourseFilesSeedContributor>(); // SENG101 ders dosyası, CRS'den sonra (Order 31)

        // Ortak olaylar (Seray, docs/NTF-Ortak-Olay-Sozlesmesi.md): modüller IDomainEventPublisher ile kendi transaction'ında yayınlar;
        // dinleyiciler IDomainEventHandler kaydeder.
        services.AddDbContext<Moodle.Infrastructure.Events.EventsDbContext>(Moodle.Infrastructure.Events.EventsDatabaseConfiguration.Configure);
        services.AddScoped<Moodle.Application.Events.IDomainEventPublisher, Moodle.Infrastructure.Events.DomainEventPublisher>();
        services.AddScoped<Moodle.Infrastructure.Events.DomainEventDispatcher>();
        services.AddHostedService<Moodle.Infrastructure.Events.DomainEventDispatchWorker>();
        // NTF (Seray): ortak olayları dinleyen ayrı modül. Diğer modüller ona doğrudan bağlanmaz.
        services.AddNotifications();

        // Örnek veri yükleyici (Seray). Modüller ISeedContributor kaydederek kendi tablolarına veri yükler.
        services.AddScoped<SeedRunner>();
        services.AddScoped<ISeedContributor, Moodle.Infrastructure.Assignments.AsgSampleSeedContributor>();
        services.AddScoped<ISeedContributor, CrsSeedContributor>();   // CRS örnek verisi
        services.AddScoped<ISeedContributor, Moodle.Infrastructure.Advising.AdvSampleSeedContributor>();
        services.AddScoped<ISeedContributor, FilesSeedContributor>(); // FILE örnek verisi (İrem)
        return services;
    }
}
