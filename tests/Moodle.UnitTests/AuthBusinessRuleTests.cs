using System.Data.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moodle.Application.Abstractions;
using Moodle.Application.Auth;
using Moodle.Domain.Auth;
using Moodle.Infrastructure;
using Moodle.Infrastructure.Auth;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): WBS-1 §4.1.4 AUTH iş kuralları AUTH-BR-02, 03, 04, 05, 10, 13 ve 14'ün üretim
/// kodundaki karşılıkları (WBS-1 §9.4 izlenebilirlik eksiği). Veritabanı bağlantısı açılmaz:
/// <see cref="AuthService"/> güvenlik olaylarını EF Core değişiklik izleyicisinden okunur,
/// Identity yöneticileri test ikizleridir. Gerçek oturum çerezi ve PostgreSQL yazımı <c>AuthSecurityEventPostgresTests</c> ve
/// <c>AuthEndpointTests</c> (entegrasyon) kapsamındadır.
/// </summary>
public sealed class AuthBusinessRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    // ---------------------------------------------------------------- AUTH-BR-02

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task AUTH_BR_02_Suspended_or_deleted_user_with_an_open_session_gets_no_capability(bool suspended, bool deleted)
    {
        // Hesap oturum açıkken askıya alınsa veya silinse de ders rolü yetki vermez.
        var policy = PolicyFor(new AppUser { Id = 9, UserName = "ogrenci1", Suspended = suspended, Deleted = deleted }, [],
            new Enrolments { [(9, 2)] = CapabilityRules.EditingTeacher });

        Assert.False(await policy.HasCapabilityAsync(9, "course.update", ContextRef.ForCourse(2)));
        Assert.False(await policy.HasCapabilityAsync(9, "grade.view", ContextRef.ForCourse(2)));
    }

    // ---------------------------------------------------------------- AUTH-BR-03

    [Fact]
    public void AUTH_BR_03_Account_lockout_is_enabled_with_the_configured_threshold()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(configuration);
        services.AddInfrastructure();
        using var provider = services.BuildServiceProvider();

        var lockout = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<IdentityOptions>>().Value.Lockout;

        Assert.True(lockout.AllowedForNewUsers);
        Assert.Equal(5, lockout.MaxFailedAccessAttempts);
        Assert.Equal(TimeSpan.FromMinutes(5), lockout.DefaultLockoutTimeSpan);
    }

    // ---------------------------------------------------------------- AUTH-BR-04

    [Fact]
    public async Task AUTH_BR_04_Unknown_username_records_a_failed_attempt_without_user_id()
    {
        var h = new Harness();

        var result = await h.Service.LoginAsync("yok-boyle-biri", "parola");

        Assert.Equal(LoginOutcome.InvalidCredentials, result.Outcome);
        var e = Assert.Single(h.RecordedEvents());
        Assert.Equal(SecurityEventType.LoginFailed, e.EventType);
        Assert.Null(e.UserId);
        Assert.Equal("yok-boyle-biri", e.AttemptedUsername);
        Assert.Equal(Now, e.OccurredAt);
        Assert.Empty(h.SignIn.Calls);
    }

    [Fact]
    public async Task AUTH_BR_04_Wrong_password_records_a_failed_attempt_and_counts_towards_lockout()
    {
        var h = new Harness(new AppUser { Id = 7, UserName = "ogrenci1" });
        h.SignIn.Result = SignInResult.Failed;

        var result = await h.Service.LoginAsync("ogrenci1", "yanlis");

        Assert.Equal(LoginOutcome.InvalidCredentials, result.Outcome);
        var e = Assert.Single(h.RecordedEvents());
        Assert.Equal(SecurityEventType.LoginFailed, e.EventType);
        Assert.Equal(7, e.UserId);
        // Başarısız deneme Identity'nin kilitlenme sayacına yazılır (lockoutOnFailure).
        Assert.True(Assert.Single(h.SignIn.Calls).LockoutOnFailure);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task AUTH_BR_04_Suspended_or_deleted_account_records_a_failed_attempt_without_checking_the_password(
        bool suspended, bool deleted)
    {
        var h = new Harness(new AppUser { Id = 7, UserName = "ogrenci10", Suspended = suspended, Deleted = deleted });

        var result = await h.Service.LoginAsync("ogrenci10", "dogru-parola");

        Assert.Equal(LoginOutcome.InvalidCredentials, result.Outcome);
        var e = Assert.Single(h.RecordedEvents());
        Assert.Equal(SecurityEventType.LoginFailed, e.EventType);
        Assert.Equal(7, e.UserId);
        Assert.Empty(h.SignIn.Calls);
    }

    [Fact]
    public async Task AUTH_BR_04_Attempt_on_a_locked_account_is_recorded_separately()
    {
        var h = new Harness(new AppUser { Id = 7, UserName = "ogrenci10" });
        h.SignIn.Result = SignInResult.LockedOut;

        var result = await h.Service.LoginAsync("ogrenci10", "parola");

        Assert.Equal(LoginOutcome.LockedOut, result.Outcome);
        Assert.Equal(SecurityEventType.LoginRejectedLockedOut, Assert.Single(h.RecordedEvents()).EventType);
    }

    // ---------------------------------------------------------------- AUTH-BR-05

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AUTH_BR_05_Successful_login_creates_a_persistent_session_and_records_the_login(bool requiresChange)
    {
        var h = new Harness(new AppUser { Id = 7, UserName = "ogrenci1", RequirePasswordChange = requiresChange });
        h.SignIn.Result = SignInResult.Success;

        var result = await h.Service.LoginAsync("ogrenci1", "parola1234");

        Assert.Equal(LoginOutcome.Success, result.Outcome);
        Assert.Equal(requiresChange, result.RequiresPasswordChange);
        // Oturum çerezini Identity'nin SignInManager'ı yazar; çağrı kalıcı oturum ister.
        var call = Assert.Single(h.SignIn.Calls);
        Assert.True(call.IsPersistent);
        var e = Assert.Single(h.RecordedEvents());
        Assert.Equal(SecurityEventType.LoginSucceeded, e.EventType);
        Assert.Equal(7, e.UserId);
        Assert.Equal("ogrenci1", e.AttemptedUsername);
        Assert.Equal(Now, e.OccurredAt);
    }

    [Fact]
    public void AUTH_BR_04_05_Security_event_carries_no_password_or_session_data()
    {
        var properties = typeof(SecurityEvent).GetProperties().Select(p => p.Name).Order();
        Assert.Equal(["AttemptedUsername", "EventType", "Id", "OccurredAt", "UserId"], properties);
    }

    // ---------------------------------------------------------------- AUTH-BR-10

    [Fact]
    public void AUTH_BR_10_User_without_any_role_gets_only_public_read_capabilities()
    {
        var granted = CapabilityRules.KnownCapabilities
            .Where(c => CapabilityRules.Evaluate(c, new HashSet<string>(), courseRole: null))
            .Order();

        // adv.request.create de bu kullanıcıya açıktır: ADV K4'e göre, hedef derste henüz hiçbir rolü
        // olmayan (courseRole=null) ve yönetici olmayan herkes bir kayıt talebi oluşturabilir — ör. ilk
        // dersine kaydolacak, henüz başka bir yerde rolü olmayan yeni bir öğrenci.
        Assert.Equal(["adv.request.create", "category.view", "course.view"], granted);
        Assert.False(CapabilityRules.Evaluate("unknown.write", new HashSet<string>(), null));
    }

    // ---------------------------------------------------------------- AUTH-BR-13

    [Theory]
    [InlineData(CapabilityRules.SiteAdmin)]
    [InlineData(CapabilityRules.Manager)]
    public void AUTH_BR_13_Site_manager_gets_management_capabilities_but_not_learner_only_submission(string systemRole)
    {
        var roles = new HashSet<string> { systemRole };

        // adv.request.create de hariç: yönetici zaten enrolment.create ile doğrudan kaydedebilir, bir
        // kayıt TALEBİ oluşturmasının anlamı yok (ADV K4, 06.12.2026).
        Assert.All(CapabilityRules.KnownCapabilities.Where(c => c is not ("mod/assign:submit" or CapabilityRules.AdvRequestCreate)),
            c => Assert.True(CapabilityRules.Evaluate(c, roles, courseRole: null), c));
        Assert.False(CapabilityRules.Evaluate("mod/assign:submit", roles, courseRole: null));
        Assert.False(CapabilityRules.Evaluate(CapabilityRules.AdvRequestCreate, roles, courseRole: null));
    }

    // ---------------------------------------------------------------- ADV K4 (06.12.2026)

    [Theory]
    [InlineData(null, true)] // hedef derste hiç rolü yok: talep oluşturabilir
    [InlineData(CapabilityRules.Student, false)] // zaten o dersin öğrencisi: anlamsız
    [InlineData(CapabilityRules.Teacher, false)] // zaten o dersin öğretmeni: anlamsız
    [InlineData(CapabilityRules.EditingTeacher, false)]
    public void ADV_K4_Request_create_requires_no_existing_role_in_the_target_course(string? courseRole, bool expected)
        => Assert.Equal(expected, CapabilityRules.Evaluate(CapabilityRules.AdvRequestCreate, new HashSet<string>(), courseRole));

    [Theory]
    [InlineData(CapabilityRules.SiteAdmin)]
    [InlineData(CapabilityRules.Manager)]
    public void ADV_K4_Site_manager_cannot_request_their_own_enrolment(string systemRole)
        => Assert.False(CapabilityRules.Evaluate(CapabilityRules.AdvRequestCreate, new HashSet<string> { systemRole }, courseRole: null));

    [Fact]
    public void ADV_K4_Request_decide_grants_only_the_site_manager_fallback_here()
    {
        // Atanmış danışman tarafı burada kasıtlı olarak değerlendirilmez (yorum, CapabilityRules.cs);
        // Zehra'nın ADV 2 servisi bunu ADV'nin atama verisiyle ayrıca OR'lar.
        Assert.True(CapabilityRules.Evaluate(CapabilityRules.AdvRequestDecide, new HashSet<string> { CapabilityRules.Manager }, courseRole: null));
        Assert.False(CapabilityRules.Evaluate(CapabilityRules.AdvRequestDecide, new HashSet<string>(), courseRole: null));
    }

    [Theory]
    [InlineData(CapabilityRules.EditingTeacher, true)]
    [InlineData(CapabilityRules.Teacher, true)]
    [InlineData(CapabilityRules.Student, false)]
    [InlineData(null, false)]
    public void ADV_K4_Prerequisite_capacity_and_completion_management_need_a_teacher_or_manager(string? courseRole, bool expected)
    {
        Assert.Equal(expected, CapabilityRules.Evaluate(CapabilityRules.AdvPrerequisiteManage, new HashSet<string>(), courseRole));
        Assert.Equal(expected, CapabilityRules.Evaluate(CapabilityRules.AdvCapacityManage, new HashSet<string>(), courseRole));
        Assert.Equal(expected, CapabilityRules.Evaluate(CapabilityRules.AdvCompletionManage, new HashSet<string>(), courseRole));
        Assert.True(CapabilityRules.Evaluate(CapabilityRules.AdvPrerequisiteManage, new HashSet<string> { CapabilityRules.Manager }, courseRole));
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public async Task AUTH_BR_13_Site_admin_status_does_not_bypass_account_state_checks(
        bool suspended, bool deleted, bool requirePasswordChange)
    {
        var admin = new AppUser { Id = 1, UserName = "admin", Suspended = suspended, Deleted = deleted, RequirePasswordChange = requirePasswordChange };
        var policy = PolicyFor(admin, [CapabilityRules.SiteAdmin]);

        Assert.False(await policy.HasCapabilityAsync(1, "course.update", ContextRef.ForCourse(2)));
        Assert.False(await policy.HasCapabilityAsync(1, "category.view", ContextRef.ForCourse(2)));
    }

    [Fact]
    public async Task AUTH_BR_13_Active_site_admin_manages_a_course_without_enrolment()
    {
        var policy = PolicyFor(new AppUser { Id = 1, UserName = "admin" }, [CapabilityRules.SiteAdmin]);

        Assert.True(await policy.HasCapabilityAsync(1, "course.update", ContextRef.ForCourse(2)));
    }

    // ---------------------------------------------------------------- AUTH-BR-14

    [Theory]
    [InlineData("mod/assign:view")]
    [InlineData("mod/assign:submit")]
    [InlineData("grade.view")]
    [InlineData("course.content.view")]
    public async Task AUTH_BR_14_Course_content_requires_an_active_enrolment_in_that_course(string capability)
    {
        // Oturum açmış, sistem rolü olmayan kullanıcı yalnız 2 numaralı derste etkin öğrenci.
        var policy = PolicyFor(new AppUser { Id = 9, UserName = "ogrenci1" }, [],
            new Enrolments { [(9, 2)] = CapabilityRules.Student });

        Assert.True(await policy.HasCapabilityAsync(9, capability, ContextRef.ForCourse(2)));
        Assert.False(await policy.HasCapabilityAsync(9, capability, ContextRef.ForCourse(3)));
    }

    [Fact]
    public async Task AUTH_BR_14_Assignment_access_is_resolved_to_the_assignments_course()
    {
        var policy = PolicyFor(new AppUser { Id = 9, UserName = "ogrenci1" }, [],
            new Enrolments { [(9, 2)] = CapabilityRules.Student },
            new Assignments { [50] = 2, [60] = 3 });

        Assert.True(await policy.HasCapabilityAsync(9, "mod/assign:view", ContextRef.ForModule(50)));
        Assert.False(await policy.HasCapabilityAsync(9, "mod/assign:view", ContextRef.ForModule(60)));
        Assert.False(await policy.HasCapabilityAsync(9, "mod/assign:view", ContextRef.ForModule(404)));
    }

    // ---------------------------------------------------------------- test ikizleri

    private static AuthAccessPolicy PolicyFor(AppUser user, string[] systemRoles,
        Enrolments? enrolments = null, Assignments? assignments = null)
    {
        var users = new Users(NewContext(), user) { Roles = systemRoles };
        return new AuthAccessPolicy(users, enrolments ?? [], assignments ?? []);
    }

    private static AuthDbContext NewContext() => new(new DbContextOptionsBuilder<AuthDbContext>()
        .UseNpgsql("Host=127.0.0.1;Database=unit_test_never_connects;Username=unused;Password=unused")
        .AddInterceptors(new RejectConnection(), new SuppressSave())
        .Options);

    private sealed class Harness
    {
        public Harness(AppUser? user = null)
        {
            Db = NewContext();
            var users = new Users(Db, user);
            SignIn = new SignIns(users);
            Service = new AuthService(SignIn, users, Db, new FixedClock());
        }

        public AuthDbContext Db { get; }
        public SignIns SignIn { get; }
        public AuthService Service { get; }

        public List<SecurityEvent> RecordedEvents() =>
            Db.ChangeTracker.Entries<SecurityEvent>().Select(e => e.Entity).ToList();
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Users(AuthDbContext db, AppUser? user) : UserManager<AppUser>(
        new UserStore<AppUser, IdentityRole<int>, AuthDbContext, int>(db),
        Microsoft.Extensions.Options.Options.Create(new IdentityOptions()), new PasswordHasher<AppUser>(), [], [],
        new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!,
        NullLogger<UserManager<AppUser>>.Instance)
    {
        public string[] Roles { get; init; } = [];

        public override Task<AppUser?> FindByNameAsync(string userName) =>
            Task.FromResult(user?.UserName == userName ? user : null);

        public override Task<AppUser?> FindByIdAsync(string userId) =>
            Task.FromResult(user?.Id.ToString() == userId ? user : null);

        public override Task<IList<string>> GetRolesAsync(AppUser u) => Task.FromResult<IList<string>>(Roles.ToList());
    }

    private sealed class SignIns(UserManager<AppUser> users) : SignInManager<AppUser>(
        users, new HttpContextAccessor(),
        new UserClaimsPrincipalFactory<AppUser>(users, Microsoft.Extensions.Options.Options.Create(new IdentityOptions())),
        Microsoft.Extensions.Options.Options.Create(new IdentityOptions()), NullLogger<SignInManager<AppUser>>.Instance,
        new AuthenticationSchemeProvider(Microsoft.Extensions.Options.Options.Create(new AuthenticationOptions())),
        new DefaultUserConfirmation<AppUser>())
    {
        public SignInResult Result { get; set; } = SignInResult.Failed;
        public List<(bool IsPersistent, bool LockoutOnFailure)> Calls { get; } = [];

        public override Task<SignInResult> PasswordSignInAsync(AppUser user, string password, bool isPersistent, bool lockoutOnFailure)
        {
            Calls.Add((isPersistent, lockoutOnFailure));
            return Task.FromResult(Result);
        }
    }

    private sealed class Enrolments : Dictionary<(int UserId, int CourseId), string>, IEnrolmentQuery
    {
        public Task<bool> IsActivelyEnrolledAsync(int userId, int courseId, CancellationToken ct = default) =>
            Task.FromResult(ContainsKey((userId, courseId)));

        public Task<IReadOnlyList<int>> ListEnrolledUserIdsAsync(int courseId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<int>>(Keys.Where(k => k.CourseId == courseId).Select(k => k.UserId).ToList());

        public Task<string?> FindActiveRoleAsync(int userId, int courseId, CancellationToken ct = default) =>
            Task.FromResult(TryGetValue((userId, courseId), out var role) ? role : null);
    }

    private sealed class Assignments : Dictionary<int, int>, IAssignmentQuery
    {
        public Task<AssignmentInfo?> FindAsync(int assignmentId, CancellationToken ct = default) =>
            Task.FromResult(TryGetValue(assignmentId, out var courseId)
                ? new AssignmentInfo(assignmentId, courseId, "Ödev", null, null, null, false)
                : null);

        public Task<bool> HasSubmittedAsync(int assignmentId, int learnerId, CancellationToken ct = default) =>
            Task.FromResult(false);

        public Task<IReadOnlyList<AssignmentInfo>> ListAsync(int afterId, int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AssignmentInfo>>(this.Where(x => x.Key > afterId).OrderBy(x => x.Key).Take(limit)
                .Select(x => new AssignmentInfo(x.Key, x.Value, "Ödev", null, null, null, false)).ToList());
    }

    private sealed class SuppressSave : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(0));
    }

    private sealed class RejectConnection : DbConnectionInterceptor
    {
        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
            => throw new InvalidOperationException("Bu birim testi veritabanı bağlantısı açmamalı.");

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Bu birim testi veritabanı bağlantısı açmamalı.");
    }
}
