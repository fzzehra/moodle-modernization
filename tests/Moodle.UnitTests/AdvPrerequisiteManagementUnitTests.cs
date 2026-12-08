using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.Fakes;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): ADV 1 ön koşul yönetiminin veritabanından bağımsız parçaları: girdi kuralları, geliştirme
/// sahtesinin gerçek servisle aynı kuralları (döngü, tekrar, sürüm, kontrol sırası) uygulaması ve DI kaydı. Gerçek servis,
/// kilitler ve ders silme yarışları <c>Moodle.IntegrationTests.AdvPrerequisiteManagementTests</c>'tedir.
/// </summary>
public sealed class AdvPrerequisiteManagementUnitTests
{
    private static (int, string) Code(AppException e) => (e.StatusCode, e.Code);

    // ------------------------------------------------------------- Girdi kuralları

    [Theory]
    [InlineData(5, 5, PrerequisiteKind.Hard, 422, AdvErrorCodes.PrerequisiteSelf)]
    [InlineData(5, 0, PrerequisiteKind.Hard, 422, "validation_failed")]
    [InlineData(5, -3, PrerequisiteKind.Soft, 422, "validation_failed")]
    [InlineData(5, 6, (PrerequisiteKind)0, 422, "validation_failed")]
    [InlineData(5, 6, (PrerequisiteKind)3, 422, "validation_failed")]
    public void Invalid_input_is_rejected(int course, int required, PrerequisiteKind kind, int status, string code) =>
        Assert.Equal((status, code), Code(Assert.Throws<AppException>(() => PrerequisiteRuleValidation.Validate(course, required, kind, null))));

    [Fact]
    public void Note_is_trimmed_blank_becomes_null_and_length_and_version_are_limited()
    {
        Assert.Equal("Önce temel", PrerequisiteRuleValidation.Validate(1, 2, PrerequisiteKind.Soft, "  Önce temel \n"));
        Assert.Null(PrerequisiteRuleValidation.Validate(1, 2, PrerequisiteKind.Hard, "   "));
        Assert.NotNull(PrerequisiteRuleValidation.Validate(1, 2, PrerequisiteKind.Hard, new string('n', PrerequisiteRuleValidation.NoteMaxLength)));
        Assert.Equal((422, "validation_failed"), Code(Assert.Throws<AppException>(() =>
            PrerequisiteRuleValidation.Validate(1, 2, PrerequisiteKind.Hard, new string('n', PrerequisiteRuleValidation.NoteMaxLength + 1)))));
        Assert.Equal((422, "validation_failed"), Code(Assert.Throws<AppException>(() =>
            PrerequisiteRuleValidation.Validate(1, 2, PrerequisiteKind.Hard, null, version: -1))));
    }

    [Fact]
    public void Note_limit_matches_the_database_column() =>
        Assert.Equal(AdvDbContext.NoteMaxLength, PrerequisiteRuleValidation.NoteMaxLength);

    [Fact]
    public void Graph_lock_uses_the_contract_key_distinct_from_k1_and_the_lifecycle_lock()
    {
        Assert.Equal((0x41445647, 0), (AdvPrerequisiteGraphLock.Namespace, AdvPrerequisiteGraphLock.Key));
        Assert.Equal(3, new[] { AdvPrerequisiteGraphLock.Namespace, AdvCourseCapacityLock.Namespace, AdvCourseLifecycleLock.Namespace }.Distinct().Count());
    }

    // ------------------------------------------------------------- Geliştirme sahtesi

    private sealed class Courses(int[] known, int[] hidden) : ICourseDirectory
    {
        public Task<CourseInfo?> FindAsync(int courseId, CancellationToken ct = default) =>
            Task.FromResult(known.Contains(courseId)
                ? new CourseInfo(courseId, 1, "Ders", "D" + courseId, !hidden.Contains(courseId), null, null)
                : null);
    }

    private sealed class User(bool authenticated = true) : ICurrentUser
    {
        public bool IsAuthenticated => authenticated;
        public int? UserId => authenticated ? 7 : null;
        public string? Username => authenticated ? "u" : null;
    }

    /// <summary>Çağıranın yetkileri; sorulan her (yetenek, bağlam) kaydedilir.</summary>
    private sealed class Policy(Func<string, ContextRef, bool> permission) : IAccessPolicy
    {
        public List<(string, ContextRef)> Asked { get; } = [];
        public Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default)
        {
            lock (Asked) Asked.Add((capability, context));
            return Task.FromResult(userId == 7 && permission(capability, context));
        }
    }

    private static (FakePrerequisiteManagementService Service, FakePrerequisiteState State) Fake(
        int[]? courses = null, int[]? hidden = null, IAccessPolicy? policy = null, ICurrentUser? user = null)
    {
        var state = new FakePrerequisiteState();
        return (new FakePrerequisiteManagementService(state, new Courses(courses ?? [1, 2, 3, 4, 5], hidden ?? []),
            user ?? new User(), policy ?? new Policy((_, _) => true)), state);
    }

    private static async Task<(int, string)> FailsAsync(Func<Task> action) => Code(await Assert.ThrowsAsync<AppException>(action));

    [Fact]
    public async Task Fake_starts_with_the_sample_chain_and_the_fake_query_sees_its_writes()
    {
        var (service, state) = Fake();
        var query = new FakePrerequisiteQuery(state);
        Assert.Equal([1], (await service.ListAsync(2)).Select(r => r.RequiredCourseId));

        var created = await service.CreateAsync(4, new(3, PrerequisiteKind.Soft, " not "));
        Assert.Equal(new PrerequisiteRuleInfo(created.Id, 4, 3, PrerequisiteKind.Soft, "not", 1), created);
        Assert.Equal([created], await query.ListRulesAsync(4));
        Assert.Equal([created], (await query.EvaluateAsync(6, 4)).UnmetSoft);

        var updated = await service.UpdateAsync(4, created.Id, new(2, PrerequisiteKind.Hard, null, 1));
        Assert.Equal((2, PrerequisiteKind.Hard, (string?)null, 2L), (updated.RequiredCourseId, updated.Kind, updated.Note, updated.Version));
        Assert.False((await query.EvaluateAsync(6, 4)).HardSatisfied);        // ogrenci1 SENG201'i tamamlamadı

        await service.DeleteAsync(4, created.Id, 2);
        Assert.Empty(await query.ListRulesAsync(4));
    }

    [Fact]
    public async Task Fake_rejects_cycles_duplicates_versions_and_missing_courses_like_the_real_service()
    {
        var (service, _) = Fake();
        // Başlangıç zinciri: 2 → 1, 3 → 2, 3 → 1.
        Assert.Equal((409, AdvErrorCodes.PrerequisiteCycle), await FailsAsync(() => service.CreateAsync(1, new(2, PrerequisiteKind.Hard, null))));
        Assert.Equal((409, AdvErrorCodes.PrerequisiteCycle), await FailsAsync(() => service.CreateAsync(1, new(3, PrerequisiteKind.Soft, null))));
        Assert.Equal((409, AdvErrorCodes.PrerequisiteDuplicate), await FailsAsync(() => service.CreateAsync(3, new(1, PrerequisiteKind.Hard, null))));
        Assert.Equal((422, AdvErrorCodes.PrerequisiteSelf), await FailsAsync(() => service.CreateAsync(4, new(4, PrerequisiteKind.Hard, null))));
        Assert.Equal((404, "not_found"), await FailsAsync(() => service.CreateAsync(99, new(1, PrerequisiteKind.Hard, null))));
        Assert.Equal((404, AdvErrorCodes.CourseNotFound), await FailsAsync(() => service.CreateAsync(4, new(99, PrerequisiteKind.Hard, null))));
        Assert.Equal((404, "not_found"), await FailsAsync(() => service.ListAsync(99)));

        // Güncelleme: 2 → 1 kuralını 2 → 3'e taşımak döngüdür (3 → 2); kendi eski kenarı sayılmaz.
        Assert.Equal((409, AdvErrorCodes.PrerequisiteCycle), await FailsAsync(() => service.UpdateAsync(2, 1, new(3, PrerequisiteKind.Hard, null, 1))));
        Assert.Equal((409, "version_conflict"), await FailsAsync(() => service.UpdateAsync(2, 1, new(1, PrerequisiteKind.Soft, null, 7))));
        Assert.Equal((404, "not_found"), await FailsAsync(() => service.UpdateAsync(3, 1, new(1, PrerequisiteKind.Soft, null, 1))));  // başka dersin kuralı
        Assert.Equal((409, "version_conflict"), await FailsAsync(() => service.DeleteAsync(2, 1, 0)));
        Assert.Equal((422, "validation_failed"), await FailsAsync(() => service.DeleteAsync(2, 1, -1)));
        var moved = await service.UpdateAsync(3, 3, new(4, PrerequisiteKind.Soft, null, 1));    // 3 → 1 yerine 3 → 4
        Assert.Equal((4, 2L), (moved.RequiredCourseId, moved.Version));
    }

    [Fact]
    public async Task Fake_concurrent_writes_that_together_form_a_cycle_have_one_winner()
    {
        var (service, state) = Fake();
        var results = await Task.WhenAll(
            Task.Run(async () => { try { await service.CreateAsync(1, new(4, PrerequisiteKind.Hard, null)); return null; } catch (AppException e) { return e; } }),
            Task.Run(async () => { try { await service.CreateAsync(4, new(3, PrerequisiteKind.Hard, null)); return null; } catch (AppException e) { return e; } }));
        // 3 → 1 (başlangıç) ile 1 → 4 ve 4 → 3 birlikte döngüdür.
        Assert.Single(results, r => r is null);
        Assert.Equal(AdvErrorCodes.PrerequisiteCycle, Assert.Single(results, r => r is not null)!.Code);
        Assert.Equal(4, state.Snapshot().Count);
    }

    [Fact]
    public async Task Fake_hides_invisible_required_courses_behind_the_same_not_found_as_missing_ones()
    {
        // Ders 5 gizli; çağıranın yalnızca ders 5'te course.viewhidden yetkisi yok. Başlangıç: 2 → 1, 3 → 2, 3 → 1.
        var policy = new Policy((capability, context) => capability != "course.viewhidden" || context != ContextRef.ForCourse(5));
        var (service, state) = Fake(hidden: [5], policy: policy);
        var admin = new FakePrerequisiteManagementService(state, new Courses([1, 2, 3, 4, 5], [5]), new User(), new Policy((_, _) => true));
        await admin.CreateAsync(5, new(4, PrerequisiteKind.Hard, null));      // 5 → 4: 4 → 5 döngü olurdu
        await admin.CreateAsync(3, new(5, PrerequisiteKind.Soft, null));      // 3 → 5: tekrar denemesi için
        var before = state.Snapshot();

        var missing = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(4, new(99, PrerequisiteKind.Hard, null)));
        AppException[] probes =
        [
            await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(1, new(5, PrerequisiteKind.Hard, null))),
            await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(4, new(5, PrerequisiteKind.Hard, null))),   // döngü değil 404
            await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(3, new(5, PrerequisiteKind.Hard, null))),   // tekrar değil 404
            await Assert.ThrowsAsync<AppException>(() => service.UpdateAsync(2, 1, new(5, PrerequisiteKind.Hard, null, 1))),
        ];
        Assert.Equal((404, AdvErrorCodes.CourseNotFound), Code(missing));
        Assert.All(probes, e => Assert.Equal((missing.StatusCode, missing.Code, missing.Message), (e.StatusCode, e.Code, e.Message)));
        Assert.Equal(before, state.Snapshot());
        Assert.Contains(("course.viewhidden", ContextRef.ForCourse(5)), policy.Asked);

        // Görünür ders için ek yetki sorulmaz; oturumsuz çağıran gizli dersi göremez.
        policy.Asked.Clear();
        await service.CreateAsync(1, new(4, PrerequisiteKind.Soft, null));
        Assert.DoesNotContain(policy.Asked, x => x.Item1 == "course.viewhidden");
        var (anonymous, _) = Fake(hidden: [5], user: new User(authenticated: false));
        Assert.Equal((404, AdvErrorCodes.CourseNotFound), await FailsAsync(() => anonymous.CreateAsync(1, new(5, PrerequisiteKind.Hard, null))));
        // Yetkili çağıran gizli dersi ön koşul yapabilir.
        var (manager, _) = Fake(hidden: [5]);
        Assert.Equal(5, (await manager.CreateAsync(1, new(5, PrerequisiteKind.Hard, null))).RequiredCourseId);
    }

    [Fact]
    public async Task Fake_list_drops_whole_rules_whose_required_course_the_caller_cannot_see()
    {
        // Ders 5 gizli; çağıranın ders 5'te course.viewhidden yetkisi yok. Başlangıç zinciri: 3 → 2, 3 → 1.
        var policy = new Policy((capability, context) => capability != "course.viewhidden" || context != ContextRef.ForCourse(5));
        var (service, state) = Fake(hidden: [5], policy: policy);
        var admin = new FakePrerequisiteManagementService(state, new Courses([1, 2, 3, 4, 5], [5]), new User(), new Policy((_, _) => true));
        var hiddenRule = await admin.CreateAsync(3, new(5, PrerequisiteKind.Hard, "gizli"));

        var listed = await service.ListAsync(3);
        Assert.Equal([1, 2], listed.Select(r => r.RequiredCourseId).Order());
        Assert.DoesNotContain(listed, r => r.Id == hiddenRule.Id);
        Assert.Contains(("course.viewhidden", ContextRef.ForCourse(5)), policy.Asked);
        Assert.DoesNotContain(policy.Asked, x => x.Item2 != ContextRef.ForCourse(5));       // görünür derslerde sorulmaz
        Assert.Contains(hiddenRule, await admin.ListAsync(3));
        Assert.Contains(hiddenRule, state.Snapshot());                                         // süzme yalnızca yanıttadır

        // Gerekli ders değişmeyen güncelleme görünürlüğü yeniden sormaz.
        policy.Asked.Clear();
        Assert.Equal(2L, (await service.UpdateAsync(3, hiddenRule.Id, new(5, PrerequisiteKind.Soft, null, 1))).Version);
        Assert.DoesNotContain(policy.Asked, x => x.Item1 == "course.viewhidden");
    }

    [Fact]
    public async Task Visibility_helper_follows_the_crs_course_rule()
    {
        var policy = new Policy((capability, context) => capability == "course.viewhidden" && context == ContextRef.ForCourse(8));
        Assert.True(await PrerequisiteRuleValidation.CanSeeRequiredCourseAsync(new User(false), policy, 9, visible: true, default));
        Assert.Empty(policy.Asked);
        Assert.True(await PrerequisiteRuleValidation.CanSeeRequiredCourseAsync(new User(), policy, 8, visible: false, default));
        Assert.False(await PrerequisiteRuleValidation.CanSeeRequiredCourseAsync(new User(), policy, 9, visible: false, default));
        Assert.False(await PrerequisiteRuleValidation.CanSeeRequiredCourseAsync(new User(false), policy, 8, visible: false, default));
        Assert.Equal((404, AdvErrorCodes.CourseNotFound), Code(PrerequisiteRuleValidation.RequiredCourseNotFound()));
    }

    // ------------------------------------------------------------- DI

    [Fact]
    public void Management_service_is_real_in_production_and_fake_with_development_fakes()
    {
        using (var production = new ServiceCollection().AddInfrastructure()
                   .AddDbContext<Moodle.Infrastructure.Persistence.MoodleDbContext>(o => o.UseNpgsql("Host=unused;Database=unused"))
                   .BuildServiceProvider())
        using (var scope = production.CreateScope())
            Assert.IsType<AdvPrerequisiteManagementService>(scope.ServiceProvider.GetRequiredService<IPrerequisiteManagementService>());

        using var development = new ServiceCollection().AddInfrastructure(useDevelopmentFakes: true).BuildServiceProvider();
        using var devScope = development.CreateScope();
        Assert.IsType<FakePrerequisiteManagementService>(devScope.ServiceProvider.GetRequiredService<IPrerequisiteManagementService>());
        // Sahte sorgu ve sahte yönetim aynı bellek içi kuralları paylaşır.
        var state = development.GetRequiredService<FakePrerequisiteState>();
        Assert.Same(state, development.GetRequiredService<FakePrerequisiteState>());
        Assert.IsType<FakePrerequisiteQuery>(devScope.ServiceProvider.GetRequiredService<IPrerequisiteQuery>());
    }
}
