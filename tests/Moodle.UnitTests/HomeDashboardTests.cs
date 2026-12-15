using System.Net;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Web.Assignments;
using Moodle.Web.Home;
using Moodle.Web.Pages;
using static Moodle.UnitTests.GrdWebTestSupport;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): ana sayfa panosu. Veriler yalnız mevcut uçlardan okunur; derslerim yetkiye göre süzülür,
/// geçmiş teslimler gösterilmez, bir bölümün hatası diğerlerini bozmaz, oturum yoksa hiç istek atılmaz.
/// </summary>
public sealed class HomeDashboardTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
    private const string Perms = "capabilities=mod%2Fassign%3Asubmit%2Cmod%2Fassign%3Agrade";

    private static HttpResponseMessage Respond(GrdWebRequest r) => r.PathAndQuery switch
    {
        "/api/v1/courses" => Json(new[]
        {
            new { id = 7, categoryId = 1, fullName = "Software Engineering", shortName = "SE101", visible = true },
            new { id = 8, categoryId = 1, fullName = "Databases", shortName = "DB201", visible = true },
            new { id = 9, categoryId = 1, fullName = "Not mine", shortName = "NM1", visible = true },
        }),
        "/api/v1/auth/permissions?courseId=7&" + Perms => Json(new { courseId = 7, permissions = new[] { "mod/assign:submit" } }),
        "/api/v1/auth/permissions?courseId=8&" + Perms => Json(new { courseId = 8, permissions = new[] { "mod/assign:grade" } }),
        "/api/v1/auth/permissions?courseId=9&" + Perms => Json(new { courseId = 9, permissions = Array.Empty<string>() }),
        "/api/v1/courses/7/assignments" => Json(new[]
        {
            Assignment(1, 7, "Report", Now.AddDays(3)),
            Assignment(2, 7, "Old quiz", Now.AddDays(-1)),
            Assignment(3, 7, "No due date", null),
        }),
        "/api/v1/courses/8/assignments" => Json(new[] { Assignment(4, 8, "Mark projects", Now.AddHours(20)) }),
        "/api/v1/courses/7/my-grades" => Json(new
        {
            courseId = 7,
            items = new object[]
            {
                new { itemId = 1, name = "Midterm", minScore = 0m, maxScore = 100m, score = (decimal?)82m },
                new { itemId = 2, name = "Final", minScore = 0m, maxScore = 100m, score = (decimal?)null },
            },
        }),
        "/api/v1/enrollment-requests/mine" => Json(new[] { new { status = 1 }, new { status = 2 }, new { status = 4 }, new { status = 3 } }),
        "/api/v1/students/me/plan" => Error(HttpStatusCode.Forbidden, "forbidden"),
        _ => Error(HttpStatusCode.NotFound, "not_found", "Not found"),
    };

    private static object Assignment(int id, int courseId, string title, DateTimeOffset? due) => new
    {
        id, courseId, sectionId = 1, title, instructions = "", opensAt = (DateTimeOffset?)null, dueAt = due,
        cutoffAt = (DateTimeOffset?)null, requiresConfirmation = false,
    };

    private static AsgClient Client(GrdWebHandler handler)
    {
        var http = new DefaultHttpContext();
        http.Request.Scheme = "http";
        http.Request.Host = new HostString("localhost");
        return new AsgClient(new HttpClient(handler) { BaseAddress = new("http://localhost/") }, new HttpContextAccessor { HttpContext = http });
    }

    [Fact]
    public async Task Loader_builds_dashboard_from_existing_endpoints()
    {
        using var handler = Handler(Respond);
        var data = await new DashboardLoader(Client(handler), new FixedClock(Now)).LoadAsync();

        Assert.Equal(["Databases", "Software Engineering"], data.Courses.Select(c => c.FullName));
        Assert.True(data.Courses.Single(c => c.Id == 8).IsTeacher);
        Assert.Equal(["Mark projects", "Report"], data.Deadlines.Select(d => d.Title)); // geçmiş ve tarihsiz yok, en yakın önce
        Assert.True(data.Deadlines[0].Teaching);
        Assert.Equal("Midterm", Assert.Single(data.Grades).Name); // not verilmemiş kalem yok; öğretmen dersi için istek yok
        Assert.DoesNotContain(handler.Requests, r => r.PathAndQuery == "/api/v1/courses/8/my-grades");
        Assert.Equal(new DashboardRequests(1, 2, 1), data.Requests);
        Assert.Empty(data.Suggestions); // plan 403: bölüm boş kalır, pano yine yüklenir
        Assert.False(data.CoursesUnavailable);
    }

    [Fact]
    public async Task Loader_survives_when_courses_cannot_be_listed()
    {
        using var handler = Handler(_ => Error(HttpStatusCode.ServiceUnavailable, "auth_not_ready"));
        var data = await new DashboardLoader(Client(handler), new FixedClock(Now)).LoadAsync();

        Assert.True(data.CoursesUnavailable);
        Assert.Empty(data.Courses);
        Assert.Null(data.Requests);
    }

    [Fact]
    public void Home_renders_portal_sections_for_signed_in_user()
    {
        using var handler = Handler(Respond);
        using var context = new BunitContext();
        context.AddAuthorization().SetAuthorized("ogrenci1");
        context.Services.AddSingleton(Client(handler));
        context.Services.AddSingleton<TimeProvider>(new FixedClock(Now));

        var home = context.Render<Home>();

        home.WaitForAssertion(() => Assert.NotEmpty(home.FindAll("[data-testid=deadlines] li")));
        Assert.EndsWith(", ogrenci1", home.Find("h1").TextContent);
        Assert.Equal(2, home.FindAll("[data-testid=my-courses] li").Count);
        Assert.Contains("Midterm", home.Find("[data-testid=grades]").TextContent);
        Assert.Contains("Pending", home.Find("[data-testid=requests]").TextContent);
        Assert.Empty(home.FindAll("[data-testid=suggestions]"));
        Assert.Empty(home.FindAll("a[href='admin/files']"));
    }

    [Fact]
    public void Home_offers_log_in_and_sends_no_requests_when_signed_out()
    {
        using var handler = Handler(Respond);
        using var context = new BunitContext();
        context.AddAuthorization();
        context.Services.AddSingleton(Client(handler));
        context.Services.AddSingleton<TimeProvider>(new FixedClock(Now));

        var home = context.Render<Home>();

        Assert.Equal("Log in", home.Find("a.app-login").TextContent);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(0, "Due today")]
    [InlineData(1, "Tomorrow")]
    [InlineData(4, "In 4 days")]
    public void Due_text_counts_calendar_days(int days, string expected) =>
        Assert.Equal(expected, new DashboardFormat(Now).DueText(Now.AddDays(days)));

    [Theory]
    [InlineData("SENG101", "SENG", "101")]
    [InlineData("CENG301", "CENG", "301")]
    [InlineData("MATHEMATICS", "MATH", "")]
    [InlineData("101", "101", "")]
    [InlineData("--", "#", "")]
    public void Course_badge_shows_area_over_code(string shortName, string area, string code) =>
        Assert.Equal((area, code), DashboardFormat.Badge(shortName));

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
