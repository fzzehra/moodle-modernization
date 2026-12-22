using System.Net;
using System.Security.Claims;
using System.Net.Http.Json;
using System.Text.Json;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Api.Advising;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Domain.Advising;
using Moodle.Web.Adv;
using Moodle.Web.Crs;
using Moodle.Web.Pages;
using Moodle.Web.Plan;
using static Moodle.UnitTests.GrdWebTestSupport;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): ADV 1 öğrenci arayüzü (ADV-FR-02, 03, 04, 05, 06): istemci, hata mesajları, uygunluk/talep sayfası,
/// kendi talepleri listesi ve talep ayrıntısı. Ders adları CRS'nin mevcut ucundan gelir; alınamazsa "Ders #id" gösterilir.
/// </summary>
public sealed class AdvStudentUiTests
{
    private const string EligibilityPath = "/api/v1/courses/7/enrollment-eligibility";
    private const string SubmitPath = "/api/v1/courses/7/enrollment-requests";
    private const string MinePath = "/api/v1/enrollment-requests/mine";
    private const string DetailPath = "/api/v1/enrollment-requests/11";
    private const string AlternativesPath = "/api/v1/students/me/plan/alternatives/7";
    private static readonly DateTimeOffset Created = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    private const string HiddenMessage = "Bu ders için görüntüleme yetkiniz olmayan bir ön koşul var, danışmanınıza başvurun.";

    private static readonly CrsCourse Prerequisite = new(3, 1, "Programlamaya Giriş", "PRG101", null, true, null, null);

    private static AdvStudentRequest Request(int id = 11, int status = AdvRequestStatus.Pending, bool advisor = true,
        string? reason = null, int? decidedBy = null, int courseId = 7) =>
        new(id, courseId, 42, status, advisor, decidedBy, status == AdvRequestStatus.Pending ? null : Created.AddHours(1),
            reason, Created.AddMinutes(id), 1);

    private static AdvEligibility Eligibility(bool canSubmit = true, bool advisor = false, bool full = false,
        bool active = false, bool conflict = false, AdvStudentRequest? pending = null, bool allowed = true,
        AdvPrerequisiteRule[]? hard = null, AdvPrerequisiteRule[]? soft = null,
        bool hiddenHard = false, bool hiddenSoft = false, string? hiddenMessage = HiddenMessage) =>
        new(7,
            new(42, 7, 1, hard ?? [], soft ?? [], (hard ?? []).Length == 0 && !hiddenHard,
                hiddenHard, hiddenSoft, hiddenHard || hiddenSoft ? hiddenMessage : null),
            new(7, 10, full ? 10 : 4, full, full ? 0 : 6),
            advisor, active, conflict, pending, allowed, canSubmit);

    private static AdvPrerequisiteRule Rule(int required, int kind = 1, string? note = null) => new(1, 7, required, kind, note, 1);

    private static AdvSubmitResult Result(int status, AdvPrerequisiteRule[]? soft = null) =>
        new(Request(status: status, advisor: status == AdvRequestStatus.Pending), soft ?? [], true);

    private static HttpResponseMessage CrsNames(GrdWebRequest request) => request.PathAndQuery switch
    {
        CoursePath => Json(Course),
        "/api/v1/courses/3" => Json(Prerequisite),
        _ => Error(HttpStatusCode.Forbidden, "forbidden")
    };

    private static BunitContext Context(GrdWebHandler adv, GrdWebHandler? crs = null,
        GrdWebHandler? plan = null, int? userId = null)
    {
        var context = new BunitContext();
        var auth = context.AddAuthorization();
        if (userId is { } id)
        {
            auth.SetAuthorized("öğrenci");
            auth.SetClaims(new Claim(ClaimTypes.NameIdentifier, id.ToString()));
        }
        if (plan is not null)
            context.Services.AddSingleton(new PlanApiClient(new HttpClient(plan) { BaseAddress = new("http://localhost/") }));
        context.Services.AddSingleton(new AdvStudentApiClient(new HttpClient(adv) { BaseAddress = new("http://localhost/") }));
        context.Services.AddSingleton(new CrsApiClient(new HttpClient(crs ?? Handler(CrsNames)) { BaseAddress = new("http://localhost/") }));
        return context;
    }

    private static AdvStudentApiClient Client(GrdWebHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new("http://localhost/") });

    // ------------------------------------------------------------- sözleşme uyumu ve istemci

    [Fact]
    public void ADV_FR_02_web_models_read_the_real_eligibility_and_submit_responses()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var info = new EnrolmentRequestInfo(11, 7, 42, EnrolmentRequestStatus.Pending, false, null, null, "not", Created, 3);
        var soft = new PrerequisiteRuleInfo(5, 7, 3, PrerequisiteKind.Soft, "öneri", 1);
        var hiddenSoft = new PrerequisiteRuleInfo(6, 7, 9, PrerequisiteKind.Soft, "gizli", 1);
        var visibleSoft = new PrerequisiteDisclosure(
            [new VisiblePrerequisite(soft, new CourseInfo(3, 1, "Görünür ders", "GD", true, null, null))], HasHidden: true);
        var view = AdvEligibilityView.From(new EnrolmentEligibility(7,
            new PrerequisiteEvaluation(42, 7, PrerequisiteEvaluationStatus.Evaluated, [], [soft, hiddenSoft]),
            new CourseCapacityInfo(7, 10, 10), false, true, false, info), requestCreateAllowed: false,
            hard: new PrerequisiteDisclosure([], HasHidden: false), soft: visibleSoft);

        var eligibility = JsonSerializer.Deserialize<AdvEligibility>(JsonSerializer.Serialize(view, options), options)!;
        Assert.Equal((7, true, true, 0), (eligibility.CourseId, eligibility.Prerequisites.HardSatisfied, eligibility.Capacity.IsFull, eligibility.Capacity.Remaining));
        Assert.Equal((3, 2, "öneri"), (Assert.Single(eligibility.Prerequisites.UnmetSoft).RequiredCourseId, eligibility.Prerequisites.UnmetSoft[0].Kind, eligibility.Prerequisites.UnmetSoft[0].Note));
        Assert.Equal((false, true, PrerequisiteVisibility.HiddenMessage),
            (eligibility.Prerequisites.HasHiddenHardPrerequisite, eligibility.Prerequisites.HasHiddenSoftPrerequisite, eligibility.Prerequisites.HiddenPrerequisiteMessage));
        Assert.Equal((AdvRequestStatus.Pending, false, 3L), (eligibility.PendingRequest!.Status, eligibility.PendingRequest.RequiresAdvisorApproval, eligibility.PendingRequest.Version));
        Assert.False(eligibility.CanSubmit);
        Assert.False(eligibility.RequestCreateAllowed);
        Assert.True(eligibility.HasHalfFinishedRequest);
        Assert.False((eligibility with { AlreadyActiveStudent = false }).HasHalfFinishedRequest);

        var submission = AdvSubmissionView.From(
            new EnrolmentRequestResult(info with { Status = EnrolmentRequestStatus.AutoApproved }, [soft, hiddenSoft], Created: false), visibleSoft);
        var result = JsonSerializer.Deserialize<AdvSubmitResult>(JsonSerializer.Serialize(submission, options), options)!;
        Assert.Equal((AdvRequestStatus.AutoApproved, false, 1), (result.Request.Status, result.Created, result.SoftWarnings.Count));
        Assert.Equal((true, PrerequisiteVisibility.HiddenMessage), (result.HasHiddenSoftPrerequisite, result.HiddenPrerequisiteMessage));
    }

    [Theory]
    [InlineData(HttpStatusCode.Created, true)]
    [InlineData(HttpStatusCode.OK, false)]
    public async Task ADV_FR_02_submit_posts_without_body_or_student_and_maps_201_200(HttpStatusCode status, bool created)
    {
        // Gövdedeki "created" bilerek tersine çevrilir: istemci kararı HTTP durumundan verir (201/200 sözleşmesi).
        using var handler = Handler(_ => Json(Result(AdvRequestStatus.AutoApproved) with { Created = !created }, status));
        using var client = Client(handler);

        var result = await client.SubmitAsync(7);

        Assert.Equal(created, result.Created);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(("POST", SubmitPath, (string?)null), (request.Method, request.PathAndQuery, request.Body));
    }

    [Fact]
    public async Task ADV_FR_05_client_reads_eligibility_mine_and_detail_from_session_scoped_routes()
    {
        using var handler = Handler(r => r.PathAndQuery switch
        {
            EligibilityPath => Json(Eligibility()),
            MinePath => Json(new[] { Request() }),
            DetailPath => Json(Request()),
            _ => Error(HttpStatusCode.NotFound, "not_found")
        });
        using var client = Client(handler);

        Assert.True((await client.EligibilityAsync(7)).CanSubmit);
        Assert.Single(await client.MineAsync());
        Assert.Equal(11, (await client.RequestAsync(11)).Id);
        Assert.Equal([EligibilityPath, MinePath, DetailPath], handler.Requests.Select(r => r.PathAndQuery));
        Assert.All(handler.Requests, r => Assert.Equal(("GET", (string?)null), (r.Method, r.Body)));
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "auth_not_ready", "AUTH")]
    [InlineData(HttpStatusCode.Unauthorized, "not_authenticated", "need to log in")]
    [InlineData(HttpStatusCode.Forbidden, "forbidden", "have a role")]
    [InlineData(HttpStatusCode.NotFound, "not_found", "not found")]
    [InlineData(HttpStatusCode.Conflict, "adv_already_enrolled", "already enrolled")]
    [InlineData(HttpStatusCode.Conflict, "adv_request_pending", "have a pending request")]
    [InlineData(HttpStatusCode.Conflict, "adv_course_full", "course is full")]
    [InlineData(HttpStatusCode.Conflict, "adv_enrolment_conflict", "suspended")]
    [InlineData(HttpStatusCode.Conflict, "adv_course_deleted", "has been or is being deleted")]
    [InlineData(HttpStatusCode.Conflict, "invalid_csrf", "conflicts with existing records")]
    [InlineData(HttpStatusCode.BadRequest, "student_selection_not_allowed", "Invalid request")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "other", "Invalid request")]
    [InlineData(HttpStatusCode.InternalServerError, "internal", "could not be completed")]
    public void ADV_FR_02_errors_become_student_messages_without_leaking_server_text(HttpStatusCode status, string code, string text)
    {
        var message = AdvStudentApiClient.Friendly(status, code, "Password=private detail");
        Assert.Contains(text, message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Password", message);
    }

    [Fact]
    public void ADV_FR_02_unmet_prerequisite_message_from_the_server_names_the_missing_courses()
    {
        Assert.Equal("Eksik: PRG101", AdvStudentApiClient.Friendly(HttpStatusCode.UnprocessableEntity, "adv_prerequisite_not_met", "Eksik: PRG101"));
        Assert.Contains("required prerequisites", AdvStudentApiClient.Friendly(HttpStatusCode.UnprocessableEntity, "adv_prerequisite_not_met", null));
    }

    [Theory]
    [InlineData(AdvRequestStatus.Pending, true, "Waiting for advisor approval")]
    [InlineData(AdvRequestStatus.Pending, false, "Waiting for enrolment to complete")]
    [InlineData(AdvRequestStatus.Approved, true, "Approved")]
    [InlineData(AdvRequestStatus.Rejected, true, "Rejected")]
    [InlineData(AdvRequestStatus.AutoApproved, false, "Approved automatically")]
    [InlineData(AdvRequestStatus.CourseDeleted, true, "Course deleted")]
    [InlineData(99, true, "Unknown status")]
    public void ADV_FR_05_numeric_status_has_a_turkish_label(int status, bool advisor, string label) =>
        Assert.Equal(label, AdvRequestStatus.Label(Request(status: status, advisor: advisor)));

    // ------------------------------------------------------------- uygunluk ve talep sayfası

    [Fact]
    public async Task ADV_FR_01_eligibility_details_are_separated_rows()
    {
        using var handler = Handler(_ => Json(Eligibility()));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("Met", page.Find("[data-testid='hard-prerequisites']").TextContent));
        Assert.NotNull(page.Find("dl.crs-details.crs-rows"));
    }

    [Fact]
    public async Task ADV_FR_02_eligible_student_submits_and_sees_the_auto_approval()
    {
        var submitted = false;
        using var handler = Handler(r => r.Method == "POST"
            ? Json(Result(AdvRequestStatus.AutoApproved), HttpStatusCode.Created)
            : Json(submitted ? Eligibility(canSubmit: false, active: true, allowed: false) : Eligibility()));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("Yazılım Mühendisliği (YM101)", page.Find("[data-testid='course-label']").TextContent));
        Assert.Contains("Met", page.Find("[data-testid='hard-prerequisites']").TextContent);
        Assert.Equal("Places left: 6 (4/10)", page.Find("[data-testid='capacity']").TextContent);
        Assert.Contains("Not required", page.Markup);

        submitted = true;
        await page.FindAll("button").Single(b => b.TextContent == "Create enrolment request").ClickAsync(new MouseEventArgs());

        page.WaitForAssertion(() => Assert.Contains("You are enrolled;", page.Find("[data-testid='submit-result']").TextContent));
        Assert.Contains("my-enrollment-requests/11", page.Find("[data-testid='submit-result'] a").GetAttribute("href"));
        page.WaitForAssertion(() => Assert.Contains("You are enrolled in this course as a student", page.Find("[data-testid='enrolment-state']").TextContent));
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent == "Create enrolment request");
        var post = Assert.Single(handler.Requests, r => r.Method == "POST");
        Assert.Equal((SubmitPath, (string?)null), (post.PathAndQuery, post.Body));
        Assert.Equal(2, handler.Requests.Count(r => r.PathAndQuery == EligibilityPath));
    }

    [Fact]
    public async Task ADV_FR_03_advisor_approval_request_lists_soft_warnings_after_submit()
    {
        using var handler = Handler(r => r.Method == "POST"
            ? Json(Result(AdvRequestStatus.Pending, [Rule(3, 2, "önerilir")]), HttpStatusCode.Created)
            : Json(Eligibility(advisor: true, soft: [Rule(3, 2, "önerilir")])));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("Programlamaya Giriş (PRG101) — önerilir", page.Find("[data-testid='soft-prerequisites']").TextContent));
        Assert.Contains("waits for your advisor's approval", page.Markup);
        await page.FindAll("button").Single(b => b.TextContent == "Create enrolment request").ClickAsync(new MouseEventArgs());

        page.WaitForAssertion(() => Assert.Contains("sent to your advisor for approval", page.Find("[data-testid='submit-result']").TextContent));
        Assert.Contains("Programlamaya Giriş (PRG101)", page.Find("[data-testid='submit-result']").TextContent);
    }

    [Fact]
    public async Task ADV_FR_06_ineligible_student_sees_reasons_and_no_submit_button()
    {
        using var handler = Handler(_ => Json(Eligibility(canSubmit: false, full: true, hard: [Rule(3)],
            pending: null, allowed: true)));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("Programlamaya Giriş (PRG101)", page.Find("[data-testid='hard-prerequisites']").TextContent));
        Assert.Equal("Full (10/10)", page.Find("[data-testid='capacity']").TextContent);
        var reasons = page.Find("[data-testid='blocking-reasons']").TextContent;
        Assert.Contains("required prerequisites", reasons);
        Assert.Contains("course is full", reasons);
        Assert.Empty(page.FindAll("button.crs-primary"));
        Assert.DoesNotContain(handler.Requests, r => r.Method == "POST");
    }

    [Fact]
    public async Task ADV_FR_02_k4_denied_account_is_told_why_and_cannot_submit()
    {
        using var handler = Handler(_ => Json(Eligibility(canSubmit: false, allowed: false)));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("are a site administrator", page.Find("[data-testid='blocking-reasons']").TextContent));
        Assert.Empty(page.FindAll("button.crs-primary"));
    }

    [Fact]
    public async Task ADV_FR_02_half_finished_own_request_is_completed_with_200()
    {
        var pending = Request(status: AdvRequestStatus.Pending, advisor: false);
        var done = false;
        using var handler = Handler(r => r.Method == "POST"
            ? Json(new AdvSubmitResult(pending with { Status = AdvRequestStatus.AutoApproved }, [], false))
            : Json(done ? Eligibility(canSubmit: false, active: true, allowed: false)
                        : Eligibility(canSubmit: false, active: true, allowed: false, pending: pending)));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => page.FindAll("button").Single(b => b.TextContent == "Complete unfinished request"));
        Assert.Contains("my-enrollment-requests/11", page.Markup);
        done = true;
        await page.FindAll("button").Single(b => b.TextContent == "Complete unfinished request").ClickAsync(new MouseEventArgs());

        page.WaitForAssertion(() => Assert.Contains("Your unfinished request was completed", page.Find("[data-testid='submit-result']").TextContent));
        Assert.Equal(SubmitPath, Assert.Single(handler.Requests, r => r.Method == "POST").PathAndQuery);
    }

    [Theory]
    [InlineData(false, true)]   // askıdaki/çakışan kayıt: sunucu 409 adv_enrolment_conflict verir
    [InlineData(false, false)]  // kayıt yok (otomatik onay sürüyor): sunucu 409 adv_request_pending verir
    public async Task ADV_FR_02_unfinished_request_without_an_active_enrolment_offers_no_completion(bool active, bool conflict)
    {
        var pending = Request(status: AdvRequestStatus.Pending, advisor: false);
        using var handler = Handler(_ => Json(Eligibility(canSubmit: false, active: active, conflict: conflict, pending: pending)));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("have a pending request", page.Find("[data-testid='blocking-reasons']").TextContent));
        Assert.Empty(page.FindAll("button.crs-primary"));
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == "my-enrollment-requests/11");
    }

    [Fact]
    public async Task ADV_FR_04_pending_advisor_request_blocks_a_second_one_and_links_to_it()
    {
        using var handler = Handler(_ => Json(Eligibility(canSubmit: false, pending: Request())));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("Waiting for advisor approval", page.Find("[data-testid='enrolment-state']").TextContent));
        Assert.Contains("have a pending request", page.Find("[data-testid='blocking-reasons']").TextContent);
        Assert.Empty(page.FindAll("button.crs-primary"));
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == "my-enrollment-requests/11");
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "adv_course_full", "course is full")]
    [InlineData(HttpStatusCode.Conflict, "adv_request_pending", "have a pending request")]
    [InlineData(HttpStatusCode.Conflict, "adv_already_enrolled", "already enrolled")]
    [InlineData(HttpStatusCode.Conflict, "adv_enrolment_conflict", "suspended")]
    [InlineData(HttpStatusCode.Conflict, "adv_course_deleted", "has been or is being deleted")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "adv_prerequisite_not_met", "Eksik ön şart: PRG101")]
    public async Task ADV_FR_02_rule_rejection_on_submit_keeps_the_message_and_refreshes_eligibility(
        HttpStatusCode status, string code, string text)
    {
        var rejected = false;
        using var handler = Handler(r => r.Method == "POST"
            ? Error(status, code, "Eksik ön şart: PRG101")
            : Json(rejected ? Eligibility(canSubmit: false, full: true) : Eligibility()));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));
        page.WaitForAssertion(() => page.FindAll("button").Single(b => b.TextContent == "Create enrolment request"));

        rejected = true;
        await page.FindAll("button").Single(b => b.TextContent == "Create enrolment request").ClickAsync(new MouseEventArgs());

        page.WaitForAssertion(() => Assert.Contains("Full (10/10)", page.Find("[data-testid='capacity']").TextContent));
        var alert = page.Find("[role='alert']");
        Assert.Equal(code, alert.GetAttribute("data-error-code"));
        Assert.Contains(text, alert.TextContent);
        Assert.Empty(page.FindAll("button.crs-primary"));
        Assert.Empty(page.FindAll("[data-testid='submit-result']"));
    }

    [Fact]
    public async Task ADV_FR_02_k4_403_on_submit_is_explained_and_data_stays()
    {
        using var handler = Handler(r => r.Method == "POST" ? Error(HttpStatusCode.Forbidden, "forbidden") : Json(Eligibility()));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));
        page.WaitForAssertion(() => page.FindAll("button").Single(b => b.TextContent == "Create enrolment request"));

        await page.FindAll("button").Single(b => b.TextContent == "Create enrolment request").ClickAsync(new MouseEventArgs());

        page.WaitForAssertion(() => Assert.Contains("have a role", page.Find("[role='alert']").TextContent));
        Assert.NotNull(page.Find("[data-testid='capacity']"));
        Assert.Single(handler.Requests, r => r.PathAndQuery == EligibilityPath);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "not_found", "not found")]
    [InlineData(HttpStatusCode.Unauthorized, "not_authenticated", "need to log in")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "auth_not_ready", "AUTH")]
    public async Task ADV_FR_02_eligibility_errors_are_shown_without_data(HttpStatusCode status, string code, string text)
    {
        using var handler = Handler(_ => Error(status, code));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains(text, page.Find("[role='alert']").TextContent));
        Assert.DoesNotContain("Password", page.Markup);
        Assert.Empty(page.FindAll("[data-testid='capacity']"));
        Assert.Empty(page.FindAll("button.crs-primary"));
    }

    [Fact]
    public async Task ADV_FR_02_course_name_falls_back_to_id_when_crs_refuses()
    {
        using var handler = Handler(_ => Json(Eligibility(canSubmit: false, hard: [Rule(3)])));
        await using var context = Context(handler, Handler(_ => Error(HttpStatusCode.Forbidden, "forbidden")));
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("Course #3", page.Find("[data-testid='hard-prerequisites']").TextContent));
        Assert.Equal("Course #7", page.Find("[data-testid='course-label']").TextContent);
        Assert.Empty(page.FindAll("[role='alert']"));
    }

    // ------------------------------------------------------------- gizli ön şartlar (maskeleme sözleşmesi)

    [Fact]
    public void ADV_FR_02_web_models_read_the_masked_prerequisite_contract()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var eligibility = JsonSerializer.Deserialize<AdvEligibility>("""
            {"courseId":7,"prerequisites":{"studentUserId":42,"courseId":7,"status":1,
              "unmetHard":[{"id":1,"courseId":7,"requiredCourseId":3,"kind":1,"note":null,"version":1}],"unmetSoft":[],
              "hardSatisfied":false,"hasHiddenHardPrerequisite":true,"hasHiddenSoftPrerequisite":true,
              "hiddenPrerequisiteMessage":"gizli"},
             "capacity":{"courseId":7,"maxActiveStudents":null,"activeStudents":1,"isFull":false,"remaining":null},
             "requiresAdvisorApproval":false,"alreadyActiveStudent":false,"hasConflictingEnrolment":false,
             "pendingRequest":null,"requestCreateAllowed":true,"canSubmit":false}
            """, options)!;
        Assert.Equal((true, true, "gizli", false), (eligibility.Prerequisites.HasHiddenHardPrerequisite,
            eligibility.Prerequisites.HasHiddenSoftPrerequisite, eligibility.Prerequisites.HiddenPrerequisiteMessage,
            eligibility.Prerequisites.HardSatisfied));
        Assert.Single(eligibility.Prerequisites.UnmetHard);

        var result = JsonSerializer.Deserialize<AdvSubmitResult>("""
            {"request":{"id":11,"courseId":7,"studentUserId":42,"status":4,"requiresAdvisorApproval":false,
              "decidedByUserId":null,"decidedAt":null,"reason":null,"createdAt":"2026-12-07T09:00:00Z","version":2},
             "softWarnings":[],"created":true,"hasHiddenSoftPrerequisite":true,"hiddenPrerequisiteMessage":"gizli"}
            """, options)!;
        Assert.Equal((true, "gizli", 0), (result.HasHiddenSoftPrerequisite, result.HiddenPrerequisiteMessage, result.SoftWarnings.Count));
    }

    [Fact]
    public async Task ADV_FR_02_visible_and_hidden_hard_prerequisites_are_shown_together_and_block_submission()
    {
        using var handler = Handler(_ => Json(Eligibility(canSubmit: false, hard: [Rule(3)], hiddenHard: true)));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("Programlamaya Giriş (PRG101)", page.Find("[data-testid='hard-prerequisites']").TextContent));
        var hard = page.Find("[data-testid='hard-prerequisites']").TextContent;
        Assert.Contains("Not met", hard);
        Assert.Contains("There is also a required prerequisite you do not have permission to view", hard);
        Assert.Equal(HiddenMessage, page.Find("[data-testid='hidden-prerequisite']").TextContent);
        Assert.Single(page.FindAll("[data-testid='hard-prerequisites'] li"));
        Assert.Contains("required prerequisites", page.Find("[data-testid='blocking-reasons']").TextContent);
        Assert.Empty(page.FindAll("button.crs-primary"));
    }

    [Fact]
    public async Task ADV_FR_02_only_hidden_hard_prerequisite_with_an_empty_list_is_never_shown_as_satisfied()
    {
        using var handler = Handler(_ => Json(Eligibility(canSubmit: false, hiddenHard: true)));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("Not met", page.Find("[data-testid='hard-prerequisites']").TextContent));
        var hard = page.Find("[data-testid='hard-prerequisites']").TextContent;
        Assert.DoesNotContain("Met", hard);
        Assert.Contains("There is a required prerequisite you do not have permission to view", hard);
        Assert.Empty(page.FindAll("[data-testid='hard-prerequisites'] li"));
        Assert.Equal(HiddenMessage, page.Find("[data-testid='hidden-prerequisite']").TextContent);
        Assert.Empty(page.FindAll("button.crs-primary"));
        Assert.DoesNotContain("Course #", page.Find("[data-testid='hard-prerequisites']").TextContent);
    }

    [Fact]
    public async Task ADV_FR_02_empty_hard_list_follows_hard_satisfied_and_can_submit()
    {
        // Görünür liste boş ve gösterge yok ama sunucu sağlanmadı diyor: arayüz "sağlanıyor" demez, düğme açmaz.
        var unsatisfied = Eligibility(canSubmit: false);
        unsatisfied = unsatisfied with { Prerequisites = unsatisfied.Prerequisites with { HardSatisfied = false } };
        using var handler = Handler(_ => Json(unsatisfied));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("Not met", page.Find("[data-testid='hard-prerequisites']").TextContent));
        Assert.Empty(page.FindAll("[data-testid='hidden-prerequisite']"));
        Assert.Empty(page.FindAll("button.crs-primary"));
    }

    [Fact]
    public async Task ADV_FR_03_visible_and_hidden_soft_prerequisites_warn_without_blocking()
    {
        using var handler = Handler(r => r.Method == "POST"
            ? Json(new AdvSubmitResult(Request(status: AdvRequestStatus.AutoApproved, advisor: false), [Rule(3, 2)], true, true, HiddenMessage),
                HttpStatusCode.Created)
            : Json(Eligibility(soft: [Rule(3, 2)], hiddenSoft: true)));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("Programlamaya Giriş (PRG101)", page.Find("[data-testid='soft-prerequisites']").TextContent));
        var soft = page.Find("[data-testid='soft-prerequisites']").TextContent;
        Assert.Contains("Does not block the request", soft);
        Assert.Contains("There is also a recommended course you do not have permission to view", soft);
        Assert.Contains("Met", page.Find("[data-testid='hard-prerequisites']").TextContent);
        Assert.Equal(HiddenMessage, page.Find("[data-testid='hidden-prerequisite']").TextContent);

        await page.FindAll("button").Single(b => b.TextContent == "Create enrolment request").ClickAsync(new MouseEventArgs());

        page.WaitForAssertion(() => Assert.Contains("You are enrolled;", page.Find("[data-testid='submit-result']").TextContent));
        Assert.Contains("Programlamaya Giriş (PRG101)", page.Find("[data-testid='submit-result']").TextContent);
        Assert.Equal(HiddenMessage, page.Find("[data-testid='submit-hidden-prerequisite']").TextContent);
    }

    [Fact]
    public async Task ADV_FR_03_only_hidden_soft_prerequisite_is_not_reported_as_none()
    {
        using var handler = Handler(_ => Json(Eligibility(hiddenSoft: true, hiddenMessage: null)));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("There is a recommended course you do not have permission to view", page.Find("[data-testid='soft-prerequisites']").TextContent));
        Assert.DoesNotContain("No recommended course is missing", page.Markup);
        // Gösterge var ama sunucu metni yoksa yedek genel uyarı gösterilir.
        Assert.Equal(AdvHiddenPrerequisite.FallbackMessage, page.Find("[data-testid='hidden-prerequisite']").TextContent);
        Assert.Single(page.FindAll("button.crs-primary"));
    }

    [Fact]
    public async Task ADV_FR_02_recovery_200_keeps_completion_and_shows_the_hidden_soft_warning()
    {
        var pending = Request(status: AdvRequestStatus.Pending, advisor: false);
        using var handler = Handler(r => r.Method == "POST"
            ? Json(new AdvSubmitResult(pending with { Status = AdvRequestStatus.AutoApproved }, [], false, true, HiddenMessage))
            : Json(Eligibility(canSubmit: false, active: true, allowed: false, pending: pending, hiddenHard: true)));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));

        // Gizli zorunlu ön şart kurtarmayı engellemez (kurtarma yeni karar değildir); düğme yine gösterilir.
        page.WaitForAssertion(() => page.FindAll("button").Single(b => b.TextContent == "Complete unfinished request"));
        await page.FindAll("button").Single(b => b.TextContent == "Complete unfinished request").ClickAsync(new MouseEventArgs());

        page.WaitForAssertion(() => Assert.Contains("Your unfinished request was completed", page.Find("[data-testid='submit-result']").TextContent));
        Assert.Equal(HiddenMessage, page.Find("[data-testid='submit-hidden-prerequisite']").TextContent);
        Assert.DoesNotContain("Recommended courses you have not", page.Find("[data-testid='submit-result']").TextContent);
    }

    [Fact]
    public async Task ADV_FR_02_no_hidden_indicator_shows_no_general_warning()
    {
        using var handler = Handler(r => r.Method == "POST"
            ? Json(Result(AdvRequestStatus.AutoApproved), HttpStatusCode.Created)
            : Json(Eligibility(soft: [Rule(3, 2)])));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentEligibility>(p => p.Add(x => x.CourseId, 7));
        page.WaitForAssertion(() => page.FindAll("button").Single(b => b.TextContent == "Create enrolment request"));
        Assert.Empty(page.FindAll("[data-testid='hidden-prerequisite'], [data-testid='hidden-hard'], [data-testid='hidden-soft']"));

        await page.FindAll("button").Single(b => b.TextContent == "Create enrolment request").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => page.Find("[data-testid='submit-result']"));
        Assert.Empty(page.FindAll("[data-testid='submit-hidden-prerequisite']"));
    }

    // ------------------------------------------------------------- kendi taleplerim ve ayrıntı

    [Fact]
    public async Task ADV_FR_05_my_requests_lists_newest_first_with_status_names_and_detail_links()
    {
        using var crsCalls = Handler(CrsNames);
        using var handler = Handler(_ => Json(new[]
        {
            Request(id: 11, status: AdvRequestStatus.Rejected, reason: "Ön şart"),
            Request(id: 12, status: AdvRequestStatus.Pending, courseId: 3),
            Request(id: 13, status: AdvRequestStatus.AutoApproved, advisor: false),
        }));
        await using var context = Context(handler, crsCalls);
        var page = context.Render<MyEnrollmentRequests>();

        page.WaitForAssertion(() => Assert.Contains("Programlamaya Giriş", page.Markup));
        var rows = page.FindAll("tbody tr");
        Assert.Equal(["13", "12", "11"], rows.Select(r => r.GetAttribute("data-request-id")));
        Assert.Equal(["Approved automatically", "Waiting for advisor approval", "Rejected"], rows.Select(r => r.QuerySelector("[data-testid='status']")!.TextContent));
        Assert.Contains("Yazılım Mühendisliği (YM101)", rows[0].TextContent);
        Assert.Equal("my-enrollment-requests/12", rows[1].QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("Enrolment requests: 3", page.Find("caption").TextContent);
        Assert.Equal(MinePath, Assert.Single(handler.Requests).PathAndQuery);
        Assert.Equal(2, crsCalls.Requests.Count); // her ders bir kez sorulur
    }

    [Fact]
    public async Task ADV_FR_05_my_requests_empty_and_error_states()
    {
        using var empty = Handler(_ => Json(Array.Empty<AdvStudentRequest>()));
        await using (var context = Context(empty))
        {
            var page = context.Render<MyEnrollmentRequests>();
            page.WaitForAssertion(() => Assert.Contains("You have no enrolment requests yet", page.Markup));
            Assert.Empty(page.FindAll("table"));
        }

        using var failing = Handler(_ => Error(HttpStatusCode.Unauthorized, "not_authenticated"));
        await using (var context = Context(failing))
        {
            var page = context.Render<MyEnrollmentRequests>();
            page.WaitForAssertion(() => Assert.Contains("need to log in", page.Find("[role='alert']").TextContent));
            Assert.Empty(page.FindAll("table"));
        }
    }

    [Fact]
    public async Task ADV_FR_05_my_requests_status_is_a_badge_with_a_tone_and_the_same_text()
    {
        using var crsCalls = Handler(CrsNames);
        using var handler = Handler(_ => Json(new[]
        {
            Request(id: 11, status: AdvRequestStatus.Rejected, reason: "Ön şart"),
            Request(id: 12, status: AdvRequestStatus.Pending, courseId: 3),
            Request(id: 13, status: AdvRequestStatus.AutoApproved, advisor: false),
        }));
        await using var context = Context(handler, crsCalls);
        var page = context.Render<MyEnrollmentRequests>();

        page.WaitForAssertion(() => Assert.Contains("Programlamaya Giriş", page.Markup));
        var badges = page.FindAll("tbody tr").Select(r => r.QuerySelector("[data-testid='status'] > span.crs-status")!).ToList();
        Assert.Equal(["ok", "neutral", "bad"], badges.Select(b => b.GetAttribute("data-tone")));
        Assert.Equal(["Approved automatically", "Waiting for advisor approval", "Rejected"], badges.Select(b => b.TextContent));
        Assert.All(page.FindAll("table"), t => Assert.Contains("crs-table", t.ClassList));
    }

    [Fact]
    public async Task ADV_FR_05_detail_status_is_a_badge_and_the_details_are_separated_rows()
    {
        using var handler = Handler(_ => Json(Request(status: AdvRequestStatus.Approved, decidedBy: 5)));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentRequestDetail>(p => p.Add(x => x.RequestId, 11));

        page.WaitForAssertion(() => Assert.Equal("Approved", page.Find("[data-testid='status']").TextContent));
        Assert.Equal("ok", page.Find("[data-testid='status'] > span.crs-status").GetAttribute("data-tone"));
        Assert.NotNull(page.Find("dl.crs-details.crs-rows"));
    }

    [Fact]
    public async Task ADV_FR_05_detail_shows_status_decision_and_reason()
    {
        using var handler = Handler(_ => Json(Request(status: AdvRequestStatus.Rejected, reason: "Ön şart eksik", decidedBy: 5)));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentRequestDetail>(p => p.Add(x => x.RequestId, 11));

        page.WaitForAssertion(() => Assert.Equal("Rejected", page.Find("[data-testid='status']").TextContent));
        Assert.Equal("Ön şart eksik", page.Find("[data-testid='reason']").TextContent);
        Assert.Equal("User #5", page.Find("[data-testid='decided-by']").TextContent);
        Assert.Contains("Rejection reason", page.Markup);
        page.WaitForAssertion(() => Assert.Equal("Yazılım Mühendisliği (YM101)", page.Find("[data-testid='course-label']").TextContent));
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == "courses/7/enrollment");
        Assert.Equal(DetailPath, Assert.Single(handler.Requests).PathAndQuery);
    }

    [Fact]
    public async Task ADV_FR_07_owner_sees_alternatives_below_the_rejection_reason()
    {
        using var adv = Handler(_ => Json(Request(status: AdvRequestStatus.Rejected, reason: "Kontenjan dolu")));
        using var plan = Handler(_ => Json(new[]
        {
            new Moodle.Application.Planning.PlannedCourse(8, "SENG201", "Veri Yapıları",
                Moodle.Application.Planning.PlanStatus.Recommended, ["Ön şartlar sağlandı."])
        }));
        await using var context = Context(adv, plan: plan, userId: 42);
        var page = context.Render<EnrollmentRequestDetail>(p => p.Add(x => x.RequestId, 11));

        page.WaitForAssertion(() =>
        {
            var panel = page.Find("section[aria-label='Alternative course suggestions']");
            Assert.Contains("SENG201", panel.TextContent);
            Assert.Contains("Veri Yapıları", panel.TextContent);
            Assert.Contains("Ön şartlar sağlandı.", panel.TextContent);
            Assert.True(page.Markup.IndexOf("Kontenjan dolu", StringComparison.Ordinal)
                < page.Markup.IndexOf("Alternative course suggestions", StringComparison.Ordinal));
        });
        Assert.Equal(new GrdWebRequest("GET", AlternativesPath, null), Assert.Single(plan.Requests));
    }

    [Theory]
    [InlineData(AdvRequestStatus.Pending, 42)]
    [InlineData(AdvRequestStatus.Approved, 42)]
    [InlineData(AdvRequestStatus.AutoApproved, 42)]
    [InlineData(AdvRequestStatus.CourseDeleted, 42)]
    [InlineData(AdvRequestStatus.Rejected, 99)]
    [InlineData(AdvRequestStatus.Rejected, null)]
    public async Task ADV_FR_07_does_not_request_alternatives_unless_viewer_owns_a_rejected_request(int status, int? userId)
    {
        using var adv = Handler(_ => Json(Request(status: status)));
        using var plan = Handler(_ => throw new InvalidOperationException("Unexpected PLAN request"));
        await using var context = Context(adv, plan: plan, userId: userId);
        var page = context.Render<EnrollmentRequestDetail>(p => p.Add(x => x.RequestId, 11));

        page.WaitForAssertion(() => Assert.NotEmpty(page.Find("[data-testid='status']").TextContent));
        Assert.Empty(page.FindAll("section[aria-label='Alternative course suggestions']"));
        Assert.Empty(plan.Requests);
    }

    [Fact]
    public async Task ADV_FR_07_loading_error_and_empty_states_leave_the_rejection_reason_available()
    {
        using var adv = Handler(_ => Json(Request(status: AdvRequestStatus.Rejected, reason: "Kontenjan dolu")));
        var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        using var plan = new GrdWebHandler((_, ct) => ++calls == 1
            ? pending.Task.WaitAsync(ct)
            : Task.FromResult(Json(Array.Empty<PlannedCourse>())));
        await using var context = Context(adv, plan: plan, userId: 42);
        var page = context.Render<EnrollmentRequestDetail>(p => p.Add(x => x.RequestId, 11));

        page.WaitForAssertion(() => Assert.Contains("Loading alternative courses", page.Find("[role='status']").TextContent));
        Assert.Equal("Kontenjan dolu", page.Find("[data-testid='reason']").TextContent);
        pending.SetResult(Error(HttpStatusCode.Forbidden, "forbidden", "Private server detail"));
        page.WaitForAssertion(() => Assert.Contains("Alternative courses could not be loaded", page.Find("[role='alert']").TextContent));
        Assert.DoesNotContain("Private server detail", page.Markup);
        page.Find("[role='alert'] button").Click();

        page.WaitForAssertion(() => Assert.Contains("There are no alternative course suggestions right now.", page.Markup));
        Assert.Empty(page.FindAll(".plan-row"));
        Assert.Equal("Kontenjan dolu", page.Find("[data-testid='reason']").TextContent);
        Assert.Equal(2, plan.Requests.Count);
    }

    [Fact]
    public async Task ADV_FR_05_detail_shows_recovery_note_of_an_auto_approved_request()
    {
        using var handler = Handler(_ => Json(Request(status: AdvRequestStatus.AutoApproved, advisor: false,
            reason: "Kurtarma: kontenjan aşıldı (11/10).")));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentRequestDetail>(p => p.Add(x => x.RequestId, 11));

        page.WaitForAssertion(() => Assert.Equal("Approved automatically", page.Find("[data-testid='status']").TextContent));
        Assert.Equal("System (automatic approval)", page.Find("[data-testid='decided-by']").TextContent);
        Assert.Equal("Kurtarma: kontenjan aşıldı (11/10).", page.Find("[data-testid='reason']").TextContent);
    }

    [Fact]
    public async Task ADV_FR_05_detail_of_someone_elses_or_unknown_request_shows_not_found()
    {
        using var handler = Handler(_ => Error(HttpStatusCode.NotFound, "not_found"));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentRequestDetail>(p => p.Add(x => x.RequestId, 99));

        page.WaitForAssertion(() => Assert.Contains("not found", page.Find("[role='alert']").TextContent));
        Assert.Empty(page.FindAll("[data-testid='status']"));
        Assert.Equal("Request #99", page.Find("[data-testid='course-label']").TextContent);
    }

    [Fact]
    public async Task ADV_FR_05_detail_rejects_a_response_for_a_different_request()
    {
        using var handler = Handler(_ => Json(Request(id: 12)));
        await using var context = Context(handler);
        var page = context.Render<EnrollmentRequestDetail>(p => p.Add(x => x.RequestId, 11));

        page.WaitForAssertion(() => Assert.Equal("invalid_response", page.Find("[role='alert']").GetAttribute("data-error-code")));
        Assert.Empty(page.FindAll("[data-testid='status']"));
    }
}
