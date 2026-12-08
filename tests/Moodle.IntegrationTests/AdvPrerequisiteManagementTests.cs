using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Courses;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.Courses;
using static Moodle.IntegrationTests.CrsApiTestSupport;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): ADV 1 ön koşul yönetimi (ADV-FR-01, 03) gerçek PostgreSQL'de: API ve yetki (K4), girdi
/// kuralları, doğrudan/dolaylı döngü, tekrar, sürüm, grafik kilidi (ADVG) → K1 → yaşam döngüsü sırası ve U-8 ders
/// silme yarışları.
/// </summary>
public sealed class AdvPrerequisiteManagementTests(CrsApiFixture fixture) : IClassFixture<CrsApiFixture>
{
    private static readonly TimeSpan NoDeadlock = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Blocked = TimeSpan.FromMilliseconds(700);

    private static string Route(int courseId) => $"/api/v1/courses/{courseId}/prerequisites";
    private static string Route(int courseId, int ruleId) => $"/api/v1/courses/{courseId}/prerequisites/{ruleId}";

    private async Task<int> CourseAsync(bool visible = true)
    {
        await using var db = fixture.Database.CreateContext();
        var category = new CourseCategory { Name = "ADV ön koşul " + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var course = new Course
        {
            CategoryId = category.Id, FullName = "Ön koşul dersi", ShortName = "PR-" + Guid.NewGuid().ToString("N")[..12], Visible = visible,
        };
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        return course.Id;
    }

    private async Task<int[]> CoursesAsync(int count)
    {
        var ids = new int[count];
        for (var i = 0; i < count; i++) ids[i] = await CourseAsync();
        return ids;
    }

    private sealed class ServiceUser : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public int? UserId => 7;
        public string? Username => "adv-prereq-test";
    }

    /// <summary>Servis düzeyindeki testlerin çağıranı: varsayılan olarak her yetkiye sahip (site yöneticisi gibi).</summary>
    private sealed class ServicePolicy(Func<string, ContextRef, bool>? permission = null) : IAccessPolicy
    {
        public Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default) =>
            Task.FromResult(userId == 7 && (permission?.Invoke(capability, context) ?? true));
    }

    /// <summary>Kendi ADV ve CRS bağlantısıyla gerçek servis (uygulamadaki gibi istek başına).</summary>
    private sealed class Writer : IAsyncDisposable
    {
        private readonly AdvDbContext adv;
        private readonly CrsDbContext crs;

        public Writer(CrsApiFixture fixture, Func<string, ContextRef, bool>? permission = null)
        {
            adv = fixture.Database.CreateAdvContext();
            crs = fixture.Database.CreateContext();
            Service = new AdvPrerequisiteManagementService(adv, crs, new ServiceUser(), new ServicePolicy(permission));
        }

        public AdvPrerequisiteManagementService Service { get; }

        public async ValueTask DisposeAsync()
        {
            await adv.DisposeAsync();
            await crs.DisposeAsync();
        }
    }

    private async Task<T> WithServiceAsync<T>(Func<IPrerequisiteManagementService, Task<T>> action)
    {
        await using var writer = new Writer(fixture);
        return await action(writer.Service);
    }

    private Task<PrerequisiteRuleInfo> CreateAsync(int course, int required, PrerequisiteKind kind = PrerequisiteKind.Hard, string? note = null) =>
        WithServiceAsync(s => s.CreateAsync(course, new PrerequisiteRuleCreate(required, kind, note)));

    private static async Task<AppException> FailsAsync(Func<Task> action, int status, string code)
    {
        var error = await Assert.ThrowsAsync<AppException>(action);
        Assert.Equal((status, code), (error.StatusCode, error.Code));
        return error;
    }

    private async Task<PrerequisiteRule[]> RulesAsync(params int[] courses)
    {
        await using var adv = fixture.Database.CreateAdvContext();
        return await adv.PrerequisiteRules.AsNoTracking().Where(r => courses.Contains(r.CourseId)).OrderBy(r => r.Id).ToArrayAsync();
    }

    // ------------------------------------------------------------- API ve yetki (K4)

    [Fact]
    public async Task Endpoints_require_a_session_and_writes_require_adv_prerequisite_manage_in_the_course_context()
    {
        var (course, required) = (await CourseAsync(), await CourseAsync());
        var rule = await CreateAsync(course, required);
        var create = $$"""{"requiredCourseId":{{required}},"kind":2}""";
        var update = $$"""{"requiredCourseId":{{required}},"kind":2,"note":null,"version":1}""";

        using (var anonymous = fixture.CreateFactory(authenticated: false))
        using (var client = anonymous.CreateClient())
        {
            await AssertErrorAsync(await client.GetAsync(Route(course)), HttpStatusCode.Unauthorized, "not_authenticated");
            await AssertErrorAsync(await SendAsync(client, "POST", $"/courses/{course}/prerequisites", create), HttpStatusCode.Unauthorized, "not_authenticated");
            await AssertErrorAsync(await SendAsync(client, "PUT", $"/courses/{course}/prerequisites/{rule.Id}", update), HttpStatusCode.Unauthorized, "not_authenticated");
            await AssertErrorAsync(await client.DeleteAsync(Route(course, rule.Id) + "?version=1"), HttpStatusCode.Unauthorized, "not_authenticated");
        }

        // Dersi görebilen ama yönetemeyen kullanıcı (ör. öğrenci): listeler, yazamaz.
        var asked = new ConcurrentBag<(string Capability, ContextRef Context)>();
        using (var viewer = fixture.CreateFactory(permission: (capability, context) =>
               {
                   asked.Add((capability, context));
                   return capability == "course.view";
               }))
        using (var client = viewer.CreateClient())
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Route(course))).StatusCode);
            await AssertErrorAsync(await SendAsync(client, "POST", $"/courses/{course}/prerequisites", create), HttpStatusCode.Forbidden, "forbidden");
            await AssertErrorAsync(await SendAsync(client, "PUT", $"/courses/{course}/prerequisites/{rule.Id}", update), HttpStatusCode.Forbidden, "forbidden");
            await AssertErrorAsync(await client.DeleteAsync(Route(course, rule.Id) + "?version=1"), HttpStatusCode.Forbidden, "forbidden");
        }
        Assert.Equal(3, asked.Count(x => x == (CapabilityRules.AdvPrerequisiteManage, ContextRef.ForCourse(course))));
        Assert.Single(asked, x => x == ("course.view", ContextRef.ForCourse(course)));

        Assert.Equal([(rule.Id, PrerequisiteKind.Hard, 1L)], (await RulesAsync(course)).Select(r => (r.Id, r.Kind, r.Version)));   // reddedilen yazımlar iz bırakmaz
    }

    [Fact]
    public async Task Hidden_course_list_requires_course_viewhidden_like_the_crs_course_endpoint()
    {
        var hidden = await CourseAsync(visible: false);
        using (var student = fixture.CreateFactory(permission: (capability, _) => capability == "course.view"))
        using (var client = student.CreateClient())
            await AssertErrorAsync(await client.GetAsync(Route(hidden)), HttpStatusCode.Forbidden, "forbidden");
        using (var teacher = fixture.CreateFactory(permission: (capability, _) => capability is "course.view" or "course.viewhidden"))
        using (var client = teacher.CreateClient())
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Route(hidden))).StatusCode);
    }

    // ------------------------------------------------------------- Gerekli ders görünürlüğü (K9)

    [Fact]
    public async Task Hidden_required_course_is_indistinguishable_from_a_missing_one_for_a_caller_without_viewhidden()
    {
        var (course, other, visible) = (await CourseAsync(), await CourseAsync(), await CourseAsync());
        var (hidden, deleting) = (await CourseAsync(visible: false), await CourseAsync());
        await using (var crs = fixture.Database.CreateContext())
            await crs.Database.ExecuteSqlAsync($"""
                INSERT INTO crs_course_deletion_jobs ("Id", "CourseId", "State") VALUES ({Guid.NewGuid()}, {deleting}, 1)
                """);
        // Yöneticinin tanımladığı kurallar: other → hidden (tekrar denemesi için), hidden → course (döngü denemesi için).
        var known = await CreateAsync(other, hidden);
        await CreateAsync(hidden, course);
        var movable = await CreateAsync(course, visible);
        var before = await RulesAsync(course, other, hidden, visible);

        // Öğretmen: kendi derslerini yönetir, gizli dersi göremez (course.viewhidden yalnızca o derste yok).
        var asked = new ConcurrentBag<(string Capability, ContextRef Context)>();
        using var teacher = fixture.CreateFactory(permission: (capability, context) =>
        {
            asked.Add((capability, context));
            return capability != "course.viewhidden" || context != ContextRef.ForCourse(hidden);
        });
        using var client = teacher.CreateClient();

        async Task<string> NotFoundBodyAsync(HttpResponseMessage response)
        {
            await AssertErrorAsync(response, HttpStatusCode.NotFound, AdvErrorCodes.CourseNotFound);
            return await response.Content.ReadAsStringAsync();
        }

        var missing = await NotFoundBodyAsync(await client.PostAsJsonAsync(Route(course), new { requiredCourseId = int.MaxValue, kind = 1 }));
        string[] probes =
        [
            await NotFoundBodyAsync(await client.PostAsJsonAsync(Route(visible), new { requiredCourseId = hidden, kind = 1 })),
            await NotFoundBodyAsync(await client.PostAsJsonAsync(Route(course), new { requiredCourseId = deleting, kind = 2 })),
            // Görünmeyen derse ait tekrar ve döngü bilgisi de sızmaz: 409 yerine aynı 404.
            await NotFoundBodyAsync(await client.PostAsJsonAsync(Route(other), new { requiredCourseId = hidden, kind = 1 })),
            await NotFoundBodyAsync(await client.PostAsJsonAsync(Route(course), new { requiredCourseId = hidden, kind = 2, note = "x" })),
            await NotFoundBodyAsync(await client.PutAsJsonAsync(Route(course, movable.Id), new { requiredCourseId = hidden, kind = 1, note = (string?)null, version = 1 })),
            await NotFoundBodyAsync(await client.PutAsJsonAsync(Route(course, movable.Id), new { requiredCourseId = int.MaxValue, kind = 1, note = (string?)null, version = 1 })),
        ];
        Assert.All(probes, body => Assert.Equal(missing, body));
        Assert.Contains(asked, x => x == ("course.viewhidden", ContextRef.ForCourse(hidden)));
        Assert.Equal(before, await RulesAsync(course, other, hidden, visible), PrerequisiteRuleComparer.Instance);

        // Görünür gerekli ders için ek yetki sorulmaz.
        asked.Clear();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(Route(other), new { requiredCourseId = visible, kind = 2 })).StatusCode);
        Assert.DoesNotContain(asked, x => x.Capability == "course.viewhidden");

        // Gerekli dersi değiştirmeyen güncelleme o dersi yeniden denetlemez (kural listede zaten görünür).
        Assert.Equal(HttpStatusCode.OK,
            (await client.PutAsJsonAsync(Route(other, known.Id), new { requiredCourseId = hidden, kind = 2, note = (string?)null, version = 1 })).StatusCode);
    }

    [Fact]
    public async Task K9b_list_drops_whole_rules_whose_required_course_the_caller_cannot_see()
    {
        var (course, visible, hidden, otherHidden) = (await CourseAsync(), await CourseAsync(), await CourseAsync(visible: false), await CourseAsync(visible: false));
        var shown = await CreateAsync(course, visible, PrerequisiteKind.Soft, "görünür");
        var dropped = await CreateAsync(course, hidden, PrerequisiteKind.Hard, "gizli");
        var allowed = await CreateAsync(course, otherHidden, PrerequisiteKind.Hard, null);

        // Öğretmen: dersi yönetir; course.viewhidden yalnızca otherHidden'da var, hidden'da yok.
        var asked = new ConcurrentBag<(string Capability, ContextRef Context)>();
        using (var teacher = fixture.CreateFactory(permission: (capability, context) =>
               {
                   asked.Add((capability, context));
                   return capability != "course.viewhidden" || context == ContextRef.ForCourse(otherHidden);
               }))
        using (var client = teacher.CreateClient())
        {
            var response = await client.GetAsync(Route(course));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal([shown, allowed], System.Text.Json.JsonSerializer.Deserialize<PrerequisiteRuleInfo[]>(body,
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!);
            // Satır kısmen maskelenmez, tamamen yoktur: kimliği, gerekli dersi ve notu yanıtta geçmez.
            Assert.DoesNotContain("gizli", body);
            Assert.DoesNotContain($"\"id\":{dropped.Id},", body);
            Assert.DoesNotContain($"\"requiredCourseId\":{hidden}", body);
        }
        Assert.Contains(asked, x => x == ("course.viewhidden", ContextRef.ForCourse(hidden)));
        Assert.DoesNotContain(asked, x => x == ("course.viewhidden", ContextRef.ForCourse(visible)));

        // Gizli dersleri görebilen çağıran (yönetici) bütün kuralları görür; servis düzeyinde de aynı.
        using (var manager = fixture.CreateFactory())
        using (var client = manager.CreateClient())
            Assert.Equal([shown, dropped, allowed], (await client.GetFromJsonAsync<PrerequisiteRuleInfo[]>(Route(course)))!);
        await using (var noHidden = new Writer(fixture, (capability, _) => capability != "course.viewhidden"))
            Assert.Equal([shown], await noHidden.Service.ListAsync(course));
        Assert.Equal(3, (await RulesAsync(course)).Length);   // süzme yalnızca yanıttadır
    }

    [Fact]
    public async Task K9b_update_without_changing_the_required_course_skips_its_checks()
    {
        var (course, hidden) = (await CourseAsync(), await CourseAsync(visible: false));
        var rule = await CreateAsync(course, hidden);
        // Gizli dersi göremeyen çağıran: gerekli ders aynı kaldığında görünürlük yeniden sorulmaz, tür ve not değişir.
        var asked = new ConcurrentBag<(string Capability, ContextRef Context)>();
        await using (var writer = new Writer(fixture, (capability, context) =>
                     {
                         asked.Add((capability, context));
                         return capability != "course.viewhidden";
                     }))
        {
            var updated = await writer.Service.UpdateAsync(course, rule.Id, new PrerequisiteRuleUpdate(hidden, PrerequisiteKind.Soft, "yeni", 1));
            Assert.Equal((PrerequisiteKind.Soft, "yeni", 2L), (updated.Kind, updated.Note, updated.Version));
            Assert.Empty(asked);
            // Gerekli dersi değiştiren güncelleme ise kontrolleri yeniden çalıştırır (görünmeyen ders → 404).
            var otherHidden = await CourseAsync(visible: false);
            await FailsAsync(() => writer.Service.UpdateAsync(course, rule.Id, new PrerequisiteRuleUpdate(otherHidden, PrerequisiteKind.Soft, null, 2)),
                404, AdvErrorCodes.CourseNotFound);
        }
        Assert.Equal([(hidden, 2L)], (await RulesAsync(course)).Select(r => (r.RequiredCourseId, r.Version)));
    }

    [Fact]
    public async Task Caller_with_viewhidden_in_the_required_course_sees_the_real_outcome()
    {
        var (course, hidden) = (await CourseAsync(), await CourseAsync(visible: false));
        await CreateAsync(hidden, course);
        using var manager = fixture.CreateFactory();
        using var client = manager.CreateClient();
        // Gizli dersi görebilen çağıran için gerçek sonuç: döngü 409, geçerli kural 201.
        await AssertErrorAsync(await client.PostAsJsonAsync(Route(course), new { requiredCourseId = hidden, kind = 1 }),
            HttpStatusCode.Conflict, AdvErrorCodes.PrerequisiteCycle);
        var other = await CourseAsync();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(Route(other), new { requiredCourseId = hidden, kind = 1 })).StatusCode);

        // Servis düzeyinde de aynı kural: viewhidden yoksa 404, varsa kural oluşur.
        var third = await CourseAsync();
        await using (var noHidden = new Writer(fixture, (capability, _) => capability != "course.viewhidden"))
            await FailsAsync(() => noHidden.Service.CreateAsync(third, new PrerequisiteRuleCreate(hidden, PrerequisiteKind.Hard, null)),
                404, AdvErrorCodes.CourseNotFound);
        Assert.Empty(await RulesAsync(third));
        await using (var withHidden = new Writer(fixture, (capability, context) =>
                         capability != "course.viewhidden" || context == ContextRef.ForCourse(hidden)))
            Assert.Equal(hidden, (await withHidden.Service.CreateAsync(third, new PrerequisiteRuleCreate(hidden, PrerequisiteKind.Soft, null))).RequiredCourseId);
    }

    private sealed class PrerequisiteRuleComparer : IEqualityComparer<PrerequisiteRule>
    {
        public static readonly PrerequisiteRuleComparer Instance = new();
        public bool Equals(PrerequisiteRule? x, PrerequisiteRule? y) =>
            (x?.Id, x?.CourseId, x?.RequiredCourseId, x?.Kind, x?.Note, x?.Version) == (y?.Id, y?.CourseId, y?.RequiredCourseId, y?.Kind, y?.Note, y?.Version);
        public int GetHashCode(PrerequisiteRule obj) => obj.Id;
    }

    [Fact]
    public async Task Api_creates_lists_updates_and_deletes_with_versions()
    {
        var (course, first, second) = (await CourseAsync(), await CourseAsync(), await CourseAsync());
        using var factory = fixture.CreateFactory();
        using var client = factory.CreateClient();

        var created = await client.PostAsJsonAsync(Route(course), new { requiredCourseId = first, kind = 1, note = "  Önce temel ders  " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var rule = (await created.Content.ReadFromJsonAsync<PrerequisiteRuleInfo>())!;
        Assert.Equal(new PrerequisiteRuleInfo(rule.Id, course, first, PrerequisiteKind.Hard, "Önce temel ders", 1), rule);
        Assert.Equal(Route(course, rule.Id), created.Headers.Location?.OriginalString);
        Assert.Equal([rule], (await client.GetFromJsonAsync<PrerequisiteRuleInfo[]>(Route(course)))!);

        // Tam güncelleme: gerekli ders ve tür değişebilir; not null silinir.
        var updated = await client.PutAsJsonAsync(Route(course, rule.Id), new { requiredCourseId = second, kind = 2, note = (string?)null, version = 1 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(new PrerequisiteRuleInfo(rule.Id, course, second, PrerequisiteKind.Soft, null, 2), await updated.Content.ReadFromJsonAsync<PrerequisiteRuleInfo>());

        await AssertErrorAsync(await client.PutAsJsonAsync(Route(course, rule.Id), new { requiredCourseId = second, kind = 1, note = (string?)null, version = 1 }),
            HttpStatusCode.Conflict, "version_conflict");
        await AssertErrorAsync(await client.DeleteAsync(Route(course, rule.Id) + "?version=1"), HttpStatusCode.Conflict, "version_conflict");
        await AssertErrorAsync(await client.DeleteAsync(Route(course, rule.Id)), HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(Route(course, rule.Id) + "?version=2")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<PrerequisiteRuleInfo[]>(Route(course)))!);
        await AssertErrorAsync(await client.DeleteAsync(Route(course, rule.Id) + "?version=2"), HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task Api_rejects_invalid_bodies_self_reference_unknown_courses_and_foreign_rules()
    {
        var (course, other, required) = (await CourseAsync(), await CourseAsync(), await CourseAsync());
        var foreign = await CreateAsync(other, required);
        using var factory = fixture.CreateFactory();
        using var client = factory.CreateClient();

        await AssertErrorAsync(await client.PostAsJsonAsync(Route(course), new { requiredCourseId = course, kind = 1 }),
            HttpStatusCode.UnprocessableEntity, AdvErrorCodes.PrerequisiteSelf);
        await AssertErrorAsync(await client.PostAsJsonAsync(Route(course), new { requiredCourseId = required, kind = 3 }),
            HttpStatusCode.UnprocessableEntity, "validation_failed");
        await AssertErrorAsync(await client.PostAsJsonAsync(Route(course), new { requiredCourseId = required, kind = 1, note = new string('n', 1001) }),
            HttpStatusCode.UnprocessableEntity, "validation_failed");
        await AssertErrorAsync(await client.PostAsJsonAsync(Route(course), new { requiredCourseId = int.MaxValue, kind = 1 }),
            HttpStatusCode.NotFound, AdvErrorCodes.CourseNotFound);
        await AssertErrorAsync(await client.PostAsJsonAsync(Route(int.MaxValue), new { requiredCourseId = required, kind = 1 }),
            HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await client.GetAsync(Route(int.MaxValue)), HttpStatusCode.NotFound, "not_found");
        // Eksik zorunlu alan ve bilinmeyen alan 400.
        await AssertErrorAsync(await client.PostAsJsonAsync(Route(course), new { kind = 1 }), HttpStatusCode.BadRequest);
        await AssertErrorAsync(await client.PostAsJsonAsync(Route(course), new { requiredCourseId = required, kind = 1, courseId = other }), HttpStatusCode.BadRequest);
        await AssertErrorAsync(await client.PutAsJsonAsync(Route(other, foreign.Id), new { requiredCourseId = required, kind = 1, version = 1 }), HttpStatusCode.BadRequest);
        // Başka dersin kuralı bu dersin yolundan görünmez.
        await AssertErrorAsync(await client.PutAsJsonAsync(Route(course, foreign.Id), new { requiredCourseId = required, kind = 2, note = (string?)null, version = 1 }),
            HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await client.DeleteAsync(Route(course, foreign.Id) + "?version=1"), HttpStatusCode.NotFound, "not_found");

        Assert.Empty(await RulesAsync(course));
        Assert.Equal([(foreign.Id, 1L)], (await RulesAsync(other)).Select(r => (r.Id, r.Version)));
    }

    // ------------------------------------------------------------- Tekrar ve döngü

    [Fact]
    public async Task Duplicate_rules_are_rejected_in_create_and_update()
    {
        var (course, a, b) = (await CourseAsync(), await CourseAsync(), await CourseAsync());
        await CreateAsync(course, a);
        var toB = await CreateAsync(course, b, PrerequisiteKind.Soft);

        await FailsAsync(() => CreateAsync(course, a, PrerequisiteKind.Soft), 409, AdvErrorCodes.PrerequisiteDuplicate);
        await FailsAsync(() => WithServiceAsync(s => s.UpdateAsync(course, toB.Id, new(a, PrerequisiteKind.Soft, null, 1))),
            409, AdvErrorCodes.PrerequisiteDuplicate);
        // Aynı gerekli dersle tür/not değişimi tekrar sayılmaz.
        Assert.Equal((PrerequisiteKind.Hard, "not", 2L),
            await WithServiceAsync(async s =>
            {
                var r = await s.UpdateAsync(course, toB.Id, new(b, PrerequisiteKind.Hard, "not", 1));
                return (r.Kind, r.Note, r.Version);
            }));
        Assert.Equal(2, (await RulesAsync(course)).Length);
    }

    [Fact]
    public async Task Direct_and_indirect_cycles_are_rejected_and_diamonds_are_allowed()
    {
        var c = await CoursesAsync(5);
        await CreateAsync(c[0], c[1]);                 // 0 → 1
        await CreateAsync(c[1], c[2]);                 // 1 → 2

        await FailsAsync(() => CreateAsync(c[1], c[0]), 409, AdvErrorCodes.PrerequisiteCycle);                       // doğrudan
        await FailsAsync(() => CreateAsync(c[2], c[0], PrerequisiteKind.Soft), 409, AdvErrorCodes.PrerequisiteCycle); // dolaylı; Soft da sayılır

        // Elmas döngü değildir: 0 → 3, 3 → 2 (0'dan 2'ye iki yol).
        await CreateAsync(c[0], c[3]);
        await CreateAsync(c[3], c[2]);
        await CreateAsync(c[4], c[0]);                 // 4 → 0 → ... döngü yok
        Assert.Equal(5, (await RulesAsync(c)).Length);
    }

    [Fact]
    public async Task Update_that_would_close_a_cycle_is_rejected_and_the_old_edge_is_ignored()
    {
        var c = await CoursesAsync(4);
        await CreateAsync(c[0], c[1]);                 // 0 → 1
        await CreateAsync(c[1], c[2]);                 // 1 → 2
        var edge = await CreateAsync(c[2], c[3]);      // 2 → 3

        await FailsAsync(() => WithServiceAsync(s => s.UpdateAsync(c[2], edge.Id, new(c[0], PrerequisiteKind.Hard, null, 1))),
            409, AdvErrorCodes.PrerequisiteCycle);
        Assert.Equal(c[3], (await RulesAsync(c[2])).Single().RequiredCourseId);

        // Döngü olmayan taşıma geçer: 1 → 2 kuralı 1 → 3'e taşınır (kuralın eski kenarı aramaya katılmaz).
        var oneToTwo = (await RulesAsync(c[1])).Single();
        var moved = await WithServiceAsync(s => s.UpdateAsync(c[1], oneToTwo.Id, new(c[3], PrerequisiteKind.Soft, null, 1)));
        Assert.Equal((c[3], 2L), (moved.RequiredCourseId, moved.Version));
    }

    [Fact]
    public async Task Concurrent_writes_that_together_would_form_a_cycle_have_exactly_one_winner()
    {
        for (var round = 0; round < 5; round++)
        {
            var c = await CoursesAsync(3);
            await CreateAsync(c[0], c[1]);             // 0 → 1
            // 1 → 2 ve 2 → 0 farklı ders çiftleri: tek başına ikisi de geçerli, birlikte döngü.
            using var start = new Barrier(2);
            async Task<AppException?> Try(int course, int required)
            {
                await using var writer = new Writer(fixture);
                start.SignalAndWait();
                try { await writer.Service.CreateAsync(course, new(required, PrerequisiteKind.Hard, null)); return null; }
                catch (AppException ex) { return ex; }
            }

            var results = await Task.WhenAll(Task.Run(() => Try(c[1], c[2])), Task.Run(() => Try(c[2], c[0]))).WaitAsync(NoDeadlock);

            Assert.Single(results, r => r is null);
            Assert.Equal(AdvErrorCodes.PrerequisiteCycle, Assert.Single(results, r => r is not null)!.Code);
            Assert.Equal(2, (await RulesAsync(c)).Length);
        }
    }

    [Fact]
    public async Task Concurrent_updates_with_the_same_version_have_exactly_one_winner()
    {
        var (course, required) = (await CourseAsync(), await CourseAsync());
        var rule = await CreateAsync(course, required);
        using var start = new Barrier(6);

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => Task.Run(async () =>
        {
            await using var writer = new Writer(fixture);
            start.SignalAndWait();
            try { return (Rule: await writer.Service.UpdateAsync(course, rule.Id, new(required, PrerequisiteKind.Soft, $"yazar {i}", 1)), Error: (AppException?)null); }
            catch (AppException ex) { return (Rule: (PrerequisiteRuleInfo?)null, Error: ex); }
        }))).WaitAsync(NoDeadlock);

        var winner = Assert.Single(results, r => r.Rule is not null).Rule!;
        Assert.Equal(2, winner.Version);
        Assert.All(results.Where(r => r.Error is not null), r => Assert.Equal("version_conflict", r.Error!.Code));
        Assert.Equal((winner.Note, 2L), (await RulesAsync(course)).Select(r => (r.Note, r.Version)).Single());
    }

    // ------------------------------------------------------------- Kilit sırası

    [Fact]
    public async Task Writes_on_unrelated_courses_wait_for_the_global_graph_lock()
    {
        var (course, required) = (await CourseAsync(), await CourseAsync());
        await using var holder = fixture.Database.CreateAdvContext();
        await using var tx = await holder.Database.BeginTransactionAsync();
        await AdvPrerequisiteGraphLock.AcquireAsync(holder, default);

        await using var writer = new Writer(fixture);
        var create = writer.Service.CreateAsync(course, new(required, PrerequisiteKind.Hard, null));
        Assert.NotSame(create, await Task.WhenAny(create, Task.Delay(Blocked)));
        await tx.CommitAsync();
        Assert.Equal(1, (await create.WaitAsync(NoDeadlock)).Version);
    }

    [Fact]
    public async Task Write_waits_for_k1_of_the_highest_course_and_mixed_adv_writers_do_not_deadlock()
    {
        var c = await CoursesAsync(4);
        var high = c.Max();
        await using (var holder = fixture.Database.CreateAdvContext())
        await using (var tx = await holder.Database.BeginTransactionAsync())
        {
            await AdvCourseCapacityLock.AcquireAsync(holder, high, default);   // ör. kontenjan kapısı ya da ayar yazımı
            await using var writer = new Writer(fixture);
            var create = writer.Service.CreateAsync(c.Min(), new(high, PrerequisiteKind.Hard, null));
            Assert.NotSame(create, await Task.WhenAny(create, Task.Delay(Blocked)));
            await tx.CommitAsync();
            await create.WaitAsync(NoDeadlock);
        }

        // Ön koşul yazımları (grafik → K1 → yaşam döngüsü) ile ayar yazımları (K1 → yaşam döngüsü) karışık ve eşzamanlı.
        var tasks = new List<Task>();
        for (var i = 0; i < 4; i++)
        {
            var (course, required) = (c[i], c[(i + 2) % 4]);
            tasks.Add(Task.Run(async () =>
            {
                await using var writer = new Writer(fixture);
                try { await writer.Service.CreateAsync(course, new(required, PrerequisiteKind.Soft, null)); }
                catch (AppException ex) when (ex.Code is AdvErrorCodes.PrerequisiteCycle or AdvErrorCodes.PrerequisiteDuplicate) { }
            }));
            var settingsCourse = c[i];
            tasks.Add(Task.Run(async () =>
            {
                await using var adv = fixture.Database.CreateAdvContext();
                await using var crs = fixture.Database.CreateContext();
                var service = new AdvCourseAdvisingSettingsService(adv, crs);
                var current = await service.GetAsync(settingsCourse);
                try { await service.UpdateAsync(settingsCourse, new(5, false, current.Version)); }
                catch (AppException ex) when (ex.Code == "version_conflict") { }
            }));
        }
        await Task.WhenAll(tasks).WaitAsync(NoDeadlock);
    }

    // ------------------------------------------------------------- U-8 ders silme

    private async Task DeleteCourseAsync(int courseId)
    {
        await using var adv = fixture.Database.CreateAdvContext();
        await using var crs = fixture.Database.CreateContext();
        await new CrsService(crs, deletionGuard: new AdvCourseDeletionGuard(adv, crs)).DeleteCourseAsync(courseId);
    }

    [Fact]
    public async Task Required_course_deleted_while_create_waits_leaves_no_rule()
    {
        var (course, required) = (await CourseAsync(), await CourseAsync());
        await using var holderAdv = fixture.Database.CreateAdvContext();
        await using var holderCrs = fixture.Database.CreateContext();
        await using (var advTx = await holderAdv.Database.BeginTransactionAsync())
        await using (var crsTx = await holderCrs.Database.BeginTransactionAsync())
        {
            // Silme korumasının kilitleri: K1 (ADV) → yaşam döngüsü (CRS).
            await AdvCourseLifecycleLock.AcquireForDeletionAsync(holderAdv, holderCrs, required, default);
            await using var writer = new Writer(fixture);
            var create = writer.Service.CreateAsync(course, new(required, PrerequisiteKind.Hard, null));
            Assert.NotSame(create, await Task.WhenAny(create, Task.Delay(Blocked)));
            await holderCrs.Courses.Where(x => x.Id == required).ExecuteDeleteAsync();
            await crsTx.CommitAsync();
            await advTx.CommitAsync();
            await FailsAsync(() => create.WaitAsync(NoDeadlock), 404, AdvErrorCodes.CourseNotFound);
        }
        Assert.Empty(await RulesAsync(course));
    }

    [Fact]
    public async Task Deletion_does_not_wait_for_the_graph_lock_and_a_waiting_create_then_sees_it()
    {
        var (course, required) = (await CourseAsync(), await CourseAsync());
        await using var holder = fixture.Database.CreateAdvContext();
        await using (var tx = await holder.Database.BeginTransactionAsync())
        {
            await AdvPrerequisiteGraphLock.AcquireAsync(holder, default);
            await using var writer = new Writer(fixture);
            var create = writer.Service.CreateAsync(course, new(required, PrerequisiteKind.Hard, null));
            await DeleteCourseAsync(required).WaitAsync(NoDeadlock);   // grafik kilidi tutulurken tamamlanır
            await tx.CommitAsync();
            await FailsAsync(() => create.WaitAsync(NoDeadlock), 404, AdvErrorCodes.CourseNotFound);
        }
        Assert.Empty(await RulesAsync(course));
    }

    [Fact]
    public async Task Committed_rule_blocks_deleting_its_required_course_and_deleting_the_rule_unblocks_it()
    {
        var (course, required) = (await CourseAsync(), await CourseAsync());
        var rule = await CreateAsync(course, required);

        var blocked = await Assert.ThrowsAsync<CrsConflictException>(() => DeleteCourseAsync(required));
        Assert.Equal(ICourseDeletionGuard.PrerequisiteConflict, blocked.Code);

        await WithServiceAsync(async s => { await s.DeleteAsync(course, rule.Id, 1); return 0; });
        await DeleteCourseAsync(required);
        await using var crs = fixture.Database.CreateContext();
        Assert.False(await crs.Courses.AnyAsync(x => x.Id == required));
    }

    [Fact]
    public async Task Course_deleted_while_update_or_delete_waits_returns_404_and_changes_nothing()
    {
        var (course, required) = (await CourseAsync(), await CourseAsync());
        var rule = await CreateAsync(course, required);
        await using var holderAdv = fixture.Database.CreateAdvContext();
        await using var holderCrs = fixture.Database.CreateContext();
        await using (var advTx = await holderAdv.Database.BeginTransactionAsync())
        await using (var crsTx = await holderCrs.Database.BeginTransactionAsync())
        {
            await AdvCourseLifecycleLock.AcquireForDeletionAsync(holderAdv, holderCrs, course, default);
            await using var updater = new Writer(fixture);
            var update = updater.Service.UpdateAsync(course, rule.Id, new(required, PrerequisiteKind.Soft, null, 1));
            Assert.NotSame(update, await Task.WhenAny(update, Task.Delay(Blocked)));
            await holderCrs.Courses.Where(x => x.Id == course).ExecuteDeleteAsync();
            await crsTx.CommitAsync();
            await advTx.CommitAsync();
            await FailsAsync(() => update.WaitAsync(NoDeadlock), 404, "not_found");
        }
        await FailsAsync(() => WithServiceAsync(async s => { await s.DeleteAsync(course, rule.Id, 1); return 0; }), 404, "not_found");
        Assert.Equal([(PrerequisiteKind.Hard, 1L)], (await RulesAsync(course)).Select(r => (r.Kind, r.Version)));   // temizliği ADV olayı yapar
    }

    [Fact]
    public async Task Courses_with_a_pending_deletion_job_are_treated_as_missing()
    {
        var (course, required) = (await CourseAsync(), await CourseAsync());
        await using (var crs = fixture.Database.CreateContext())
            await crs.Database.ExecuteSqlAsync($"""
                INSERT INTO crs_course_deletion_jobs ("Id", "CourseId", "State") VALUES ({Guid.NewGuid()}, {required}, 1)
                """);
        await FailsAsync(() => CreateAsync(course, required), 404, AdvErrorCodes.CourseNotFound);
        await FailsAsync(() => CreateAsync(required, course), 404, "not_found");
        await FailsAsync(() => WithServiceAsync(s => s.ListAsync(required)), 404, "not_found");
    }
}
