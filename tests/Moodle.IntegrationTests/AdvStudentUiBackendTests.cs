using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Domain.Advising;
using Moodle.Domain.Courses;
using Moodle.Web.Adv;
using Moodle.Web.Crs;
using Moodle.Web.Plan;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code). ADV 1 öğrenci arayüzünün gerçek backend ile ortak doğrulaması (WBS-4 §1.15): öğrenci
/// sayfalarının kullandığı <see cref="AdvStudentApiClient"/> ve <see cref="AdvCourseNames"/>, gizli ön koşul maskelemesini
/// (K9b) içeren gerçek API'ye gerçek PostgreSQL üzerinde bağlanır. Sayfaların karar verdiği model alanları
/// (<c>CanSubmit</c>, <c>HardSatisfied</c>, <c>HasHidden*</c>, <c>HasHalfFinishedRequest</c>, <c>Created</c>) ve öğrenciye
/// gösterilen hata mesajı burada gerçek yanıttan üretilir; aynı modellerin çizimi <c>AdvStudentUiTests</c>'tedir (bUnit).
/// Tarayıcı ve JS taşıması bu testin kapsamı dışındadır (node testleri ve nihai kabul).
/// </summary>
public sealed class AdvStudentUiBackendTests(CrsApiFixture fixture) : IClassFixture<CrsApiFixture>
{
    private static int _nextUser = 95_000;
    private static int NextUser() => Interlocked.Increment(ref _nextUser);

    /// <summary>Gerçek K4 kuralı: ders rolü CRS'den, karar <see cref="CapabilityRules"/>'tan (AdvStudentApiTests ile aynı yol).</summary>
    private sealed class CrsRolePolicy(IEnrolmentQuery enrolments) : IAccessPolicy
    {
        public async Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default)
        {
            var courseRole = context.Level == ContextLevel.Course
                ? await enrolments.FindActiveRoleAsync(userId, context.InstanceId, ct)
                : null;
            return CapabilityRules.Evaluate(capability, new HashSet<string>(), courseRole);
        }
    }

    private WebApplicationFactory<Program> Factory(int userId) =>
        fixture.CreateFactory(userId: userId).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAccessPolicy>();
            services.AddScoped<IAccessPolicy>(sp => new CrsRolePolicy(sp.GetRequiredService<IEnrolmentQuery>()));
        }));

    private async Task<int> CourseAsync(string name, bool visible = true, bool approval = false)
    {
        await using var db = fixture.Database.CreateContext();
        var category = new CourseCategory { Name = "ADV arayüz " + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var course = new Course { CategoryId = category.Id, FullName = name, ShortName = "AU-" + Guid.NewGuid().ToString("N")[..12], Visible = visible };
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        if (approval)
            await AdvAsync(a => a.CourseCapacities.Add(new() { CourseId = course.Id, RequiresAdvisorApproval = true, Version = 1 }));
        return course.Id;
    }

    private async Task AdvAsync(Action<Moodle.Infrastructure.Advising.AdvDbContext> seed)
    {
        await using var adv = fixture.Database.CreateAdvContext();
        seed(adv);
        await adv.SaveChangesAsync();
    }

    private Task RuleAsync(int course, int required, PrerequisiteKind kind, string note) => AdvAsync(a => a.PrerequisiteRules.Add(
        new PrerequisiteRule { CourseId = course, RequiredCourseId = required, Kind = kind, Note = note, Version = 1 }));

    private async Task EnrolAsync(int courseId, int userId, bool suspended = false)
    {
        await using var db = fixture.Database.CreateContext();
        db.Enrolments.Add(new CourseEnrolment { CourseId = courseId, UserId = userId, Role = "Student", Suspended = suspended });
        await db.SaveChangesAsync();
    }

    private async Task<int> PendingAsync(int courseId, int userId, bool approval = false)
    {
        var request = new EnrolmentRequest
        {
            CourseId = courseId, StudentUserId = userId, Status = EnrolmentRequestStatus.Pending,
            RequiresAdvisorApproval = approval, CreatedAt = DateTimeOffset.UtcNow, Version = 1,
        };
        await AdvAsync(a => a.EnrolmentRequests.Add(request));
        return request.Id;
    }

    private async Task<int> RequestCountAsync(int courseId)
    {
        await using var adv = fixture.Database.CreateAdvContext();
        return await adv.EnrolmentRequests.CountAsync(r => r.CourseId == courseId);
    }

    private async Task<EnrolmentRequestStatus> StatusAsync(int requestId)
    {
        await using var adv = fixture.Database.CreateAdvContext();
        return (await adv.EnrolmentRequests.AsNoTracking().SingleAsync(r => r.Id == requestId)).Status;
    }

    [Fact]
    public async Task ADV_FR_07_real_plan_alternatives_include_a_visible_course_but_never_the_hidden_or_rejected_course()
    {
        var rejected = await CourseAsync("Reddedilen ders");
        var alternative = await CourseAsync("Görünür alternatif");
        var hidden = await CourseAsync("Gizli alternatif", visible: false);
        using var factory = Factory(NextUser());
        using var client = new PlanApiClient(factory.CreateClient());

        var result = await client.MyAlternativesAsync(rejected);

        Assert.Contains(result, c => c.CourseId == alternative && c.FullName == "Görünür alternatif"
            && c.Status == PlanStatus.Recommended);
        Assert.DoesNotContain(result, c => c.CourseId == rejected || c.CourseId == hidden || c.FullName == "Gizli alternatif");
    }

    [Fact]
    public async Task ADV_FR_02_hidden_and_visible_hard_prerequisites_disable_submit_and_mask_the_hidden_course_end_to_end()
    {
        const string secret = "UiHardSecretCourse";
        var hidden = await CourseAsync(secret, visible: false);
        var visible = await CourseAsync("UiVisibleHardCourse");
        var course = await CourseAsync("UiTargetCourse");
        await RuleAsync(course, hidden, PrerequisiteKind.Hard, "UiSecretHardNote");
        await RuleAsync(course, visible, PrerequisiteKind.Hard, "UiVisibleHardNote");
        var student = NextUser();
        using var factory = Factory(student);
        using var http = factory.CreateClient();
        var api = new AdvStudentApiClient(http);
        var crs = new CrsApiClient(http);

        // Sayfa: düğme canSubmit ile kapalı, "Sağlanmıyor", görünür kural adıyla, gizli kural genel uyarıyla.
        var eligibility = await api.EligibilityAsync(course);
        Assert.False(eligibility.CanSubmit);
        Assert.True(eligibility.RequestCreateAllowed);
        Assert.False(eligibility.HasHalfFinishedRequest);
        var prerequisites = eligibility.Prerequisites;
        Assert.False(prerequisites.HardSatisfied);
        Assert.True(prerequisites.HasHiddenHardPrerequisite);
        Assert.False(prerequisites.HasHiddenSoftPrerequisite);
        Assert.True(prerequisites.HasHiddenPrerequisite);
        Assert.Equal(PrerequisiteVisibility.HiddenMessage, AdvHiddenPrerequisite.Message(prerequisites.HiddenPrerequisiteMessage));
        var rule = Assert.Single(prerequisites.UnmetHard);
        Assert.Equal(visible, rule.RequiredCourseId);
        Assert.Empty(prerequisites.UnmetSoft);

        // Ders adları: yalnız görünür kural sorulur ve adı gelir; gizli ders zorla sorulsa bile CRS adı vermez.
        var names = await AdvCourseNames.ResolveAsync(crs, prerequisites.UnmetHard.Select(r => r.RequiredCourseId), default);
        Assert.Equal("UiVisibleHardCourse", names[visible].FullName);
        var forced = await AdvCourseNames.ResolveAsync(crs, [hidden], default);
        Assert.Equal($"Course #{hidden}", AdvCourseNames.Label(forced, hidden));

        // API: 422 öğrenciye sunucunun maskelenmiş mesajıyla iletilir; talep oluşmaz.
        var failure = await Assert.ThrowsAsync<AdvApiException>(() => api.SubmitAsync(course));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, failure.Status);
        Assert.Equal(AdvErrorCodes.PrerequisiteNotMet, failure.Code);
        Assert.Contains("UiVisibleHardCourse", failure.Message);
        Assert.Contains(PrerequisiteVisibility.HiddenMessage, failure.Message);
        Assert.DoesNotContain(secret, failure.Message);
        Assert.DoesNotContain("UiSecretHardNote", failure.Message);
        Assert.Empty(await api.MineAsync());
        Assert.Equal(0, await RequestCountAsync(course));

        // Görünür koşul tamamlanınca dizi boşalır ama zorunlu koşul hâlâ sağlanmıyor: sayfa boş listeden sonuç çıkarmaz.
        await AdvAsync(a => a.CompletedCourses.Add(new CompletedCourse
        {
            StudentUserId = student, CourseId = visible, CompletedAt = DateTimeOffset.UtcNow, Source = CompletionSource.Manual,
        }));
        var onlyHidden = await api.EligibilityAsync(course);
        Assert.Empty(onlyHidden.Prerequisites.UnmetHard);
        Assert.False(onlyHidden.Prerequisites.HardSatisfied);
        Assert.True(onlyHidden.Prerequisites.HasHiddenHardPrerequisite);
        Assert.False(onlyHidden.CanSubmit);
        var hiddenFailure = await Assert.ThrowsAsync<AdvApiException>(() => api.SubmitAsync(course));
        Assert.Equal(PrerequisiteVisibility.HiddenMessage, hiddenFailure.Message);
        Assert.Equal(0, await RequestCountAsync(course));
    }

    [Fact]
    public async Task ADV_FR_03_visible_and_hidden_soft_prerequisites_warn_without_blocking_and_the_result_stays_masked()
    {
        const string secret = "UiSoftSecretCourse";
        var hidden = await CourseAsync(secret, visible: false);
        var visible = await CourseAsync("UiVisibleSoftCourse");
        var course = await CourseAsync("UiSoftTarget", approval: true);
        await RuleAsync(course, hidden, PrerequisiteKind.Soft, "UiSecretSoftNote");
        await RuleAsync(course, visible, PrerequisiteKind.Soft, "UiVisibleSoftNote");
        var student = NextUser();
        using var factory = Factory(student);
        using var http = factory.CreateClient();
        var api = new AdvStudentApiClient(http);

        var eligibility = await api.EligibilityAsync(course);
        Assert.True(eligibility.CanSubmit);
        Assert.True(eligibility.Prerequisites.HardSatisfied);
        Assert.True(eligibility.Prerequisites.HasHiddenSoftPrerequisite);
        Assert.False(eligibility.Prerequisites.HasHiddenHardPrerequisite);
        Assert.Equal(visible, Assert.Single(eligibility.Prerequisites.UnmetSoft).RequiredCourseId);

        var result = await api.SubmitAsync(course);
        Assert.True(result.Created);
        Assert.Equal(AdvRequestStatus.Pending, result.Request.Status);
        Assert.True(result.Request.RequiresAdvisorApproval);
        Assert.Equal(visible, Assert.Single(result.SoftWarnings).RequiredCourseId);
        Assert.True(result.HasHiddenSoftPrerequisite);
        Assert.Equal(PrerequisiteVisibility.HiddenMessage, result.HiddenPrerequisiteMessage);
        Assert.DoesNotContain(result.SoftWarnings, w => w.RequiredCourseId == hidden || w.Note == "UiSecretSoftNote");

        // Talep listesi ve detay: talep görünür, gizli ders hakkında bilgi yok.
        var mine = Assert.Single(await api.MineAsync());
        Assert.Equal(result.Request.Id, mine.Id);
        var detail = await api.RequestAsync(mine.Id);
        Assert.Equal(AdvRequestStatus.Pending, detail.Status);
        Assert.DoesNotContain(secret, detail.Reason ?? "");

        // Aynı derse ikinci gönderim: sayfa düğmeyi kapatır, API 409 verir.
        var again = await api.EligibilityAsync(course);
        Assert.False(again.CanSubmit);
        Assert.Equal(result.Request.Id, again.PendingRequest?.Id);
        Assert.False(again.HasHalfFinishedRequest);
        var conflict = await Assert.ThrowsAsync<AdvApiException>(() => api.SubmitAsync(course));
        Assert.Equal(HttpStatusCode.Conflict, conflict.Status);
        Assert.Equal(AdvErrorCodes.RequestPending, conflict.Code);
        Assert.Equal(1, await RequestCountAsync(course));
    }

    [Fact]
    public async Task ADV_FR_03_half_finished_request_is_offered_and_recovered_with_200_keeping_hidden_prerequisites_masked()
    {
        const string secret = "UiRecoverySecretCourse";
        const string hardSecret = "UiRecoveryHardSecretCourse";
        var hidden = await CourseAsync(secret, visible: false);
        var hiddenHard = await CourseAsync(hardSecret, visible: false);
        var course = await CourseAsync("UiRecoveryTarget");
        await RuleAsync(course, hidden, PrerequisiteKind.Soft, "UiRecoverySecretNote");
        // Gizli zorunlu koşul kurtarmayı engellemez (kurtarma yeni karar değildir); not genel ifadeyle yazılır.
        await RuleAsync(course, hiddenHard, PrerequisiteKind.Hard, "UiRecoveryHardSecretNote");
        var student = NextUser();
        var id = await PendingAsync(course, student);
        await EnrolAsync(course, student);   // CRS kaydı yapılmış, talep tamamlanamamış
        using var factory = Factory(student);
        using var http = factory.CreateClient();
        var api = new AdvStudentApiClient(http);

        // Sayfa: normal gönderim kapalı (K4), yarım kalan talebi tamamlama düğmesi açık.
        var eligibility = await api.EligibilityAsync(course);
        Assert.False(eligibility.CanSubmit);
        Assert.False(eligibility.RequestCreateAllowed);
        Assert.True(eligibility.AlreadyActiveStudent);
        Assert.True(eligibility.HasHalfFinishedRequest);
        Assert.Equal(id, eligibility.PendingRequest?.Id);
        Assert.True(eligibility.Prerequisites.HasHiddenSoftPrerequisite);
        Assert.True(eligibility.Prerequisites.HasHiddenHardPrerequisite);
        Assert.False(eligibility.Prerequisites.HardSatisfied);
        Assert.Empty(eligibility.Prerequisites.UnmetSoft);
        Assert.Empty(eligibility.Prerequisites.UnmetHard);

        var result = await api.SubmitAsync(course);
        Assert.False(result.Created);                          // 200: var olan talep tamamlandı
        Assert.Equal(id, result.Request.Id);
        Assert.Equal(AdvRequestStatus.AutoApproved, result.Request.Status);
        Assert.Empty(result.SoftWarnings);
        Assert.True(result.HasHiddenSoftPrerequisite);
        Assert.Equal(PrerequisiteVisibility.HiddenMessage, result.HiddenPrerequisiteMessage);
        Assert.Equal(EnrolmentRequestStatus.AutoApproved, await StatusAsync(id));
        Assert.Equal(1, await RequestCountAsync(course));

        // Kurtarılacak talep kalmadı: düğme kaybolur, POST yine K4 ile 403.
        var after = await api.EligibilityAsync(course);
        Assert.False(after.HasHalfFinishedRequest);
        Assert.False(after.CanSubmit);
        var forbidden = await Assert.ThrowsAsync<AdvApiException>(() => api.SubmitAsync(course));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.Status);
        var detail = await api.RequestAsync(id);
        var reason = Assert.IsType<string>(detail.Reason);
        Assert.Contains("zorunlu ön koşul sağlanmıyor", reason);
        Assert.Equal(reason, Assert.Single(await api.MineAsync()).Reason);
        foreach (var leak in new[] { secret, hardSecret, "UiRecoveryHardSecretNote", hidden.ToString(), hiddenHard.ToString() })
            Assert.DoesNotContain(leak, reason);
    }

    [Fact]
    public async Task ADV_FR_03_recovery_is_not_offered_where_the_backend_refuses_it()
    {
        // Danışman onayı gerektiren yarım talep + etkin Student: düğme yok, POST 403, talep Pending kalır.
        var approvalCourse = await CourseAsync("UiApprovalRecovery", approval: true);
        var student = NextUser();
        var approvalRequest = await PendingAsync(approvalCourse, student, approval: true);
        await EnrolAsync(approvalCourse, student);
        using var factory = Factory(student);
        using var http = factory.CreateClient();
        var api = new AdvStudentApiClient(http);

        var approval = await api.EligibilityAsync(approvalCourse);
        Assert.False(approval.HasHalfFinishedRequest);
        Assert.False(approval.CanSubmit);
        var forbidden = await Assert.ThrowsAsync<AdvApiException>(() => api.SubmitAsync(approvalCourse));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.Status);
        Assert.Equal(EnrolmentRequestStatus.Pending, await StatusAsync(approvalRequest));

        // Askıdaki kayıt + yarım talep: etkin Student değil, düğme yok; POST 409 çakışma, talep Pending kalır.
        var suspendedCourse = await CourseAsync("UiSuspendedRecovery");
        var suspendedRequest = await PendingAsync(suspendedCourse, student);
        await EnrolAsync(suspendedCourse, student, suspended: true);
        var suspended = await api.EligibilityAsync(suspendedCourse);
        Assert.False(suspended.AlreadyActiveStudent);
        Assert.False(suspended.HasHalfFinishedRequest);
        Assert.False(suspended.CanSubmit);
        var conflict = await Assert.ThrowsAsync<AdvApiException>(() => api.SubmitAsync(suspendedCourse));
        Assert.Equal(HttpStatusCode.Conflict, conflict.Status);
        Assert.Equal(EnrolmentRequestStatus.Pending, await StatusAsync(suspendedRequest));
    }
}
