using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Web.Adv;
using Moodle.Web.Auth;
using Moodle.Web.Crs;
using Moodle.Web.Pages;
using static Moodle.UnitTests.GrdWebTestSupport;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): ADV 1 ön koşul yönetimi Blazor sayfası (ADV-FR-01, ADV-FR-03; K9/K9b). İş kuralları
/// sunucudadır; testler sayfanın doğru isteği gönderdiğini, sunucu kodlarını doğru anlattığını ve taslağı koruduğunu sınar.
/// </summary>
public sealed class AdvPrerequisiteUiTests
{
    private const string Settings = "/api/v1/courses/7/advising-settings";
    private const string Permissions = "/api/v1/auth/permissions?courseId=7&capabilities=adv.prerequisite.manage";
    private const string Rules = "/api/v1/courses/7/prerequisites";

    private static readonly AdvPrerequisiteRule HardRule = new(11, 7, 3, 1, "Önce temel ders", 1);
    private static readonly AdvPrerequisiteRule SoftRule = new(12, 7, 4, 2, null, 4);

    private static BunitContext Context(Func<GrdWebRequest, HttpResponseMessage> respond, out GrdWebHandler handler)
    {
        var context = new BunitContext();
        handler = new GrdWebHandler((request, _) => Task.FromResult(respond(request)));
        context.Services.AddSingleton(new AdvApiClient(new HttpClient(handler) { BaseAddress = new("http://localhost/") }));
        context.Services.AddSingleton(new CrsApiClient(new HttpClient(handler) { BaseAddress = new("http://localhost/") }));
        context.Services.AddSingleton(new AuthApiClient(new HttpClient(handler) { BaseAddress = new("http://localhost/") }));
        return context;
    }

    private static HttpResponseMessage Failure(HttpStatusCode status, string code, string message = "Password=private detail") =>
        Json(new { error = new { code, message } }, status);

    private static HttpResponseMessage Granted(params string[] permissions) => Json(new AuthPermissions(7, permissions));

    /// <summary>
    /// Ortak yanıtlar: adv.prerequisite.manage verilir, adv.capacity.manage (danışmanlık ayarları) reddedilir; sayfa
    /// ikincisine hiç bakmamalıdır. Ders 3'ün adı okunur, ders 4 (ve diğerleri) CRS'de 403.
    /// </summary>
    private static HttpResponseMessage? Common(GrdWebRequest request) => request.PathAndQuery switch
    {
        Permissions => Granted(AdvPrerequisiteMessages.ManageCapability),
        Settings => Failure(HttpStatusCode.Forbidden, "forbidden"),
        "/api/v1/courses/3" => Json(new CrsCourse(3, 1, "Veri Yapıları", "SENG201", null, true, null, null)),
        var path when path.StartsWith("/api/v1/courses/", StringComparison.Ordinal) && !path.Contains("/prerequisites") =>
            Failure(HttpStatusCode.Forbidden, "forbidden"),
        _ => null
    };

    private static IElement Button(IRenderedComponent<CoursePrerequisites> page, string text) =>
        page.FindAll("button").Single(b => b.TextContent == text);

    private static JsonElement Body(GrdWebRequest request) => JsonDocument.Parse(request.Body!).RootElement;

    [Fact]
    public async Task Capacity_permission_without_prerequisite_permission_shows_no_rules_or_controls()
    {
        // adv.capacity.manage var (danışmanlık ayarları açılır), adv.prerequisite.manage yok: sayfa kapalı kalır.
        await using var context = Context(request => request.PathAndQuery switch
        {
            Permissions => Granted(),
            Settings => Json(new AdvCourseSettings(7, null, false, 0)),
            _ => Json(new[] { HardRule })
        }, out var handler);
        var page = context.Render<CoursePrerequisites>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("do not have permission to manage the prerequisites", page.Find("[role=alert]").TextContent));
        Assert.Empty(page.FindAll("table, input, select, textarea"));
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent == "Add prerequisite");
        // Yetki doğrulanmadan liste istenmez; danışmanlık ayarlarına da bakılmaz.
        Assert.Equal(Permissions, Assert.Single(handler.Requests).PathAndQuery);
    }

    [Fact]
    public async Task Prerequisite_permission_without_capacity_permission_opens_management()
    {
        await using var context = Context(request => Common(request) ?? Json(new[] { HardRule }), out var handler);
        var page = context.Render<CoursePrerequisites>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.NotNull(page.Find("tr[data-rule-id='11']")));
        Assert.Contains(page.FindAll("button"), b => b.TextContent == "Add prerequisite");
        Assert.DoesNotContain(handler.Requests, r => r.PathAndQuery == Settings);
        Assert.Equal(Permissions, handler.Requests.First().PathAndQuery);
    }

    public static TheoryData<int, string> FailedPermissionChecks => new()
    {
        { 401, """{"error":{"code":"not_authenticated","message":"Password=private detail"}}""" },
        { 500, """{"error":{"code":"internal_error","message":"Password=private detail"}}""" },
        { 200, "not json" },
        { 200, """{"courseId":8,"permissions":["adv.prerequisite.manage"]}""" },
        { 200, """{"courseId":7,"permissions":["ADV.PREREQUISITE.MANAGE"]}""" },
        { 200, """{"courseId":7}""" },
    };

    [Theory]
    [MemberData(nameof(FailedPermissionChecks))]
    public async Task Failed_or_unclear_permission_check_never_shows_controls(int status, string body)
    {
        await using var context = Context(request => request.PathAndQuery == Permissions
            ? new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") }
            : Common(request) ?? Json(new[] { HardRule }), out var handler);
        var page = context.Render<CoursePrerequisites>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[role=alert]")));
        Assert.Empty(page.FindAll("table, input, select, textarea"));
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent == "Add prerequisite");
        Assert.Equal(Permissions, Assert.Single(handler.Requests).PathAndQuery);
        Assert.DoesNotContain("Password", page.Markup);
    }

    [Fact]
    public async Task List_shows_kinds_notes_and_course_names_with_id_fallback()
    {
        await using var context = Context(request => Common(request) ?? Json(new[] { SoftRule, HardRule }), out _);
        var page = context.Render<CoursePrerequisites>(p => p.Add(x => x.CourseId, 7));

        page.WaitForAssertion(() => Assert.Contains("Veri Yapıları", page.Find("tr[data-rule-id='11']").TextContent));
        Assert.Contains("Required (Hard)", page.Find("tr[data-rule-id='11']").TextContent);
        Assert.Contains("Önce temel ders", page.Find("tr[data-rule-id='11']").TextContent);
        // CRS adı okuyamazsa (403) yalnızca kimlik gösterilir.
        Assert.StartsWith("Course #4", page.Find("tr[data-rule-id='12'] th").TextContent);
        Assert.Contains("Recommended (Soft)", page.Find("tr[data-rule-id='12']").TextContent);
        Assert.Equal(["11", "12"], page.FindAll("tbody tr").Select(r => r.GetAttribute("data-rule-id")));
        Assert.DoesNotContain("Password", page.Markup);
    }

    [Fact]
    public async Task Create_posts_only_the_contract_fields_and_adds_the_returned_rule()
    {
        var created = new AdvPrerequisiteRule(20, 7, 3, 2, "Önerilir", 1);
        await using var context = Context(request => Common(request) ?? request.Method switch
        {
            "GET" => Json(Array.Empty<AdvPrerequisiteRule>()),
            "POST" => Json(created, HttpStatusCode.Created),
            _ => throw new InvalidOperationException(request.Method)
        }, out var handler);
        var page = context.Render<CoursePrerequisites>(p => p.Add(x => x.CourseId, 7));
        page.WaitForAssertion(() => Assert.Contains("has no prerequisites", page.Markup));

        Button(page, "Add prerequisite").Click();
        Button(page, "Save").Click();                          // boş kimlik: istek gitmez
        Assert.Contains("positive course ID", page.Find("[aria-label='Prerequisite form'] [role=alert]").TextContent);
        Assert.DoesNotContain(handler.Requests, r => r.Method == "POST");

        page.Find("#adv-prereq-required").Change("3");
        page.Find("#adv-prereq-kind").Change("2");
        page.Find("#adv-prereq-note").Change("Recommended");
        Button(page, "Save").Click();

        page.WaitForAssertion(() => Assert.Contains("Prerequisite added", page.Markup));
        Assert.Contains("Veri Yapıları", page.Find("tr[data-rule-id='20']").TextContent);
        var post = Assert.Single(handler.Requests, r => r.Method == "POST");
        Assert.Equal(Rules, post.PathAndQuery);
        Assert.Equal("""{"requiredCourseId":3,"kind":2,"note":"Recommended"}""", JsonSerializer.Serialize(Body(post),
            new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        Assert.Empty(page.FindAll("[aria-label='Prerequisite form']"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "adv_prerequisite_cycle", "cycle")]
    [InlineData(HttpStatusCode.Conflict, "adv_prerequisite_duplicate", "already defined as a prerequisite")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "adv_prerequisite_self", "its own prerequisite")]
    [InlineData(HttpStatusCode.NotFound, "course_not_found", "The prerequisite course was not found")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "validation_failed", "Not en fazla")]
    public async Task Server_rule_errors_are_explained_and_the_form_keeps_the_input(HttpStatusCode status, string code, string text)
    {
        await using var context = Context(request => Common(request) ?? (request.Method == "GET"
            ? Json(new[] { HardRule })
            : Failure(status, code, "Not en fazla 1000 karakter olabilir.")), out var handler);
        var page = context.Render<CoursePrerequisites>(p => p.Add(x => x.CourseId, 7));
        page.WaitForAssertion(() => page.Find("tr[data-rule-id='11']"));

        Button(page, "Add prerequisite").Click();
        page.Find("#adv-prereq-required").Change("9");
        page.Find("#adv-prereq-note").Change("taslak not");
        Button(page, "Save").Click();

        page.WaitForAssertion(() => Assert.Equal(code, page.Find("[role=alert][data-error-code]").GetAttribute("data-error-code")));
        Assert.Contains(text, page.Find("[data-error-code]").TextContent);
        Assert.Equal("9", page.Find("#adv-prereq-required").GetAttribute("value"));
        Assert.Equal("taslak not", page.Find("#adv-prereq-note").GetAttribute("value"));
        Assert.False(Button(page, "Save").HasAttribute("disabled"));    // yalnızca sürüm çakışması kaydetmeyi kilitler
        Assert.Single(page.FindAll("tbody tr"));
        Assert.Single(handler.Requests, r => r.Method == "POST");
    }

    [Fact]
    public async Task Update_version_conflict_keeps_the_draft_and_saves_with_the_refreshed_version()
    {
        var reads = 0;
        var writes = 0;
        await using var context = Context(request => Common(request) ?? request.Method switch
        {
            "GET" => Json(new[] { ++reads == 1 ? HardRule : HardRule with { Kind = 2, Note = "Başkası değiştirdi", Version = 3 } }),
            "PUT" => ++writes == 1
                ? Failure(HttpStatusCode.Conflict, "version_conflict")
                : Json(new AdvPrerequisiteRule(11, 7, 3, 1, "benim notum", 4)),
            _ => throw new InvalidOperationException(request.Method)
        }, out var handler);
        var page = context.Render<CoursePrerequisites>(p => p.Add(x => x.CourseId, 7));
        page.WaitForAssertion(() => page.Find("tr[data-rule-id='11']"));

        Button(page, "Edit").Click();
        Assert.Equal("3", page.Find("#adv-prereq-required").GetAttribute("value"));
        page.Find("#adv-prereq-note").Change("benim notum");
        Button(page, "Save").Click();

        page.WaitForAssertion(() => page.Find("[data-error-code='version_conflict']"));
        Assert.Contains("changed by another action", page.Find("[data-error-code]").TextContent);
        Assert.True(Button(page, "Save").HasAttribute("disabled"));

        Button(page, "Load current list").Click();
        page.WaitForAssertion(() => Assert.Equal("3", page.Find("[data-server-version]").GetAttribute("data-server-version")));
        Assert.Contains("Başkası değiştirdi", page.Find("[data-server-version]").TextContent);
        Assert.Equal("benim notum", page.Find("#adv-prereq-note").GetAttribute("value"));   // taslak korunur
        Assert.Equal(1, writes);

        Button(page, "Save").Click();
        page.WaitForAssertion(() => Assert.Contains("Prerequisite updated", page.Markup));
        var puts = handler.Requests.Where(r => r.Method == "PUT").ToArray();
        Assert.All(puts, put => Assert.Equal(Rules + "/11", put.PathAndQuery));
        Assert.Equal([1L, 3L], puts.Select(put => Body(put).GetProperty("version").GetInt64()));
        // PUT dört alanın hepsini gönderir; boş not null olarak gider.
        Assert.Equal(["requiredCourseId", "kind", "note", "version"], Body(puts[0]).EnumerateObject().Select(p => p.Name));
        Assert.Contains("benim notum", page.Find("tr[data-rule-id='11']").TextContent);
    }

    [Fact]
    public async Task Rule_removed_by_someone_else_closes_the_editor_after_reload()
    {
        var reads = 0;
        await using var context = Context(request => Common(request) ?? request.Method switch
        {
            "GET" => Json(++reads == 1 ? new[] { HardRule } : Array.Empty<AdvPrerequisiteRule>()),
            _ => Failure(HttpStatusCode.Conflict, "version_conflict")
        }, out _);
        var page = context.Render<CoursePrerequisites>(p => p.Add(x => x.CourseId, 7));
        page.WaitForAssertion(() => page.Find("tr[data-rule-id='11']"));
        Button(page, "Edit").Click();
        Button(page, "Save").Click();
        page.WaitForAssertion(() => page.Find("[data-error-code='version_conflict']"));

        Button(page, "Load current list").Click();
        page.WaitForAssertion(() => Assert.Contains("no longer exists", page.Markup));
        Assert.Empty(page.FindAll("[aria-label='Prerequisite form']"));
    }

    [Fact]
    public async Task Delete_requires_confirmation_and_sends_the_row_version()
    {
        await using var context = Context(request => Common(request) ?? request.Method switch
        {
            "GET" => Json(new[] { HardRule, SoftRule }),
            "DELETE" => new HttpResponseMessage(HttpStatusCode.NoContent),
            _ => throw new InvalidOperationException(request.Method)
        }, out var handler);
        var page = context.Render<CoursePrerequisites>(p => p.Add(x => x.CourseId, 7));
        page.WaitForAssertion(() => page.Find("tr[data-rule-id='12']"));

        page.FindAll("tr[data-rule-id='12'] button").Single(b => b.TextContent == "Delete").Click();
        Assert.Contains("Course #4", page.Find("[aria-label='Delete confirmation']").TextContent);
        Assert.DoesNotContain(handler.Requests, r => r.Method == "DELETE");
        Button(page, "Cancel").Click();
        Assert.Empty(page.FindAll("[aria-label='Delete confirmation']"));

        page.FindAll("tr[data-rule-id='12'] button").Single(b => b.TextContent == "Delete").Click();
        Button(page, "Confirm delete").Click();
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("tr[data-rule-id='12']")));
        Assert.Equal(Rules + "/12?version=4", Assert.Single(handler.Requests, r => r.Method == "DELETE").PathAndQuery);
        Assert.Contains("Prerequisite deleted", page.Markup);
        Assert.Single(page.FindAll("tbody tr"));
    }

    [Fact]
    public async Task Delete_version_conflict_keeps_the_row_and_reload_asks_again()
    {
        await using var context = Context(request => Common(request) ?? request.Method switch
        {
            "GET" => Json(new[] { HardRule }),
            _ => Failure(HttpStatusCode.Conflict, "version_conflict")
        }, out var handler);
        var page = context.Render<CoursePrerequisites>(p => p.Add(x => x.CourseId, 7));
        page.WaitForAssertion(() => page.Find("tr[data-rule-id='11']"));
        page.FindAll("tr[data-rule-id='11'] button").Single(b => b.TextContent == "Delete").Click();
        Button(page, "Confirm delete").Click();

        page.WaitForAssertion(() => page.Find("[data-error-code='version_conflict']"));
        Assert.Single(page.FindAll("tbody tr"));
        Button(page, "Load current list").Click();
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("[aria-label='Delete confirmation']")));
        Assert.Single(handler.Requests, r => r.Method == "DELETE");
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "adv_prerequisite_cycle", "cycle")]
    [InlineData(HttpStatusCode.Conflict, "version_conflict", "current list")]
    [InlineData(HttpStatusCode.NotFound, "course_not_found", "not found")]
    [InlineData(HttpStatusCode.Forbidden, "forbidden", "do not have permission")]
    public void Messages_never_echo_server_detail(HttpStatusCode status, string code, string text)
    {
        var message = AdvPrerequisiteMessages.For(new AdvApiException(status, code, "Password=private detail"));
        Assert.Contains(text, message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Password", message);
    }
}
