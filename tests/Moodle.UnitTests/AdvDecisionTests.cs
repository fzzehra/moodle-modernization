using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Api.Advising;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Errors;
using Moodle.Infrastructure.Fakes;
using Moodle.Web.Adv;
using Moodle.Web.Pages;
using static Moodle.UnitTests.GrdWebTestSupport;

namespace Moodle.UnitTests;

/// <summary>YZ destekli (Claude Code): ADV 2 uç gövdesi, kimlik ön kontrolü, Web istemcisi ve danışman onay sayfası.</summary>
public sealed class AdvDecisionTests
{
    private const string PendingPath = "/api/v1/enrollment-requests?status=pending";
    private const string DecisionPath = "/api/v1/enrollment-requests/11/decision";

    private static readonly AdvPendingRequest Pending =
        new(11, 7, "Yazılım Mühendisliği", 42, 1, true, new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero), 1);

    private static readonly AdvDecidedRequest Approved =
        new(11, 7, 42, 2, true, 5, DateTimeOffset.UtcNow, null, Pending.CreatedAt, 2);

    private sealed class User(bool authenticated) : ICurrentUser
    {
        public bool IsAuthenticated => authenticated;
        public int? UserId => authenticated ? 5 : null;
        public string? Username => null;
    }

    private sealed class Policy : IAccessPolicy
    {
        public Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default) =>
            Task.FromResult(false);
    }

    // ------------------------------------------------------------- API gövdesi ve kimlik

    [Theory]
    [InlineData("approve", AdvisorDecision.Approve)]
    [InlineData(" Reject ", AdvisorDecision.Reject)]
    public void ADV_FR_05_decision_body_maps_to_the_contract_request(string decision, AdvisorDecision expected)
    {
        var request = new AdvisorDecisionBody(decision, "not", 3).ToRequest();
        Assert.Equal((expected, "not", 3L), (request.Decision, request.Reason, request.Version));
    }

    [Theory]
    [InlineData("maybe")]
    [InlineData("")]
    [InlineData("1")]
    public void ADV_FR_05_unknown_decision_is_422_invalid_decision(string decision)
    {
        var error = Assert.Throws<AppException>(() => new AdvisorDecisionBody(decision, null, 1).ToRequest());
        Assert.Equal((422, "invalid_decision"), (error.StatusCode, error.Code));
    }

    [Fact]
    public void ADV_FR_05_decision_body_rejects_unknown_and_missing_fields()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<AdvisorDecisionBody>("""{"decision":"approve","version":1,"x":1}""", options));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<AdvisorDecisionBody>("""{"decision":"approve"}""", options));
    }

    [Fact]
    public void ADV_NFR_01_placeholder_identity_returns_503_and_missing_session_401()
    {
        var notReady = Assert.Throws<AppException>(() => new AdvDecisionAuthorization(new FakeCurrentUser(), new Policy()).RequireSession());
        Assert.Equal((503, "auth_not_ready"), (notReady.StatusCode, notReady.Code));
        var unavailable = new UnavailableIdentity();
        Assert.Equal(503, Assert.Throws<AppException>(() => new AdvDecisionAuthorization(unavailable, unavailable).RequireSession()).StatusCode);
        var anonymous = Assert.Throws<AppException>(() => new AdvDecisionAuthorization(new User(false), new Policy()).RequireSession());
        Assert.Equal((401, "not_authenticated"), (anonymous.StatusCode, anonymous.Code));
        new AdvDecisionAuthorization(new User(true), new Policy()).RequireSession();
    }

    // ------------------------------------------------------------- Web istemcisi

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "adv_course_full", "course is full")]
    [InlineData(HttpStatusCode.Conflict, "adv_prerequisite_no_longer_met", "required prerequisite")]
    [InlineData(HttpStatusCode.Conflict, "adv_enrolment_conflict", "remains pending")]
    [InlineData(HttpStatusCode.Conflict, "version_conflict", "Refresh the list")]
    [InlineData(HttpStatusCode.Forbidden, "forbidden", "advisor")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "adv_reason_required", "reason")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "auth_not_ready", "AUTH")]
    public void ADV_FR_04_client_turns_error_codes_into_turkish_messages(HttpStatusCode status, string code, string text)
    {
        var message = AdvApiClient.Friendly(status, code, "Password=private detail");
        Assert.Contains(text, message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Password", message);
    }

    // ------------------------------------------------------------- sayfa

    private static BunitContext Context(GrdWebHandler handler)
    {
        var context = new BunitContext();
        context.Services.AddSingleton(new AdvApiClient(new HttpClient(handler) { BaseAddress = new("http://localhost/") }));
        return context;
    }

    [Fact]
    public async Task ADV_FR_04_page_lists_pending_requests_and_approve_removes_the_row()
    {
        using var handler = Handler(r => r.Method == "GET" ? Json(new[] { Pending }) : Json(Approved));
        await using var context = Context(handler);
        var page = context.Render<AdvisorRequests>();

        page.WaitForAssertion(() => Assert.Contains("Yazılım Mühendisliği", page.Find("tr[data-request-id='11']").TextContent));
        Assert.Contains("Student #42", page.Markup);
        Assert.Equal(PendingPath, handler.Requests.First().PathAndQuery);

        await page.FindAll("tr[data-request-id='11'] button").First(b => b.TextContent == "Approve").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Contains("Request approved", page.Markup));
        var post = Assert.Single(handler.Requests, r => r.Method == "POST");
        Assert.Equal(DecisionPath, post.PathAndQuery);
        Assert.Equal("""{"decision":"approve","reason":null,"version":1}""", post.Body);
        Assert.Contains("There are no requests waiting for approval", page.Markup);
    }

    [Fact]
    public async Task ADV_FR_04_page_shows_the_student_name_in_the_row_and_the_result_message()
    {
        using var handler = Handler(r => r.Method == "GET"
            ? Json(new[] { Pending with { StudentName = "Ada Yilmaz" } }) : Json(Approved));
        await using var context = Context(handler);
        var page = context.Render<AdvisorRequests>();

        page.WaitForAssertion(() => Assert.Contains("Ada Yilmaz", page.Find("tr[data-request-id='11']").TextContent));
        Assert.DoesNotContain("Student #", page.Markup);
        Assert.DoesNotContain("Student names can be shown", page.Markup);

        await page.FindAll("button").First(b => b.TextContent == "Approve").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Contains("Request approved; Ada Yilmaz has been enrolled", page.Markup));
    }

    [Fact]
    public async Task ADV_FR_04_page_uses_shared_table_layout_and_shows_pending_status()
    {
        using var handler = Handler(_ => Json(new[] { Pending }));
        await using var context = Context(handler);
        var page = context.Render<AdvisorRequests>();
        page.WaitForAssertion(() => page.Find("tr[data-request-id='11']"));

        var table = page.Find(".crs-table-wrap > table");
        Assert.False(table.HasAttribute("class"));
        Assert.Empty(page.FindAll(".adv-table"));
        Assert.Equal("Requests waiting for approval: 1", table.QuerySelector("caption")!.TextContent);
        Assert.Contains(page.FindAll("thead th"), th => th.TextContent == "Status");
        Assert.Contains("Waiting for approval", page.Find("tr[data-request-id='11']").TextContent);
        Assert.NotNull(page.Find("td.adv-decision textarea#adv-reason-11"));
        Assert.Equal("crs-primary", page.FindAll("button").First(b => b.TextContent == "Approve").GetAttribute("class"));
        Assert.Equal("crs-danger", page.FindAll("button").First(b => b.TextContent == "Reject").GetAttribute("class"));
    }

    [Fact]
    public async Task ADV_FR_04_pending_status_is_a_badge_with_the_same_text()
    {
        using var handler = Handler(_ => Json(new[] { Pending }));
        await using var context = Context(handler);
        var page = context.Render<AdvisorRequests>();
        page.WaitForAssertion(() => page.Find("tr[data-request-id='11']"));

        var badge = page.Find("tr[data-request-id='11'] td > span.adv-status");
        Assert.Equal("Waiting for approval", badge.TextContent);
        Assert.Equal("Waiting for approval", badge.ParentElement!.TextContent);
    }

    [Fact]
    public async Task ADV_FR_05_page_requires_a_reason_before_rejecting()
    {
        using var handler = Handler(r => r.Method == "GET" ? Json(new[] { Pending }) : Json(Approved with { Status = 3, Reason = "Uygun değil" }));
        await using var context = Context(handler);
        var page = context.Render<AdvisorRequests>();
        page.WaitForAssertion(() => page.Find("textarea#adv-reason-11"));

        var reject = page.FindAll("button").First(b => b.TextContent == "Reject");
        Assert.True(reject.HasAttribute("disabled"));
        await page.Find("textarea#adv-reason-11").InputAsync(new ChangeEventArgs { Value = " Uygun değil " });
        await page.FindAll("button").First(b => b.TextContent == "Reject").ClickAsync(new MouseEventArgs());

        page.WaitForAssertion(() => Assert.Contains("Request rejected", page.Markup));
        using var body = JsonDocument.Parse(Assert.Single(handler.Requests, r => r.Method == "POST").Body!);
        Assert.Equal(("reject", "Uygun değil", 1L), (body.RootElement.GetProperty("decision").GetString(),
            body.RootElement.GetProperty("reason").GetString(), body.RootElement.GetProperty("version").GetInt64()));
    }

    [Fact]
    public async Task ADV_FR_04_page_shows_that_a_full_course_keeps_the_request_pending()
    {
        using var handler = Handler(r => r.Method == "GET" ? Json(new[] { Pending }) : Error(HttpStatusCode.Conflict, "adv_course_full"));
        await using var context = Context(handler);
        var page = context.Render<AdvisorRequests>();
        page.WaitForAssertion(() => page.Find("tr[data-request-id='11']"));

        await page.FindAll("button").First(b => b.TextContent == "Approve").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Equal("adv_course_full", page.Find("[role=alert]").GetAttribute("data-error-code")));
        Assert.Contains("remains pending", page.Find("[role=alert]").TextContent);
        Assert.NotNull(page.Find("tr[data-request-id='11']")); // satır kalır
    }

    [Fact]
    public async Task ADV_NFR_01_page_shows_auth_not_ready_without_a_list()
    {
        using var handler = Handler(_ => Error(HttpStatusCode.ServiceUnavailable, "auth_not_ready"));
        await using var context = Context(handler);
        var page = context.Render<AdvisorRequests>();
        page.WaitForAssertion(() => Assert.Contains("not available yet", page.Find("[role=alert] h2").TextContent));
        Assert.Empty(page.FindAll("table"));
    }
}
