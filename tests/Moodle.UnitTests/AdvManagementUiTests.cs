using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Web.Adv;
using Moodle.Web.Auth;
using Moodle.Web.Pages;
using static Moodle.UnitTests.GrdWebTestSupport;

namespace Moodle.UnitTests;

public sealed class AdvManagementUiTests
{
    private const string Completions = "/api/v1/courses/7/completions";
    private const string Settings = "/api/v1/courses/7/advising-settings";
    private const string Permissions = "/api/v1/auth/permissions?courseId=7&capabilities=adv.prerequisite.manage";

    private static BunitContext Context(Func<GrdWebRequest, HttpResponseMessage> respond, out GrdWebHandler handler)
    {
        var context = new BunitContext();
        handler = new GrdWebHandler((request, _) => Task.FromResult(respond(request)));
        context.Services.AddSingleton(new AdvApiClient(new HttpClient(handler) { BaseAddress = new("http://localhost/") }));
        context.Services.AddSingleton(new AuthApiClient(new HttpClient(handler) { BaseAddress = new("http://localhost/") }));
        return context;
    }

    private static HttpResponseMessage Failure(HttpStatusCode status, string code) =>
        Json(new { error = new { code } }, status);

    // prerequisites: "granted" yetki verilir, "missing" yetki listede yok, "failed" yetki sorgusu başarısız (500).
    [Theory]
    [InlineData(true, false, "missing")]
    [InlineData(false, true, "missing")]
    [InlineData(false, false, "granted")]
    [InlineData(false, true, "failed")]
    [InlineData(true, true, "granted")]
    public async Task Course_links_require_independent_successful_management_checks(bool allowCompletions, bool allowSettings, string prerequisites)
    {
        await using var context = Context(request => request.PathAndQuery switch
        {
            Completions when allowCompletions => Json(Array.Empty<AdvCompletion>()),
            Settings when allowSettings => Json(new AdvCourseSettings(7, null, false, 0)),
            Permissions when prerequisites == "granted" => Json(new AuthPermissions(7, ["adv.prerequisite.manage"])),
            Permissions when prerequisites == "missing" => Json(new AuthPermissions(7, [])),
            Permissions => Failure(HttpStatusCode.InternalServerError, "internal_error"),
            _ => Failure(HttpStatusCode.Forbidden, "forbidden")
        }, out var handler);
        var page = context.Render<AdvManagementLinks>(p => p.Add(x => x.CourseId, 7));
        // Ön koşul bağlantısı yalnız adv.prerequisite.manage yetkisine bağlıdır; danışmanlık ayarları denetiminden bağımsızdır.
        string[] expected =
        [
            .. allowCompletions ? ["courses/7/manage-completions"] : Array.Empty<string>(),
            .. allowSettings ? ["courses/7/manage-advising-settings"] : Array.Empty<string>(),
            .. prerequisites == "granted" ? ["courses/7/manage-prerequisites"] : Array.Empty<string>(),
        ];
        page.WaitForAssertion(() => Assert.Equal(expected, page.FindAll("a").Select(a => a.GetAttribute("href"))));
        Assert.Equal(3, handler.Requests.Count);
        Assert.All(handler.Requests, r => Assert.Equal("GET", r.Method));
    }

    [Theory]
    [InlineData(typeof(CourseCompletions))]
    [InlineData(typeof(CourseAdvisingSettings))]
    public async Task Direct_access_denial_never_reveals_management_controls(Type component)
    {
        await using var context = Context(_ => Failure(HttpStatusCode.Forbidden, "forbidden"), out var handler);
        var page = context.Render(builder =>
        {
            builder.OpenComponent(0, component);
            builder.AddAttribute(1, "CourseId", 7);
            builder.CloseComponent();
        });
        page.WaitForAssertion(() => Assert.Contains("do not have permission to manage", page.Find("[role=alert]").TextContent));
        Assert.Empty(page.FindAll("input, table"));
        Assert.Equal("GET", Assert.Single(handler.Requests).Method);
    }

    [Fact]
    public async Task Completions_keep_imports_read_only_and_round_trip_utc_at_microsecond_precision()
    {
        var imported = new AdvCompletion(41, 7, DateTimeOffset.Parse("2026-12-08T00:15:00.123456+03:00"), 2);
        var initial = imported with { StudentUserId = 42, Source = 1 };
        var updated = initial with { CompletedAt = DateTimeOffset.Parse("2026-12-08T00:05:10.654321Z") };
        await using var context = Context(request => request.Method switch
        {
            "GET" => Json(new[] { imported, initial }),
            "PUT" => Json(updated with { StudentUserId = int.Parse(request.PathAndQuery.Split('/')[^1]) }),
            "DELETE" => new HttpResponseMessage(HttpStatusCode.NoContent),
            _ => throw new InvalidOperationException()
        }, out var handler);
        var page = context.Render<CourseCompletions>(p => p.Add(x => x.CourseId, 7));
        page.WaitForAssertion(() => Assert.Contains("2026-12-07 21:15:00.123456", page.Find("[data-student-id='41']").TextContent));
        Assert.Empty(page.Find("[data-student-id='41']").QuerySelectorAll("button"));
        page.Find("[data-student-id='42'] button").Click();
        Assert.Equal("2026-12-07T21:15:00.123456", page.Find("#adv-completed-at").GetAttribute("value"));
        page.Find("#adv-completed-at").Change("2026-12-08T00:05:10.654321");
        page.FindAll("button").Single(b => b.TextContent == "Save").Click();
        page.WaitForAssertion(() => Assert.Contains("2026-12-08 00:05:10.654321", page.Find("[data-student-id='42']").TextContent));
        using var update = JsonDocument.Parse(Assert.Single(handler.Requests, r => r.Method == "PUT").Body!);
        Assert.Single(update.RootElement.EnumerateObject());
        Assert.Equal(updated.CompletedAt, update.RootElement.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(TimeSpan.Zero, update.RootElement.GetProperty("completedAt").GetDateTimeOffset().Offset);

        page.FindAll("button").Single(b => b.TextContent == "Add completion").Click();
        page.Find("#adv-student").Change("99");
        page.Find("#adv-completed-at").Change("2026-12-08T00:05");
        page.FindAll("button").Single(b => b.TextContent == "Save").Click();
        page.WaitForAssertion(() => Assert.Contains("Manual", page.Find("[data-student-id='99']").TextContent));
        Assert.Contains(handler.Requests, request => request.Method == "PUT" && request.PathAndQuery == Completions + "/99");

        page.FindAll("[data-student-id='42'] button").Single(b => b.TextContent == "Delete").Click();
        Assert.DoesNotContain(handler.Requests, request => request.Method == "DELETE");
        page.FindAll("button").Single(b => b.TextContent == "Confirm delete").Click();
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("[data-student-id='42']")));
        Assert.Contains(handler.Requests, request => request.Method == "DELETE" && request.PathAndQuery == Completions + "/42");
    }

    [Fact]
    public async Task Settings_conflict_preserves_draft_and_explicit_save_uses_refreshed_version()
    {
        var reads = 0;
        var writes = 0;
        await using var context = Context(request => request.Method == "GET"
            ? Json(++reads == 1 ? new AdvCourseSettings(7, 4, false, 0) : new AdvCourseSettings(7, 12, false, 2))
            : ++writes == 1 ? Failure(HttpStatusCode.Conflict, "version_conflict")
                : Json(new AdvCourseSettings(7, null, true, 3)), out var handler);
        var page = context.Render<CourseAdvisingSettings>(p => p.Add(x => x.CourseId, 7));
        page.WaitForAssertion(() => Assert.Equal("4", page.Find("#adv-capacity").GetAttribute("value")));
        page.Find("#adv-unlimited").Change(true);
        page.Find("#adv-approval").Change(true);
        page.FindAll("button").Single(b => b.TextContent == "Save").Click();
        page.WaitForAssertion(() => page.Find("[data-error-code='version_conflict']"));
        Assert.True(page.FindAll("button").Single(b => b.TextContent == "Save").HasAttribute("disabled"));
        page.FindAll("button").Single(b => b.TextContent == "Load current settings").Click();
        page.WaitForAssertion(() => Assert.Contains("12", page.Find("[aria-label='Current settings on the server']").TextContent));
        Assert.Equal(1, writes);
        Assert.True(page.Find("#adv-unlimited").HasAttribute("checked"));
        Assert.True(page.Find("#adv-approval").HasAttribute("checked"));
        page.FindAll("button").Single(b => b.TextContent == "Save").Click();
        page.WaitForAssertion(() => Assert.Contains("settings saved", page.Markup));
        var bodies = handler.Requests.Where(r => r.Method == "PUT").Select(r =>
            JsonSerializer.Deserialize<AdvSettingsUpdate>(r.Body!, new JsonSerializerOptions(JsonSerializerDefaults.Web))).ToArray();
        using var firstBody = JsonDocument.Parse(handler.Requests.First(r => r.Method == "PUT").Body!);
        Assert.Equal(JsonValueKind.Null, firstBody.RootElement.GetProperty("maxActiveStudents").ValueKind);
        Assert.Equal(new AdvSettingsUpdate(null, true, 0), bodies[0]);
        Assert.Equal(new AdvSettingsUpdate(null, true, 2), bodies[1]);
    }
}
