using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Domain.Advising;
using Moodle.Domain.Courses;
using static Moodle.IntegrationTests.CrsApiTestSupport;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): ADV 1 öğrenci kayıt talebi API'si gerçek PostgreSQL'de (CRS ve ADV aynı veritabanında, K1).
/// Uçlar: <c>GET /courses/{id}/enrollment-eligibility</c>, <c>POST /courses/{id}/enrollment-requests</c>,
/// <c>GET /enrollment-requests/mine</c>, <c>GET /enrollment-requests/{id}</c>.
/// K4 testleri <see cref="CrsRolePolicy"/> ile gerçek kuralı uygular: ders rolü CRS'den, karar <see cref="CapabilityRules"/>'tan.
/// </summary>
public sealed class AdvStudentApiTests(CrsApiFixture fixture) : IClassFixture<CrsApiFixture>
{
    private static int _nextUser = 90_000;
    private static int NextUser() => Interlocked.Increment(ref _nextUser);

    private static string Eligibility(int courseId) => $"/api/v1/courses/{courseId}/enrollment-eligibility";
    private static string Submit(int courseId) => $"/api/v1/courses/{courseId}/enrollment-requests";
    private const string Mine = "/api/v1/enrollment-requests/mine";
    private static string Detail(int requestId) => $"/api/v1/enrollment-requests/{requestId}";

    /// <summary>
    /// <c>AuthAccessPolicy</c> ile aynı karar yolu, Identity olmadan: ders bağlamında etkin rol CRS'nin
    /// <see cref="IEnrolmentQuery.FindActiveRoleAsync"/>'inden, karar <see cref="CapabilityRules.Evaluate"/>'ten.
    /// </summary>
    private sealed class CrsRolePolicy(IEnrolmentQuery enrolments, IReadOnlyDictionary<int, string[]> systemRoles) : IAccessPolicy
    {
        public async Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default)
        {
            var roles = (systemRoles.TryGetValue(userId, out var r) ? r : []).ToHashSet();
            var courseRole = context.Level == ContextLevel.Course
                ? await enrolments.FindActiveRoleAsync(userId, context.InstanceId, ct)
                : null;
            return CapabilityRules.Evaluate(capability, roles, courseRole);
        }
    }

    /// <summary>Gerçek K4 kuralıyla çalışan istemci; <paramref name="systemRoles"/> verilmezse kullanıcının sistem rolü yoktur.</summary>
    private WebApplicationFactory<Program> Factory(int userId, params string[] systemRoles)
    {
        var roles = new Dictionary<int, string[]> { [userId] = systemRoles };
        return fixture.CreateFactory(userId: userId).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAccessPolicy>();
            services.AddScoped<IAccessPolicy>(sp => new CrsRolePolicy(sp.GetRequiredService<IEnrolmentQuery>(), roles));
        }));
    }

    private async Task<int> CourseAsync(string name = "ADV öğrenci dersi", bool visible = true, int? max = null, bool approval = false)
    {
        await using var db = fixture.Database.CreateContext();
        var category = new CourseCategory { Name = "ADV öğrenci " + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var course = new Course { CategoryId = category.Id, FullName = name, ShortName = "AO-" + Guid.NewGuid().ToString("N")[..12], Visible = visible };
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        if (max is not null || approval)
            await AdvAsync(a => a.CourseCapacities.Add(new() { CourseId = course.Id, MaxActiveStudents = max, RequiresAdvisorApproval = approval, Version = 1 }));
        return course.Id;
    }

    private async Task AdvAsync(Action<Moodle.Infrastructure.Advising.AdvDbContext> seed)
    {
        await using var adv = fixture.Database.CreateAdvContext();
        seed(adv);
        await adv.SaveChangesAsync();
    }

    private async Task EnrolAsync(int courseId, int userId, string role = "Student", bool suspended = false)
    {
        await using var db = fixture.Database.CreateContext();
        db.Enrolments.Add(new CourseEnrolment { CourseId = courseId, UserId = userId, Role = role, Suspended = suspended });
        await db.SaveChangesAsync();
    }

    private async Task<int> RequestCountAsync(int courseId)
    {
        await using var adv = fixture.Database.CreateAdvContext();
        return await adv.EnrolmentRequests.CountAsync(r => r.CourseId == courseId);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    [Fact]
    public async Task Visibility_hidden_hard_rule_blocks_without_disclosing_its_details()
    {
        const string hiddenName = "HardVisibilitySecret";
        var hidden = await CourseAsync(hiddenName, visible: false);
        var visible = await CourseAsync("VisiblePrerequisite");
        var course = await CourseAsync();
        await AdvAsync(a => a.PrerequisiteRules.AddRange(
            new PrerequisiteRule { CourseId = course, RequiredCourseId = hidden, Kind = PrerequisiteKind.Hard, Note = "SecretHardNote", Version = 1 },
            new PrerequisiteRule { CourseId = course, RequiredCourseId = visible, Kind = PrerequisiteKind.Hard, Note = "VisibleNote", Version = 1 }));

        var teacher = NextUser();
        await EnrolAsync(course, teacher, role: "Teacher");
        using (var teacherFactory = Factory(teacher))
        using (var teacherClient = teacherFactory.CreateClient())
        {
            var rules = (await JsonAsync(await teacherClient.GetAsync(Eligibility(course)), HttpStatusCode.OK))
                .GetProperty("prerequisites").GetProperty("unmetHard");
            Assert.Equal(visible, Assert.Single(rules.EnumerateArray()).GetProperty("requiredCourseId").GetInt32());
        }

        var student = NextUser();
        using var factory = Factory(student);
        using var client = factory.CreateClient();
        var eligibility = await JsonAsync(await client.GetAsync(Eligibility(course)), HttpStatusCode.OK);
        Assert.False(eligibility.GetProperty("canSubmit").GetBoolean());
        var prerequisites = eligibility.GetProperty("prerequisites");
        Assert.False(prerequisites.GetProperty("hardSatisfied").GetBoolean());
        Assert.True(prerequisites.GetProperty("hasHiddenHardPrerequisite").GetBoolean());
        Assert.False(prerequisites.GetProperty("hasHiddenSoftPrerequisite").GetBoolean());
        Assert.Equal(PrerequisiteVisibility.HiddenMessage, prerequisites.GetProperty("hiddenPrerequisiteMessage").GetString());
        Assert.Equal(visible, Assert.Single(prerequisites.GetProperty("unmetHard").EnumerateArray())
            .GetProperty("requiredCourseId").GetInt32());
        Assert.DoesNotContain("SecretHardNote", prerequisites.ToString());

        var failure = await JsonAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.UnprocessableEntity);
        var error = failure.GetProperty("error");
        Assert.Equal(AdvErrorCodes.PrerequisiteNotMet, error.GetProperty("code").GetString());
        var message = error.GetProperty("message").GetString()!;
        Assert.Contains(PrerequisiteVisibility.HiddenMessage, message);
        Assert.Contains("VisiblePrerequisite", message);
        Assert.DoesNotContain(hiddenName, message);
        Assert.DoesNotContain(hidden.ToString(), message);
        Assert.DoesNotContain("SecretHardNote", message);
        Assert.Equal(0, await RequestCountAsync(course));

        await AdvAsync(a => a.CompletedCourses.Add(new CompletedCourse
        {
            StudentUserId = student, CourseId = visible, CompletedAt = DateTimeOffset.UtcNow, Source = CompletionSource.Manual
        }));
        var onlyHidden = await JsonAsync(await client.GetAsync(Eligibility(course)), HttpStatusCode.OK);
        Assert.False(onlyHidden.GetProperty("canSubmit").GetBoolean());
        Assert.False(onlyHidden.GetProperty("prerequisites").GetProperty("hardSatisfied").GetBoolean());
        Assert.Empty(onlyHidden.GetProperty("prerequisites").GetProperty("unmetHard").EnumerateArray());
        var hiddenFailure = await JsonAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.UnprocessableEntity);
        Assert.Equal(PrerequisiteVisibility.HiddenMessage, hiddenFailure.GetProperty("error").GetProperty("message").GetString());
        Assert.Equal(0, await RequestCountAsync(course));

        using var managerFactory = Factory(NextUser(), CapabilityRules.SiteAdmin);
        using var manager = managerFactory.CreateClient();
        var allowed = (await JsonAsync(await manager.GetAsync(Eligibility(course)), HttpStatusCode.OK)).GetProperty("prerequisites");
        Assert.False(allowed.GetProperty("hasHiddenHardPrerequisite").GetBoolean());
        Assert.Contains(allowed.GetProperty("unmetHard").EnumerateArray(), row =>
            row.GetProperty("requiredCourseId").GetInt32() == hidden && row.GetProperty("note").GetString() == "SecretHardNote");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Visibility_soft_warning_is_masked_in_creation_and_recovery(bool recover)
    {
        var hidden = await CourseAsync("SoftVisibilitySecret", visible: false);
        var course = await CourseAsync(approval: !recover);
        await AdvAsync(a => a.PrerequisiteRules.Add(new PrerequisiteRule
        {
            CourseId = course, RequiredCourseId = hidden, Kind = PrerequisiteKind.Soft, Note = "SecretSoftNote", Version = 1
        }));
        var student = NextUser();
        if (recover)
        {
            await PendingAsync(course, student);
            await EnrolAsync(course, student);
        }

        using var factory = Factory(student);
        using var client = factory.CreateClient();
        var eligibility = (await JsonAsync(await client.GetAsync(Eligibility(course)), HttpStatusCode.OK)).GetProperty("prerequisites");
        Assert.True(eligibility.GetProperty("hardSatisfied").GetBoolean());
        Assert.True(eligibility.GetProperty("hasHiddenSoftPrerequisite").GetBoolean());
        Assert.Empty(eligibility.GetProperty("unmetSoft").EnumerateArray());
        var result = await JsonAsync(await client.PostAsync(Submit(course), null), recover ? HttpStatusCode.OK : HttpStatusCode.Created);
        Assert.Empty(result.GetProperty("softWarnings").EnumerateArray());
        Assert.True(result.GetProperty("hasHiddenSoftPrerequisite").GetBoolean());
        Assert.Equal(PrerequisiteVisibility.HiddenMessage, result.GetProperty("hiddenPrerequisiteMessage").GetString());
        Assert.DoesNotContain("SecretSoftNote", result.ToString());
        Assert.DoesNotContain("SoftVisibilitySecret", result.ToString());
    }

    [Fact]
    public async Task Visibility_legacy_recovery_reason_is_redacted_without_overwriting_history_or_manual_reasons()
    {
        const string manualText = "Manuel gerekce korunur";
        const string legacy = "Kurtarma: talep mevcut CRS kaydıyla uyumlu hale getirildi, yeni kayıt kararı değildir. Kilit altında tespit edilen ihlal: kontenjan aşımı (sayılan 2/1); zorunlu ön koşul sağlanmıyor (LegacySecret 714290; kontenjan aşımı (sayılan 9/1)).";
        var student = NextUser();
        var course = await CourseAsync();
        var recovered = new EnrolmentRequest
        {
            CourseId = course, StudentUserId = student, Status = EnrolmentRequestStatus.AutoApproved,
            DecidedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, Reason = legacy, Version = 2
        };
        var manual = new EnrolmentRequest
        {
            CourseId = course, StudentUserId = student, Status = EnrolmentRequestStatus.Rejected,
            DecidedByUserId = NextUser(), DecidedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow,
            RequiresAdvisorApproval = true, Reason = manualText, Version = 2
        };
        await AdvAsync(a => a.EnrolmentRequests.AddRange(recovered, manual));
        using var factory = Factory(student);
        using var client = factory.CreateClient();
        var list = await JsonAsync(await client.GetAsync(Mine), HttpStatusCode.OK);
        var reason = list.EnumerateArray().Single(row => row.GetProperty("id").GetInt32() == recovered.Id).GetProperty("reason").GetString()!;
        Assert.Contains("kontenjan aşımı (sayılan 2/1)", reason);
        Assert.Contains("zorunlu ön koşul sağlanmıyor", reason);
        Assert.DoesNotContain(PrerequisiteVisibility.HiddenMessage, reason);
        Assert.DoesNotContain("LegacySecret", reason);
        Assert.DoesNotContain("714290", reason);
        Assert.DoesNotContain("9/1", reason);
        Assert.Equal(reason, (await JsonAsync(await client.GetAsync(Detail(recovered.Id)), HttpStatusCode.OK)).GetProperty("reason").GetString());
        Assert.Equal(manualText, (await JsonAsync(await client.GetAsync(Detail(manual.Id)), HttpStatusCode.OK)).GetProperty("reason").GetString());
        await using var adv = fixture.Database.CreateAdvContext();
        Assert.Equal(legacy, (await adv.EnrolmentRequests.FindAsync(recovered.Id))!.Reason);
    }

    // ------------------------------------------------------------- kimlik ve K4 yetkisi

    [Fact]
    public async Task All_endpoints_require_a_session()
    {
        var course = await CourseAsync();
        using var factory = fixture.CreateFactory(authenticated: false);
        using var client = factory.CreateClient();

        await AssertErrorAsync(await client.GetAsync(Eligibility(course)), HttpStatusCode.Unauthorized, "not_authenticated");
        await AssertErrorAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Unauthorized, "not_authenticated");
        await AssertErrorAsync(await client.GetAsync(Mine), HttpStatusCode.Unauthorized, "not_authenticated");
        await AssertErrorAsync(await client.GetAsync(Detail(1)), HttpStatusCode.Unauthorized, "not_authenticated");
        Assert.Equal(0, await RequestCountAsync(course));
    }

    [Fact]
    public async Task Submit_asks_adv_request_create_in_the_course_context_and_denial_leaves_no_request()
    {
        var course = await CourseAsync();
        var asked = new ConcurrentBag<(string Capability, ContextRef Context)>();
        using var factory = fixture.CreateFactory(userId: NextUser(), permission: (capability, context) => { asked.Add((capability, context)); return false; });
        using var client = factory.CreateClient();

        await AssertErrorAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal((CapabilityRules.AdvRequestCreate, ContextRef.ForCourse(course)), Assert.Single(asked));
        Assert.Equal(0, await RequestCountAsync(course));

        // Uygunluk 403 vermez; aynı yetenek sonucunu gösterir, CanSubmit false olur.
        var eligibility = await JsonAsync(await client.GetAsync(Eligibility(course)), HttpStatusCode.OK);
        Assert.False(eligibility.GetProperty("requestCreateAllowed").GetBoolean());
        Assert.False(eligibility.GetProperty("canSubmit").GetBoolean());
    }

    [Fact]
    public async Task K4_users_with_an_active_role_in_the_course_and_site_managers_cannot_request()
    {
        var course = await CourseAsync();
        int student = NextUser(), teacher = NextUser(), manager = NextUser();
        await EnrolAsync(course, student);
        await EnrolAsync(course, teacher, role: "Teacher");

        foreach (var (user, roles) in new[] { (student, Array.Empty<string>()), (teacher, []), (manager, new[] { CapabilityRules.Manager }) })
        {
            using var factory = Factory(user, roles);
            using var client = factory.CreateClient();
            await AssertErrorAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Forbidden, "forbidden");

            var eligibility = await JsonAsync(await client.GetAsync(Eligibility(course)), HttpStatusCode.OK);
            Assert.False(eligibility.GetProperty("requestCreateAllowed").GetBoolean());
            Assert.False(eligibility.GetProperty("canSubmit").GetBoolean());
        }
        Assert.Equal(0, await RequestCountAsync(course));

        // Etkin Student için ADV gerekçesi de görünür kalır.
        using var studentFactory = Factory(student);
        using var studentClient = studentFactory.CreateClient();
        Assert.True((await JsonAsync(await studentClient.GetAsync(Eligibility(course)), HttpStatusCode.OK))
            .GetProperty("alreadyActiveStudent").GetBoolean());
    }

    [Fact]
    public async Task K4_does_not_reveal_unknown_or_hidden_courses_to_unrelated_users()
    {
        var hidden = await CourseAsync(visible: false);
        using var factory = Factory(NextUser());
        using var client = factory.CreateClient();

        // Dersle ilişkisi olmayan kullanıcı K4'ten geçer; varlık ve görünürlük servisin 404'üdür (403 değil).
        await AssertErrorAsync(await client.PostAsync(Submit(hidden), null), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await client.PostAsync(Submit(int.MaxValue), null), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await client.GetAsync(Eligibility(hidden)), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await client.GetAsync(Eligibility(int.MaxValue)), HttpStatusCode.NotFound, "not_found");
        Assert.Equal(0, await RequestCountAsync(hidden));
    }

    [Fact]
    public async Task Suspended_enrolment_has_no_active_role_so_k4_allows_and_the_service_reports_the_conflict()
    {
        var course = await CourseAsync();
        var user = NextUser();
        await EnrolAsync(course, user, suspended: true);
        using var factory = Factory(user);
        using var client = factory.CreateClient();

        await AssertErrorAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Conflict, AdvErrorCodes.EnrolmentConflict);
        var eligibility = await JsonAsync(await client.GetAsync(Eligibility(course)), HttpStatusCode.OK);
        Assert.True(eligibility.GetProperty("requestCreateAllowed").GetBoolean());
        Assert.True(eligibility.GetProperty("hasConflictingEnrolment").GetBoolean());
        Assert.False(eligibility.GetProperty("canSubmit").GetBoolean());
    }

    // ------------------------------------------------------------- öğrenci veri kapsamı

    [Fact]
    public async Task Student_cannot_be_selected_in_the_query_or_the_body()
    {
        var course = await CourseAsync();
        var user = NextUser();
        using var factory = Factory(user);
        using var client = factory.CreateClient();
        var other = NextUser();

        await AssertErrorAsync(await client.GetAsync($"{Eligibility(course)}?studentUserId={other}"), HttpStatusCode.BadRequest, "student_selection_not_allowed");
        await AssertErrorAsync(await client.PostAsync($"{Submit(course)}?studentUserId={other}", null), HttpStatusCode.BadRequest, "student_selection_not_allowed");
        await AssertErrorAsync(await client.PostAsJsonAsync(Submit(course), new { studentUserId = other }), HttpStatusCode.BadRequest, "student_selection_not_allowed");
        await AssertErrorAsync(await client.GetAsync($"{Mine}?studentUserId={other}"), HttpStatusCode.BadRequest, "student_selection_not_allowed");
        await AssertErrorAsync(await client.GetAsync($"{Detail(1)}?userId={other}"), HttpStatusCode.BadRequest, "student_selection_not_allowed");
        Assert.Equal(0, await RequestCountAsync(course));
    }

    [Fact]
    public async Task Requests_are_listed_only_for_their_owner_and_detail_is_hidden_from_unrelated_users()
    {
        var course = await CourseAsync(approval: true);
        int owner = NextUser(), stranger = NextUser(), advisor = NextUser();
        await AdvAsync(a => a.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUserId = advisor, StudentUserId = owner, AssignedAt = DateTimeOffset.UtcNow, Active = true }));

        int requestId;
        using (var factory = Factory(owner))
        using (var client = factory.CreateClient())
        {
            var created = await JsonAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Created);
            requestId = created.GetProperty("request").GetProperty("id").GetInt32();
        }

        using (var factory = Factory(stranger))
        using (var client = factory.CreateClient())
        {
            Assert.Equal(0, (await JsonAsync(await client.GetAsync(Mine), HttpStatusCode.OK)).GetArrayLength());
            await AssertErrorAsync(await client.GetAsync(Detail(requestId)), HttpStatusCode.NotFound, "not_found"); // varlık sızdırılmaz
        }

        // K4 görünürlüğü servisten gelir: öğrencinin etkin danışmanı ve site yöneticisi detayı görür.
        foreach (var (user, roles) in new[] { (advisor, Array.Empty<string>()), (NextUser(), new[] { CapabilityRules.SiteAdmin }) })
        {
            using var factory = Factory(user, roles);
            using var client = factory.CreateClient();
            Assert.Equal(owner, (await JsonAsync(await client.GetAsync(Detail(requestId)), HttpStatusCode.OK)).GetProperty("studentUserId").GetInt32());
            Assert.Equal(0, (await JsonAsync(await client.GetAsync(Mine), HttpStatusCode.OK)).GetArrayLength()); // "mine" yalnızca kendi talepleri
        }

        using var ownerFactory = Factory(owner);
        using var ownerClient = ownerFactory.CreateClient();
        await AssertErrorAsync(await ownerClient.GetAsync(Detail(int.MaxValue)), HttpStatusCode.NotFound, "not_found");
    }

    // ------------------------------------------------------------- başarılı akışlar

    [Fact]
    public async Task Auto_approval_returns_201_with_location_soft_warnings_and_an_audited_enrolment()
    {
        int soft = await CourseAsync("Önerilen Matematik"), course = await CourseAsync();
        await AdvAsync(a => a.PrerequisiteRules.Add(new PrerequisiteRule { CourseId = course, RequiredCourseId = soft, Kind = PrerequisiteKind.Soft, Version = 1 }));
        var user = NextUser();
        using var factory = Factory(user);
        using var client = factory.CreateClient();

        var before = await JsonAsync(await client.GetAsync(Eligibility(course)), HttpStatusCode.OK);
        Assert.True(before.GetProperty("canSubmit").GetBoolean());
        Assert.Equal(1, before.GetProperty("prerequisites").GetProperty("unmetSoft").GetArrayLength());

        var response = await client.PostAsync(Submit(course), null);
        var body = await JsonAsync(response, HttpStatusCode.Created);
        var request = body.GetProperty("request");
        var id = request.GetProperty("id").GetInt32();
        Assert.Equal($"/api/v1/enrollment-requests/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal((int)EnrolmentRequestStatus.AutoApproved, request.GetProperty("status").GetInt32());
        Assert.Equal(user, request.GetProperty("studentUserId").GetInt32());
        Assert.Equal(soft, Assert.Single(body.GetProperty("softWarnings").EnumerateArray()).GetProperty("requiredCourseId").GetInt32());

        await using (var db = fixture.Database.CreateContext())
        {
            var enrolment = await db.Enrolments.SingleAsync(e => e.CourseId == course && e.UserId == user);
            Assert.Equal(("Student", user), (enrolment.Role, enrolment.EnrolledBy));   // ADV-BR-01: talebi veren öğrenci
        }

        Assert.Equal(id, (await JsonAsync(await client.GetAsync(Detail(id)), HttpStatusCode.OK)).GetProperty("id").GetInt32());
        Assert.Contains((await JsonAsync(await client.GetAsync(Mine), HttpStatusCode.OK)).EnumerateArray(), r => r.GetProperty("id").GetInt32() == id);

        // Artık derste etkin Student: K4 yeni talebi engeller.
        await AssertErrorAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Course_requiring_approval_creates_a_pending_request_and_a_second_submit_is_409()
    {
        var course = await CourseAsync(approval: true);
        var user = NextUser();
        using var factory = Factory(user);
        using var client = factory.CreateClient();

        var request = (await JsonAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Created)).GetProperty("request");
        Assert.Equal((int)EnrolmentRequestStatus.Pending, request.GetProperty("status").GetInt32());
        Assert.True(request.GetProperty("requiresAdvisorApproval").GetBoolean());

        await AssertErrorAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Conflict, AdvErrorCodes.RequestPending);
        var eligibility = await JsonAsync(await client.GetAsync(Eligibility(course)), HttpStatusCode.OK);
        Assert.Equal(request.GetProperty("id").GetInt32(), eligibility.GetProperty("pendingRequest").GetProperty("id").GetInt32());
        Assert.False(eligibility.GetProperty("canSubmit").GetBoolean());

        await using var db = fixture.Database.CreateContext();
        Assert.False(await db.Enrolments.AnyAsync(e => e.CourseId == course && e.UserId == user));
    }

    /// <summary>U-10: sabit sunucu saati; mikrosaniye altı kısım veritabanı hassasiyetine kırpılmalıdır.</summary>
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly DateTimeOffset ClockNow = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero).AddTicks(1_234_567);
    private static readonly DateTimeOffset ClockNowAtDatabasePrecision = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero).AddTicks(1_234_560);

    [Fact]
    public async Task Auto_approval_records_the_student_and_EnrolledAt_from_the_registered_TimeProvider()
    {
        var course = await CourseAsync();
        var user = NextUser();
        using var factory = Factory(user).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedClock(ClockNow));
        }));
        using var client = factory.CreateClient();

        var id = (await JsonAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Created))
            .GetProperty("request").GetProperty("id").GetInt32();

        Assert.Equal((EnrolmentRequestStatus.AutoApproved, 2L), await StateAsync(id));
        await using var db = fixture.Database.CreateContext();
        var enrolment = await db.Enrolments.AsNoTracking().SingleAsync(e => e.CourseId == course && e.UserId == user);
        Assert.Equal((user, ClockNowAtDatabasePrecision), (enrolment.EnrolledBy!.Value, enrolment.EnrolledAt!.Value));
    }

    // ------------------------------------------------------------- K4 ile yarım kalan otomatik onay (200 / 403)

    private async Task<int> PendingAsync(int courseId, int userId, bool approval = false)
    {
        var request = new EnrolmentRequest
        {
            CourseId = courseId, StudentUserId = userId, Status = EnrolmentRequestStatus.Pending, RequiresAdvisorApproval = approval,
            CreatedAt = DateTimeOffset.UtcNow, Version = 1,
        };
        await AdvAsync(a => a.EnrolmentRequests.Add(request));
        return request.Id;
    }

    private async Task<(EnrolmentRequestStatus Status, long Version)> StateAsync(int requestId)
    {
        await using var adv = fixture.Database.CreateAdvContext();
        var row = await adv.EnrolmentRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        return (row.Status, row.Version);
    }

    private async Task<int> EnrolmentCountAsync(int courseId)
    {
        await using var db = fixture.Database.CreateContext();
        return await db.Enrolments.CountAsync(e => e.CourseId == courseId);
    }

    [Fact]
    public async Task Half_finished_auto_approval_denied_by_k4_is_completed_with_200_and_no_new_row_or_enrolment()
    {
        var course = await CourseAsync();
        var student = NextUser();
        var id = await PendingAsync(course, student);
        await EnrolAsync(course, student);   // CRS kaydı yapılmış, talep güncellenememiş: K4 artık reddeder
        using var factory = Factory(student);
        using var client = factory.CreateClient();

        var response = await client.PostAsync(Submit(course), null);
        var request = (await JsonAsync(response, HttpStatusCode.OK)).GetProperty("request");
        Assert.Null(response.Headers.Location);                                      // yeni kaynak yok
        Assert.Equal(id, request.GetProperty("id").GetInt32());
        Assert.Equal((int)EnrolmentRequestStatus.AutoApproved, request.GetProperty("status").GetInt32());
        Assert.Equal((EnrolmentRequestStatus.AutoApproved, 2L), await StateAsync(id));
        Assert.Equal(1, await RequestCountAsync(course));
        Assert.Equal(1, await EnrolmentCountAsync(course));

        // Kurtarılacak talep kalmadı: K4'ün 403'ü geri gelir.
        await AssertErrorAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(1, await RequestCountAsync(course));
    }

    [Fact]
    public async Task Recovery_is_not_available_to_other_users_site_managers_or_requests_requiring_approval()
    {
        // Başka kullanıcı: derste öğretmen (K4 reddeder); öğrencinin yarım kalan talebine dokunamaz.
        var course = await CourseAsync();
        int owner = NextUser(), teacher = NextUser();
        var ownerRequest = await PendingAsync(course, owner);
        await EnrolAsync(course, owner);
        await EnrolAsync(course, teacher, role: "Teacher");
        using (var factory = Factory(teacher))
        using (var client = factory.CreateClient())
            await AssertErrorAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal((EnrolmentRequestStatus.Pending, 1L), await StateAsync(ownerRequest));

        // Site yöneticisi, kendi yarım kalan talebi ve etkin Student kaydı olsa da kurtarma yolunu kullanamaz.
        var manager = NextUser();
        var managerRequest = await PendingAsync(course, manager);
        await EnrolAsync(course, manager);
        using (var factory = Factory(manager, CapabilityRules.Manager))
        using (var client = factory.CreateClient())
            await AssertErrorAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal((EnrolmentRequestStatus.Pending, 1L), await StateAsync(managerRequest));

        // Danışman onayı gerektiren Pending talep kurtarılmaz (danışman kararı ADV 2'dedir).
        var approvalCourse = await CourseAsync(approval: true);
        var student = NextUser();
        var approvalRequest = await PendingAsync(approvalCourse, student, approval: true);
        await EnrolAsync(approvalCourse, student);
        using (var factory = Factory(student))
        using (var client = factory.CreateClient())
            await AssertErrorAsync(await client.PostAsync(Submit(approvalCourse), null), HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal((EnrolmentRequestStatus.Pending, 1L), await StateAsync(approvalRequest));
    }

    [Fact]
    public async Task Recovery_with_capacity_and_prerequisite_violations_returns_200_and_the_site_manager_sees_the_record()
    {
        int basics = await CourseAsync("Veri Yapıları", visible: false), course = await CourseAsync(max: 1);
        await AdvAsync(a => a.PrerequisiteRules.Add(new PrerequisiteRule { CourseId = course, RequiredCourseId = basics, Kind = PrerequisiteKind.Hard, Version = 1 }));
        var student = NextUser();
        var id = await PendingAsync(course, student);
        await EnrolAsync(course, student);
        await EnrolAsync(course, NextUser());   // sınır 1, sayılan 2 (öğrenci bir kez)

        using (var factory = Factory(student))
        using (var client = factory.CreateClient())
        {
            var request = (await JsonAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.OK)).GetProperty("request");
            Assert.Equal((int)EnrolmentRequestStatus.AutoApproved, request.GetProperty("status").GetInt32());
            Assert.Equal(JsonValueKind.Null, request.GetProperty("decidedByUserId").ValueKind);
        }

        using (var factory = Factory(NextUser(), CapabilityRules.SiteAdmin))
        using (var client = factory.CreateClient())
        {
            var reason = (await JsonAsync(await client.GetAsync(Detail(id)), HttpStatusCode.OK)).GetProperty("reason").GetString();
            Assert.Contains("kontenjan aşımı (sayılan 2/1)", reason);
            Assert.Contains("zorunlu ön koşul sağlanmıyor", reason);
            Assert.DoesNotContain(PrerequisiteVisibility.HiddenMessage, reason);
            Assert.DoesNotContain("Veri Yapıları", reason);
        }

        await using (var adv = fixture.Database.CreateAdvContext())
        {
            var persisted = (await adv.EnrolmentRequests.FindAsync(id))!.Reason!;
            Assert.DoesNotContain("Veri Yapıları", persisted);
            Assert.Contains("zorunlu ön koşul sağlanmıyor", persisted);
            Assert.DoesNotContain(PrerequisiteVisibility.HiddenMessage, persisted);
        }

        // Normal akış: yeni öğrenci aynı derse yine 422 alır.
        using (var factory = Factory(NextUser()))
        using (var client = factory.CreateClient())
            await AssertErrorAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.UnprocessableEntity, AdvErrorCodes.PrerequisiteNotMet);
        Assert.Equal(1, await RequestCountAsync(course));
        Assert.Equal(2, await EnrolmentCountAsync(course));
    }

    [Fact]
    public async Task Inactive_enrolment_with_a_half_finished_request_is_not_recovered()
    {
        var course = await CourseAsync();
        var student = NextUser();
        var id = await PendingAsync(course, student);
        await EnrolAsync(course, student, suspended: true);
        using var factory = Factory(student);
        using var client = factory.CreateClient();

        // Askıdaki kayıtta etkin rol yok: K4 izin verir, servis çakışmayı bildirir; talep tamamlanmaz.
        await AssertErrorAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Conflict, AdvErrorCodes.EnrolmentConflict);
        Assert.Equal((EnrolmentRequestStatus.Pending, 1L), await StateAsync(id));
    }

    [Fact]
    public async Task Recovery_on_a_course_being_deleted_is_409_course_deleted_and_leaves_the_request_pending()
    {
        var course = await CourseAsync();
        var student = NextUser();
        var id = await PendingAsync(course, student);
        await EnrolAsync(course, student);
        await using (var db = fixture.Database.CreateContext())
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO crs_course_deletion_jobs ("Id", "CourseId", "State") VALUES ({Guid.NewGuid()}, {course}, 1)
                """);
        using var factory = Factory(student);
        using var client = factory.CreateClient();

        // Silme sürerken öğrenci hâlâ etkin Student: K4 reddeder, kurtarma dersi kilit altında okur (ADV 2 ile aynı 409).
        await AssertErrorAsync(await client.PostAsync(Submit(course), null), HttpStatusCode.Conflict, AdvErrorCodes.CourseDeleted);
        Assert.Equal((EnrolmentRequestStatus.Pending, 1L), await StateAsync(id));
    }

    [Fact]
    public async Task Concurrent_recovery_posts_both_return_200_with_the_same_request_updated_once()
    {
        var course = await CourseAsync();
        var student = NextUser();
        var id = await PendingAsync(course, student);
        await EnrolAsync(course, student);
        using var factory = Factory(student);
        using var client = factory.CreateClient();

        var responses = await Task.WhenAll(client.PostAsync(Submit(course), null), client.PostAsync(Submit(course), null));
        foreach (var response in responses)
        {
            // Her iki istek de K4'ten önce aynı Pending talebi bulur; ikincisi talep kilidinde bekler ve tamamlanmış talebi
            // döndürür. İkincisi ilk commit'ten sonra başladıysa kurtarılacak talep kalmamıştır: 403.
            if (response.StatusCode == HttpStatusCode.Forbidden)
                await AssertErrorAsync(response, HttpStatusCode.Forbidden, "forbidden");
            else
                Assert.Equal(id, (await JsonAsync(response, HttpStatusCode.OK)).GetProperty("request").GetProperty("id").GetInt32());
        }
        Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal((EnrolmentRequestStatus.AutoApproved, 2L), await StateAsync(id));
        Assert.Equal(1, await RequestCountAsync(course));
        Assert.Equal(1, await EnrolmentCountAsync(course));
    }

    [Fact]
    public async Task Concurrent_new_submissions_create_one_request_with_201_and_never_a_second_row()
    {
        var course = await CourseAsync();
        var student = NextUser();
        using var factory = Factory(student);
        using var client = factory.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.PostAsync(Submit(course), null)));
        var created = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var id = (await JsonAsync(created, HttpStatusCode.Created)).GetProperty("request").GetProperty("id").GetInt32();
        Assert.Equal($"/api/v1/enrollment-requests/{id}", created.Headers.Location?.OriginalString);
        foreach (var other in responses.Where(r => r != created))
        {
            // Diğerleri: aynı talebi tamamlanmış olarak döndürür (200), bekleyen talebi görür (409 adv_request_pending),
            // K4'ü ilk gönderimin commit'inden önce geçip servis okumasında öğrenciyi etkin Student bulur (409
            // adv_already_enrolled; sıra Already_enrolled_after_k4_... testinde deterministik) ya da artık etkin Student olduğu
            // için K4'e takılır (403). Hiçbiri yeni satır ya da ikinci kayıt oluşturmaz.
            switch (other.StatusCode)
            {
                case HttpStatusCode.OK:
                    Assert.Null(other.Headers.Location);
                    Assert.Equal(id, (await JsonAsync(other, HttpStatusCode.OK)).GetProperty("request").GetProperty("id").GetInt32());
                    break;
                case HttpStatusCode.Conflict:
                    var code = (await JsonAsync(other, HttpStatusCode.Conflict)).GetProperty("error").GetProperty("code").GetString();
                    Assert.Contains(code, new[] { AdvErrorCodes.RequestPending, AdvErrorCodes.AlreadyEnrolled });
                    await AssertErrorAsync(other, HttpStatusCode.Conflict, code);
                    break;
                default:
                    await AssertErrorAsync(other, HttpStatusCode.Forbidden, "forbidden");
                    break;
            }
        }
        Assert.Equal((EnrolmentRequestStatus.AutoApproved, 2L), await StateAsync(id));
        Assert.Equal(1, await RequestCountAsync(course));
        Assert.Equal(1, await EnrolmentCountAsync(course));
    }

    /// <summary>
    /// K4'ün kararından hemen sonra, servis çağrılmadan önce bir kez <paramref name="afterAllowed"/>'ı çalıştırır. Eşzamanlı
    /// gönderim sırasını deterministik kurar: K4 eski durumu (etkin rol yok) görmüş, servis yeni durumu okur.
    /// </summary>
    private sealed class AfterK4Policy(IAccessPolicy inner, Func<Task> afterAllowed) : IAccessPolicy
    {
        private Func<Task>? _afterAllowed = afterAllowed;

        public async Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default)
        {
            var allowed = await inner.HasCapabilityAsync(userId, capability, context, ct);
            if (allowed && capability == CapabilityRules.AdvRequestCreate && Interlocked.Exchange(ref _afterAllowed, null) is { } hook)
                await hook();
            return allowed;
        }
    }

    [Fact]
    public async Task Already_enrolled_after_k4_when_a_concurrent_submission_commits_in_between_is_409_and_writes_nothing()
    {
        var course = await CourseAsync();
        var student = NextUser();
        HttpResponseMessage? concurrent = null;
        using var other = Factory(student);
        using var otherClient = other.CreateClient();
        var roles = new Dictionary<int, string[]> { [student] = [] };

        // B, K4'ü öğrencinin etkin rolü yokken geçer; servis çağrılmadan önce A'nın gönderimi otomatik onayla tamamlanır.
        using var factory = fixture.CreateFactory(userId: student).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAccessPolicy>();
            services.AddScoped<IAccessPolicy>(sp => new AfterK4Policy(
                new CrsRolePolicy(sp.GetRequiredService<IEnrolmentQuery>(), roles),
                async () => concurrent = await otherClient.PostAsync(Submit(course), null)));
        }));
        using var client = factory.CreateClient();

        var response = await client.PostAsync(Submit(course), null);

        var id = (await JsonAsync(concurrent!, HttpStatusCode.Created)).GetProperty("request").GetProperty("id").GetInt32();
        // Servis kontrol sırası: etkin Student ve bekleyen talep yok → 409 adv_already_enrolled (uygulama davranışı).
        await AssertErrorAsync(response, HttpStatusCode.Conflict, AdvErrorCodes.AlreadyEnrolled);
        Assert.Equal((EnrolmentRequestStatus.AutoApproved, 2L), await StateAsync(id));
        Assert.Equal(1, await RequestCountAsync(course));
        Assert.Equal(1, await EnrolmentCountAsync(course));
    }

    /// <summary>
    /// Yeni talep yazımından önce, K1 ve U-8 kilitleri alındıktan sonraki ilk danışma kilidi çağrısını bekletir. Eşzamanlı
    /// gönderimde ön kontrolleri (kayıt yok, Pending yok) geçmiş bir isteğin, başka bir gönderimin otomatik onayı commit
    /// edilene kadar kilit öncesinde kalmasını deterministik kurar.
    /// </summary>
    private sealed class PauseFirstAdvisoryLock : DbCommandInterceptor
    {
        private int _seen;
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private async Task PauseAsync(DbCommand command)
        {
            if (command.CommandText.Contains("pg_advisory_xact_lock", StringComparison.Ordinal) && Interlocked.Increment(ref _seen) == 1)
            {
                Reached.TrySetResult();
                await Release.Task;
            }
        }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await PauseAsync(command);
            return result;
        }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            await PauseAsync(command);
            return result;
        }
    }

    [Fact]
    public async Task Submission_that_passed_prechecks_before_a_concurrent_auto_approval_committed_is_409_and_writes_no_second_row()
    {
        var course = await CourseAsync();
        var student = NextUser();
        var pause = new PauseFirstAdvisoryLock();
        using var pausedFactory = Factory(student).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<Moodle.Infrastructure.Advising.AdvDbContext>(options => options.AddInterceptors(pause))));
        using var factory = Factory(student);
        using var pausedClient = pausedFactory.CreateClient();
        using var client = factory.CreateClient();

        // Bekletilen gönderim K4'ü ve servis ön kontrollerini geçti, yeni talep yazımının kilidinde duruyor.
        var paused = pausedClient.PostAsync(Submit(course), null);
        await pause.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30));
        HttpResponseMessage response;
        try
        {
            // Diğer gönderim Pending satırını yazar, otomatik onaylar ve CRS kaydını commit eder.
            var first = await client.PostAsync(Submit(course), null);
            var id = (await JsonAsync(first, HttpStatusCode.Created)).GetProperty("request").GetProperty("id").GetInt32();
            Assert.Equal((EnrolmentRequestStatus.AutoApproved, 2L), await StateAsync(id));
        }
        finally
        {
            pause.Release.TrySetResult();
            response = await paused;
        }

        // Kilit altında etkin Student kaydı görülür: ikinci satır ve ikinci 201 yok.
        await AssertErrorAsync(response, HttpStatusCode.Conflict, AdvErrorCodes.AlreadyEnrolled);
        Assert.Equal(1, await RequestCountAsync(course));
        Assert.Equal(1, await EnrolmentCountAsync(course));
    }

    // ------------------------------------------------------------- hata kodları

    [Fact]
    public async Task Service_error_codes_reach_the_client_unchanged()
    {
        int basics = await CourseAsync("Programlamaya Giriş"), target = await CourseAsync(), full = await CourseAsync(max: 1);
        await AdvAsync(a => a.PrerequisiteRules.Add(new PrerequisiteRule { CourseId = target, RequiredCourseId = basics, Kind = PrerequisiteKind.Hard, Version = 1 }));
        await EnrolAsync(full, NextUser());
        using var factory = Factory(NextUser());
        using var client = factory.CreateClient();

        var unmet = await client.PostAsync(Submit(target), null);
        await AssertErrorAsync(unmet, HttpStatusCode.UnprocessableEntity, AdvErrorCodes.PrerequisiteNotMet);
        var message = (await JsonAsync(unmet, HttpStatusCode.UnprocessableEntity)).GetProperty("error").GetProperty("message").GetString();
        Assert.Contains("Programlamaya Giriş", message);   // mesaj eksik dersi adıyla sayar
        Assert.False((await JsonAsync(await client.GetAsync(Eligibility(target)), HttpStatusCode.OK)).GetProperty("canSubmit").GetBoolean());

        await AssertErrorAsync(await client.PostAsync(Submit(full), null), HttpStatusCode.Conflict, AdvErrorCodes.CourseFull);
        var capacity = (await JsonAsync(await client.GetAsync(Eligibility(full)), HttpStatusCode.OK)).GetProperty("capacity");
        Assert.True(capacity.GetProperty("isFull").GetBoolean());

        Assert.Equal(0, await RequestCountAsync(target));
        Assert.Equal(0, await RequestCountAsync(full));
    }
}
