using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Web.Crs;
using Moodle.Web.Grd;
using Moodle.Web.Pages;
using static Moodle.UnitTests.GrdWebTestSupport;

namespace Moodle.UnitTests;

/// <summary>GRD Blazor sayfaları: yükleme, veri, boş durum, hata mesajları, kaydetme akışı ve sayfalama.</summary>
public sealed class GrdBlazorTests
{
    private static IRenderedComponent<IComponent> RenderPage(BunitContext context, Type pageType) =>
        context.Render(builder =>
        {
            builder.OpenComponent(0, pageType);
            if (pageType == typeof(GradeEditor))
            {
                builder.AddAttribute(1, nameof(GradeEditor.AssignmentId), 10);
                builder.AddAttribute(2, nameof(GradeEditor.LearnerId), 3);
            }
            else
            {
                builder.AddAttribute(1, "CourseId", 7);
            }
            builder.CloseComponent();
        });

    public static IEnumerable<object[]> Pages() =>
        new[] { typeof(GradeEditor), typeof(MyGrades), typeof(Gradebook) }.Select(x => new object[] { x });

    public static IEnumerable<object[]> PageErrors()
    {
        var errors = new (int Status, string Code, string Text)[]
        {
            (401, "not_authenticated", "need to log in"),
            (404, "not_found", "not found"),
            (503, "auth_not_ready", "AUTH"),
            (500, "internal_error", "try again later"),
        };
        foreach (var page in new[] { typeof(GradeEditor), typeof(MyGrades), typeof(Gradebook) })
            foreach (var (status, code, text) in errors)
                yield return [page, status, code, text];
    }

    // ---- Ortak durumlar ----

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task GRD_pages_show_loading_until_the_API_answers(Type pageType)
    {
        var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new GrdWebHandler((_, _) => pending.Task);
        await using var context = Context(handler);
        var page = RenderPage(context, pageType);

        page.WaitForAssertion(() => Assert.Contains("Loading grades", page.Markup));
        Assert.Empty(page.FindAll("table"));
        Assert.Empty(page.FindAll("form"));

        page.WaitForAssertion(() => Assert.Single(handler.Requests));
        pending.SetResult(Default(Assert.Single(handler.Requests)));
        page.WaitForAssertion(() => Assert.DoesNotContain("Loading grades", page.Markup));
    }

    [Theory]
    [InlineData(typeof(GradeEditor))]
    [InlineData(typeof(MyGrades))]
    [InlineData(typeof(Gradebook))]
    public async Task GRD_pages_show_a_clear_access_message_on_403_without_retry(Type pageType)
    {
        using var handler = Handler(_ => Error(HttpStatusCode.Forbidden, "forbidden"));
        await using var context = Context(handler);
        var page = RenderPage(context, pageType);

        page.WaitForAssertion(() => Assert.Equal("You don't have access to this", page.Find("[data-testid=access-denied] h2").TextContent));
        Assert.Contains("do not have permission", page.Find("[role=alert]").TextContent);
        Assert.DoesNotContain("private", page.Markup);
        Assert.Empty(page.FindAll("[role=alert] button"));
        Assert.Empty(page.FindAll("table"));
    }

    [Theory]
    [MemberData(nameof(PageErrors))]
    public async Task GRD_pages_explain_each_error_without_internal_details(Type pageType, int status, string code, string text)
    {
        using var handler = Handler(_ => Error((HttpStatusCode)status, code));
        await using var context = Context(handler);
        var page = RenderPage(context, pageType);

        page.WaitForAssertion(() => Assert.Contains(text, page.Find("[role=alert]").TextContent));
        Assert.Equal(code, page.Find("[role=alert]").GetAttribute("data-error-code"));
        Assert.DoesNotContain("private", page.Markup);
        Assert.Empty(page.FindAll("table"));
        Assert.Empty(page.FindAll("form"));
        if (code == "auth_not_ready")
            Assert.Contains("Grade actions are not available yet", page.Find("[role=alert] h2").TextContent);

        // Yeniden deneme yalnızca aynı okuma isteğini tekrarlar.
        await page.Find("[role=alert] button").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Equal(2, handler.Requests.Count));
        Assert.All(handler.Requests, x => Assert.Equal("GET", x.Method));
    }

    // ---- GradeEditor (GRD-FR-01, BR-01, BR-02) ----

    [Fact]
    public async Task GRD_FR_01_editor_shows_current_score_bounds_and_feedback()
    {
        using var handler = Handler();
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(GradeEditor));

        page.WaitForAssertion(() => Assert.Equal("85", page.Find("[data-testid=current-score]").TextContent));
        Assert.Equal("0–100", page.Find("[data-testid=score-range]").TextContent);
        Assert.Contains("11/18/2026 9:30 AM UTC", page.Markup);
        Assert.Contains("Assignment #10 · Student #3 · Attempt 0", page.Markup);
        Assert.Equal("85", page.Find("#grade-score").GetAttribute("value"));
        Assert.Equal("İyi çalışma", page.Find("#grade-feedback").GetAttribute("value"));
        Assert.Equal("any", page.Find("#grade-score").GetAttribute("step"));
        Assert.Equal(GradePath, Assert.Single(handler.Requests).PathAndQuery);
    }

    // API puanı veritabanı ölçeğiyle döndürür (85.00000); kutu sondaki sıfırları göstermez, değer değişmez.
    [Theory]
    [InlineData("85.00000", "85")]
    [InlineData("85.50000", "85.5")]
    [InlineData("0.12345", "0.12345")]
    [InlineData("0.00000", "0")]
    [InlineData("100.00000", "100")]
    public async Task GRD_FR_01_score_box_drops_trailing_zeros_in_any_culture(string stored, string shown)
    {
        var score = decimal.Parse(stored, System.Globalization.CultureInfo.InvariantCulture);
        var view = new GrdGradeView(Assessment with { Score = score }, 0m, 100m, Assessment.Version);
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
        try
        {
            using var handler = Handler(_ => Json(view));
            await using var context = Context(handler);
            var page = RenderPage(context, typeof(GradeEditor));

            page.WaitForAssertion(() => Assert.Equal(shown, page.Find("#grade-score").GetAttribute("value")));
            Assert.Equal(score, GradeEditModel.From(view).ToRequest(view.Version).Score);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task GRD_FR_01_ungraded_learner_is_shown_and_first_save_uses_version_0()
    {
        using var handler = Handler(request => request.Method == "PUT"
            ? Json(new GrdGradeSaveResult(Assessment with { Score = 70m, Feedback = null }, true, 0m, 100m))
            : Json(EmptyView));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(GradeEditor));

        page.WaitForAssertion(() => Assert.Equal("Not graded yet", page.Find("[data-testid=current-score]").TextContent));
        page.Find("#grade-score").Change("70");
        await page.Find("form").SubmitAsync(EventArgs.Empty);

        using var body = JsonDocument.Parse(Assert.Single(handler.Requests, x => x.Method == "PUT").Body!);
        Assert.Equal(70m, body.RootElement.GetProperty("score").GetDecimal());
        Assert.Equal(0, body.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("feedback").ValueKind);
    }

    [Fact]
    public async Task GRD_BR_01_save_sends_version_and_reports_gradebook_transfer()
    {
        using var handler = Handler(request => request.Method == "PUT"
            ? Json(new GrdGradeSaveResult(Assessment with { Score = 90.5m, Feedback = "Daha iyi", Version = 2 }, true, 0m, 100m))
            : Default(request));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(GradeEditor));
        page.WaitForAssertion(() => Assert.Equal("85", page.Find("[data-testid=current-score]").TextContent));

        page.Find("#grade-score").Change("90.5");
        page.Find("#grade-feedback").Change("Daha iyi");
        await page.Find("form").SubmitAsync(EventArgs.Empty);

        page.WaitForAssertion(() => Assert.Contains("Grade saved and transferred to the gradebook.", page.Find(".crs-success").TextContent));
        Assert.Equal("90.5", page.Find("[data-testid=current-score]").TextContent);
        var put = Assert.Single(handler.Requests, x => x.Method == "PUT");
        Assert.Equal(GradePath, put.PathAndQuery);
        using var body = JsonDocument.Parse(put.Body!);
        Assert.Equal(90.5m, body.RootElement.GetProperty("score").GetDecimal());
        Assert.Equal("Daha iyi", body.RootElement.GetProperty("feedback").GetString());
        Assert.Equal(1, body.RootElement.GetProperty("version").GetInt32());

        // Sonraki kayıt yanıttaki yeni sürümü kullanır.
        await page.Find("form").SubmitAsync(EventArgs.Empty);
        using var second = JsonDocument.Parse(handler.Requests.Where(x => x.Method == "PUT").Last().Body!);
        Assert.Equal(2, second.RootElement.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task GRD_BR_01_older_attempt_save_reports_that_the_gradebook_is_protected()
    {
        using var handler = Handler(request => request.Method == "PUT"
            ? Json(new GrdGradeSaveResult(Assessment with { Version = 2 }, false, 0m, 100m))
            : Default(request));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(GradeEditor));
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("form")));

        await page.Find("form").SubmitAsync(EventArgs.Empty);
        page.WaitForAssertion(() => Assert.Contains("The gradebook is unchanged", page.Find(".crs-success").TextContent));
    }

    [Fact]
    public async Task GRD_BR_02_out_of_range_score_shows_a_form_error_and_keeps_the_input()
    {
        using var handler = Handler(request => request.Method == "PUT"
            ? Error(HttpStatusCode.UnprocessableEntity, "validation_failed", "Puan 0 ile 100 arasında olmalıdır.")
            : Default(request));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(GradeEditor));
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("form")));

        page.Find("#grade-score").Change("101");
        await page.Find("form").SubmitAsync(EventArgs.Empty);

        page.WaitForAssertion(() => Assert.Equal("Puan 0 ile 100 arasında olmalıdır.", page.Find("form #grade-score-error").TextContent));
        Assert.Equal("true", page.Find("#grade-score").GetAttribute("aria-invalid"));
        Assert.Equal("101", page.Find("#grade-score").GetAttribute("value"));
        Assert.Equal("85", page.Find("[data-testid=current-score]").TextContent);
        Assert.Empty(page.FindAll("section[role=alert]"));
        Assert.False(page.Find("fieldset").HasAttribute("disabled"));
    }

    [Theory]
    [InlineData("grade_locked", "it is locked")]
    [InlineData("grade_overridden", "has been overridden")]
    public async Task GRD_BR_01_protected_gradebook_value_shows_a_protected_message(string code, string reason)
    {
        using var handler = Handler(request => request.Method == "PUT"
            ? Error(HttpStatusCode.Conflict, code)
            : Default(request));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(GradeEditor));
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("form")));

        page.Find("#grade-score").Change("60");
        await page.Find("form").SubmitAsync(EventArgs.Empty);

        page.WaitForAssertion(() => Assert.Equal("This grade is protected in the gradebook", page.Find("[role=alert] h2").TextContent));
        Assert.Contains("This grade is protected in the gradebook", page.Find("[role=alert] p").TextContent);
        Assert.Contains(reason, page.Find("[role=alert] p").TextContent);
        Assert.Equal("85", page.Find("[data-testid=current-score]").TextContent);
        Assert.Equal("60", page.Find("#grade-score").GetAttribute("value"));
        Assert.Empty(page.FindAll(".crs-success"));
    }

    [Fact]
    public async Task GRD_FR_01_version_conflict_asks_to_refresh_and_refresh_loads_the_current_value()
    {
        var current = GradedView;
        using var handler = Handler(request => request.Method == "PUT"
            ? Error(HttpStatusCode.Conflict, "version_conflict")
            : Json(current));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(GradeEditor));
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("form")));

        page.Find("#grade-score").Change("60");
        await page.Find("form").SubmitAsync(EventArgs.Empty);
        page.WaitForAssertion(() => Assert.Contains("Someone else changed", page.Find("[role=alert] p").TextContent));
        Assert.Equal("Changed by someone else", page.Find("[role=alert] h2").TextContent);
        Assert.Equal("Refresh", page.Find("[role=alert] button").TextContent);

        current = new GrdGradeView(Assessment with { Score = 77m, Version = 3 }, 0m, 100m, 3);
        await page.Find("[role=alert] button").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Equal("77", page.Find("[data-testid=current-score]").TextContent));
        Assert.Equal("77", page.Find("#grade-score").GetAttribute("value"));
        Assert.Empty(page.FindAll("[role=alert]"));

        await page.Find("form").SubmitAsync(EventArgs.Empty);
        using var body = JsonDocument.Parse(handler.Requests.Where(x => x.Method == "PUT").Last().Body!);
        Assert.Equal(3, body.RootElement.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task GRD_FR_01_pending_save_disables_duplicate_writes()
    {
        var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new GrdWebHandler((request, _) => request.Method == "PUT" ? pending.Task : Task.FromResult(Default(request)));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(GradeEditor));
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("form")));

        var submit = page.Find("form").SubmitAsync(EventArgs.Empty);
        page.WaitForAssertion(() => Assert.True(page.Find("fieldset").HasAttribute("disabled")));
        Assert.Single(handler.Requests, x => x.Method == "PUT");
        pending.SetResult(Json(new GrdGradeSaveResult(Assessment with { Version = 2 }, true, 0m, 100m)));
        await submit;
        page.WaitForAssertion(() => Assert.False(page.Find("fieldset").HasAttribute("disabled")));
    }

    [Fact]
    public async Task GRD_FR_01_attempt_is_taken_from_the_query_string()
    {
        using var handler = Handler(_ => Json(GradedView));
        await using var context = Context(handler);
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("assignments/10/learners/3/grade?attempt=2");
        var page = RenderPage(context, typeof(GradeEditor));

        page.WaitForAssertion(() => Assert.Contains("Attempt 2", page.Markup));
        page.WaitForAssertion(() => Assert.Equal("/api/v1/assignments/10/learners/3/attempts/2/grade",
            Assert.Single(handler.Requests).PathAndQuery));
    }

    // ---- MyGrades (GRD-FR-02, NFR-01) ----

    [Fact]
    public async Task GRD_FR_02_my_grades_lists_items_with_dash_for_empty_scores()
    {
        using var handler = Handler();
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(MyGrades));

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));
        var first = page.Find("tr[data-item-id='1']");
        Assert.Contains("Ödev 1", first.TextContent);
        Assert.Contains("85", first.QuerySelector(".grd-score")!.TextContent);
        Assert.Contains("0–100", first.TextContent);
        var second = page.Find("tr[data-item-id='2']");
        Assert.StartsWith("—", second.QuerySelector(".grd-score")!.TextContent);
        Assert.Contains("0–20", second.TextContent);
        Assert.Equal(new GrdWebRequest("GET", MyGradesPath, null), Assert.Single(handler.Requests));
    }

    [Fact]
    public async Task GRD_FR_02_my_grades_shows_feedback_as_text_and_marks_missing_feedback()
    {
        const string feedback = "First line\n<script>alert(1)</script> <b>bold</b>";
        using var handler = Handler(_ => Json(new GrdMyGrades(7,
            [new(1, "Essay", 0m, 100m, null, feedback), new(2, "Quiz", 0m, 20m, 10m)])));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(MyGrades));

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));
        Assert.Equal(["Grade item", "Grade", "Range", "Feedback"], page.FindAll("thead th").Select(x => x.TextContent));
        var text = page.Find("tr[data-item-id='1'] .grd-feedback");
        Assert.Equal(feedback, text.TextContent);
        Assert.Empty(text.Children);
        Assert.Empty(page.FindAll("script, tbody b"));
        var empty = page.Find("tr[data-item-id='2'] td:last-child");
        Assert.Equal("—", empty.QuerySelector("[aria-hidden=true]")!.TextContent);
        Assert.Equal("No feedback", empty.QuerySelector(".grd-sr")!.TextContent);
    }

    [Fact]
    public async Task GRD_FR_02_my_grades_empty_course_shows_a_message()
    {
        using var handler = Handler(_ => Json(new GrdMyGrades(7, [])));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(MyGrades));
        page.WaitForAssertion(() => Assert.Contains("no grades to show", page.Markup));
        Assert.Empty(page.FindAll("table"));
    }

    // ---- Gradebook (GRD-FR-03, GRD-FR-04) ----

    [Fact]
    public async Task GRD_FR_03_gradebook_keeps_caption_legend_and_header_markup()
    {
        using var handler = Handler(request =>
            request.PathAndQuery == GradebookPath ? Json(FirstPage) : Default(request));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(Gradebook));

        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("tbody tr")));
        Assert.StartsWith("Students on this page: ", page.Find(".crs-table-wrap > table.grd-table > caption").TextContent);
        Assert.Equal(["Locked", "Overridden", "Hidden from student"],
            page.FindAll(".grd-legend > span").Select(x => x.TextContent.Trim().Split(' ', 2)[^1].Trim()));
        Assert.Equal("col", page.Find("thead th:first-child").GetAttribute("scope"));
        Assert.All(page.FindAll("tbody tr"), row => Assert.Equal("row", row.QuerySelector("th")!.GetAttribute("scope")));
    }

    [Fact]
    public async Task GRD_FR_03_gradebook_shows_learners_items_flags_and_editor_links()
    {
        var gradebook = FirstPage with
        {
            Learners = [.. FirstPage.Learners, new(5, [new(1, 78m, 0, false, true, true)])],
        };
        using var handler = Handler(request =>
            request.PathAndQuery == GradebookPath ? Json(gradebook) : Default(request));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(Gradebook));

        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll("tbody tr").Count));
        Assert.Contains("Student #3", page.Find("tr[data-learner-id='3'] th").TextContent);
        Assert.DoesNotContain("Student names will be shown", page.Markup);

        var headers = page.FindAll("thead th[data-item-id]");
        Assert.Equal(["1", "2"], headers.Select(x => x.GetAttribute("data-item-id")));
        Assert.Contains("0–100", headers[0].TextContent);
        Assert.Empty(headers[0].QuerySelectorAll("[data-flag]"));
        Assert.NotNull(headers[1].QuerySelector("[data-flag=hidden]"));

        // Ödev hücresi değerlendirme ekranına, en son deneme ile bağlanır.
        var lockedCell = page.Find("tr[data-learner-id='3'] td[data-item-id='1']");
        Assert.Equal("assignments/10/learners/3/grade?attempt=1&courseId=7", lockedCell.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("85", lockedCell.QuerySelector("a")!.TextContent);
        Assert.NotNull(lockedCell.QuerySelector("[data-flag=locked]"));
        Assert.Null(lockedCell.QuerySelector("[data-flag=overridden]"));

        var overriddenCell = page.Find("tr[data-learner-id='4'] td[data-item-id='1']");
        Assert.Equal("assignments/10/learners/4/grade?courseId=7", overriddenCell.QuerySelector("a")!.GetAttribute("href"));
        Assert.NotNull(overriddenCell.QuerySelector("[data-flag=overridden]"));
        Assert.Null(overriddenCell.QuerySelector("[data-flag=locked]"));
        Assert.Contains("Overridden", overriddenCell.TextContent);

        // T-GRD-06: both protection indicators and their accessible text belong to the same grade.
        var protectedCell = page.Find("tr[data-learner-id='5'] td[data-item-id='1']");
        Assert.Equal("Locked", protectedCell.QuerySelector("[data-flag=locked] .grd-sr")?.TextContent);
        Assert.Equal("Overridden",
            protectedCell.QuerySelector("[data-flag=overridden] .grd-sr")?.TextContent);

        // Manuel kalem hücresi bağlantı içermez; boş puan "—".
        var manualCell = page.Find("tr[data-learner-id='3'] td[data-item-id='2']");
        Assert.Null(manualCell.QuerySelector("a"));
        Assert.StartsWith("—", manualCell.TextContent.Trim());
        Assert.NotNull(manualCell.QuerySelector("[data-flag=hidden]"));
    }

    [Fact]
    public async Task GRD_FR_03_next_page_uses_the_cursor_and_first_page_returns()
    {
        using var handler = Handler();
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(Gradebook));
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));
        Assert.DoesNotContain(page.FindAll("button"), x => x.TextContent == "First page");

        await page.Find("button.crs-primary").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.NotNull(page.Find("tr[data-learner-id='5']")));
        Assert.Single(page.FindAll("tbody tr"));
        Assert.Equal(GradebookPath + "?cursor=4", handler.Requests.Last().PathAndQuery);
        Assert.Empty(page.FindAll("button.crs-primary"));

        await page.Find(".crs-actions button").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));
        Assert.Equal(GradebookPath, handler.Requests.Last().PathAndQuery);
    }

    [Fact]
    public async Task GRD_FR_03_failed_next_page_keeps_the_current_page()
    {
        using var handler = Handler(request => request.PathAndQuery.Contains("cursor")
            ? Error(HttpStatusCode.InternalServerError, "internal_error")
            : Default(request));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(Gradebook));
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));

        await page.Find("button.crs-primary").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Contains("try again later", page.Find("[role=alert]").TextContent));
        Assert.Equal(2, page.FindAll("tbody tr").Count);

        // Yeniden deneme ilk sayfayı (görünen sayfayı) yeniler, başarısız imleci değil.
        await page.Find("[role=alert] button").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("[role=alert]")));
        Assert.Equal(GradebookPath, handler.Requests.Last().PathAndQuery);
    }

    [Theory]
    [InlineData(401, "not_authenticated")]
    [InlineData(503, "auth_not_ready")]
    public async Task GRD_NFR_01_lost_session_removes_the_grades_already_on_screen(int status, string code)
    {
        using var handler = Handler(request => request.PathAndQuery.Contains("cursor")
            ? Error((HttpStatusCode)status, code)
            : Default(request));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(Gradebook));
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));

        await page.Find("button.crs-primary").ClickAsync(new MouseEventArgs());

        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[role=alert]")));
        Assert.Empty(page.FindAll("table"));
    }

    [Fact]
    public async Task GRD_FR_03_empty_gradebook_states_are_explained()
    {
        using var noLearners = Handler(_ => Json(FirstPage with { Learners = [], NextCursor = null }));
        await using (var context = Context(noLearners))
        {
            var page = RenderPage(context, typeof(Gradebook));
            page.WaitForAssertion(() => Assert.Contains("No students are actively enrolled", page.Markup));
            Assert.Empty(page.FindAll("table"));
        }

        using var noItems = Handler(_ => Json(FirstPage with { Items = [], NextCursor = null }));
        await using (var context = Context(noItems))
        {
            var page = RenderPage(context, typeof(Gradebook));
            page.WaitForAssertion(() => Assert.Contains("no grade items yet", page.Markup));
            Assert.Empty(page.FindAll("table"));
        }
    }

    // ---- Menü hedefi ----

    [Fact]
    public async Task GRD_grades_landing_links_to_both_reports_for_the_entered_course()
    {
        using var handler = Handler();
        await using var context = Context(handler);
        var page = context.Render<Grades>();
        Assert.Empty(page.FindAll("a[href$='my-grades']"));

        page.Find("#grades-course").Input("7");
        Assert.Equal("courses/7/my-grades", page.Find("a[href$='my-grades']").GetAttribute("href"));
        Assert.Equal("courses/7/gradebook", page.Find("a[href$='gradebook']").GetAttribute("href"));
        Assert.Empty(handler.Requests);
    }

    // ---- Görev 11: ders listesi, ders adı ve yetki kuralları ----

    [Fact]
    public async Task GRD_FR_02_grades_page_lists_visible_courses_with_report_links()
    {
        using var handler = Handler();
        using var crs = Handler(request => request.PathAndQuery == CoursesPath
            ? Json(new List<CrsCourse> { Course, Course with { Id = 9, FullName = "Veri Yapıları", ShortName = "VY201" } })
            : Error(HttpStatusCode.NotFound, "not_found"));
        await using var context = Context(handler, crs);
        // Ders 9'da öğrenci (yalnız kendi notu), ders 7'de değerlendirici (not defteri).
        context.Services.AddSingleton(AuthTestSupport.Permissions((course, capability) =>
            course == 9 ? capability == "grade.view" : course == 7));
        var page = context.Render<Grades>();

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tr[data-course-id]").Count));
        var row = page.Find("tr[data-course-id='9']");
        Assert.Contains("Veri Yapıları", row.TextContent);
        Assert.Contains("VY201", row.TextContent);
        Assert.Equal("courses/9/my-grades", row.QuerySelector("a[href$='my-grades']")!.GetAttribute("href"));
        Assert.Null(row.QuerySelector("a[href$='gradebook']")); // öğrenciye not defteri bağlantısı verilmez
        Assert.Equal("Veri Yapıları: My grades", row.QuerySelector("a[href$='my-grades']")!.GetAttribute("aria-label"));
        var teacherRow = page.Find("tr[data-course-id='7']");
        Assert.NotNull(teacherRow.QuerySelector("a[href='courses/7/gradebook']"));
        // Liste yalnızca CRS'den okunur; sayfa GRD verisi istemez, ders kimliği alanı da durur.
        Assert.Equal(new GrdWebRequest("GET", CoursesPath, null), Assert.Single(crs.Requests));
        Assert.Empty(handler.Requests);
        Assert.NotNull(page.Find("#grades-course"));
    }

    [Theory]
    [InlineData(401, "not_authenticated", "need to log in")]
    [InlineData(503, "auth_not_ready", "AUTH")]
    [InlineData(500, "internal_error", "You can open a course by its ID")]
    public async Task GRD_FR_02_grades_page_explains_course_list_errors_and_keeps_the_id_field(int status, string code, string text)
    {
        using var handler = Handler();
        using var crs = Handler(_ => Error((HttpStatusCode)status, code));
        await using var context = Context(handler, crs);
        var page = context.Render<Grades>();

        page.WaitForAssertion(() => Assert.Contains(text, page.Find("[role=alert]").TextContent));
        Assert.Equal(code, page.Find("[role=alert]").GetAttribute("data-error-code"));
        Assert.DoesNotContain("private detail", page.Markup);
        Assert.Empty(page.FindAll("tr[data-course-id]"));
        page.Find("#grades-course").Input("7");
        Assert.Equal("courses/7/gradebook", page.Find("a[href$='gradebook']").GetAttribute("href"));
    }

    [Fact]
    public async Task GRD_FR_02_grades_page_with_no_courses_says_so()
    {
        using var handler = Handler();
        using var crs = Handler(_ => Json(new List<CrsCourse>()));
        await using var context = Context(handler, crs);
        var page = context.Render<Grades>();
        page.WaitForAssertion(() => Assert.Contains("There are no courses you can view", page.Markup));
        Assert.Empty(page.FindAll("table"));
    }

    [Fact]
    public async Task GRD_FR_02_my_grades_heading_uses_the_course_name()
    {
        using var handler = Handler();
        using var crs = Handler(request => request.PathAndQuery == CoursePath ? Json(Course) : Error(HttpStatusCode.NotFound, "not_found"));
        await using var context = Context(handler, crs);
        var page = RenderPage(context, typeof(MyGrades));

        page.WaitForAssertion(() => Assert.Equal("Yazılım Mühendisliği (YM101)", page.Find("[data-testid=course-label]").TextContent));
        Assert.Equal("My grades", page.Find("h1").TextContent);
        Assert.Equal("courses/7", page.Find("[data-testid=course-link]").GetAttribute("href"));
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));
    }

    [Fact]
    public async Task GRD_FR_02_my_grades_table_caption_names_the_course()
    {
        using var handler = Handler();
        using var crs = Handler(_ => Json(Course));
        await using var context = Context(handler, crs);
        var page = RenderPage(context, typeof(MyGrades));

        page.WaitForAssertion(() => Assert.Equal("Your grades in Yazılım Mühendisliği", page.Find("caption").TextContent));
        Assert.Single(crs.Requests);
    }

    [Fact]
    public async Task GRD_FR_03_gradebook_shows_names_and_falls_back_to_the_number()
    {
        var gradebook = FirstPage with { Learners = [FirstPage.Learners[0] with { DisplayName = "Ada Yilmaz" }, FirstPage.Learners[1]] };
        using var handler = Handler(request => request.PathAndQuery == GradebookPath ? Json(gradebook) : Default(request));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(Gradebook));

        page.WaitForAssertion(() => Assert.Equal("Ada Yilmaz", page.Find("tr[data-learner-id='3'] th").TextContent));
        Assert.Equal("Student #4", page.Find("tr[data-learner-id='4'] th").TextContent);
        Assert.StartsWith("Ada Yilmaz, ", page.Find("tr[data-learner-id='3'] a").GetAttribute("aria-label"));
        Assert.Equal("Students on this page: 2", page.Find("caption").TextContent);
    }

    [Fact]
    public async Task GRD_FR_01_editor_shows_the_student_name_and_keeps_it_after_saving()
    {
        using var handler = Handler(request => request.Method == "PUT"
            ? Json(new GrdGradeSaveResult(Assessment with { Score = 70m }, true, 0m, 100m))
            : Json(GradedView with { LearnerName = "Ada Yilmaz" }));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(GradeEditor));

        page.WaitForAssertion(() => Assert.Contains("Assignment #10 · Ada Yilmaz · Attempt 0", page.Markup));
        page.Find("#grade-score").Change("70");
        await page.Find("form").SubmitAsync(EventArgs.Empty);

        page.WaitForAssertion(() => Assert.Equal("70", page.Find("[data-testid=current-score]").TextContent));
        Assert.Contains("Ada Yilmaz", page.Markup);
        Assert.DoesNotContain("Student #", page.Markup);
    }

    [Fact]
    public async Task GRD_FR_01_editor_shows_the_grader_name_and_falls_back_to_the_number()
    {
        using var handler = Handler(request => request.Method == "PUT"
            ? Json(new GrdGradeSaveResult(Assessment with { Score = 70m, GraderId = 43 }, true, 0m, 100m, "Grace Hopper"))
            : Json(GradedView));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(GradeEditor));

        page.WaitForAssertion(() => Assert.Contains("Graded by #42", page.Markup));
        page.Find("#grade-score").Change("70");
        await page.Find("form").SubmitAsync(EventArgs.Empty);

        page.WaitForAssertion(() => Assert.Contains("Graded by Grace Hopper", page.Markup));
    }

    [Fact]
    public async Task GRD_FR_02_course_name_failure_falls_back_to_the_id_without_an_error()
    {
        using var handler = Handler();
        using var crs = Handler(_ => Error(HttpStatusCode.Forbidden, "forbidden"));
        await using var context = Context(handler, crs);
        var page = RenderPage(context, typeof(MyGrades));

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));
        page.WaitForAssertion(() => Assert.Single(crs.Requests));
        Assert.Equal("Course #7", page.Find("[data-testid=course-label]").TextContent);
        Assert.Equal("Your grades in this course", page.Find("caption").TextContent);
        Assert.Empty(page.FindAll("[data-testid=course-link]"));
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    [Fact]
    public async Task GRD_NFR_01_student_report_sends_no_learner_id_and_never_opens_the_gradebook()
    {
        using var handler = Handler();
        using var crs = Handler(request => request.PathAndQuery == CoursePath ? Json(Course) : Error(HttpStatusCode.NotFound, "not_found"));
        await using var context = Context(handler, crs);
        var page = RenderPage(context, typeof(MyGrades));

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));
        page.WaitForAssertion(() => Assert.Contains("YM101", page.Markup));
        // Öğrenci kimliği istekte yok (sorgu da gövde de boş); başka bir öğrencinin raporu seçilemez.
        Assert.Equal(new GrdWebRequest("GET", MyGradesPath, null), Assert.Single(handler.Requests));
        Assert.All(crs.Requests, x => Assert.Equal(new GrdWebRequest("GET", CoursePath, null), x));
        // Kişisel raporda düzenleme bağlantısı ve öğrenci sütunu yoktur.
        Assert.Empty(page.FindAll("a[href*='/grade']"));
        Assert.DoesNotContain("Student #", page.Markup);
    }

    [Fact]
    public async Task GRD_FR_03_student_opening_the_gradebook_sees_forbidden_and_no_grades()
    {
        using var handler = Handler(request => request.PathAndQuery.StartsWith(GradebookPath)
            ? Error(HttpStatusCode.Forbidden, "forbidden")
            : Default(request));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(Gradebook));

        page.WaitForAssertion(() => Assert.Contains("do not have permission", page.Find("[role=alert]").TextContent));
        Assert.Empty(page.FindAll("table"));
        Assert.Empty(page.FindAll("a[href^='assignments/']"));
        Assert.Empty(page.FindAll("button.crs-primary"));
        Assert.Equal(new GrdWebRequest("GET", GradebookPath, null), Assert.Single(handler.Requests));
    }

    [Fact]
    public async Task GRD_FR_01_user_without_grading_permission_sees_no_form_and_sends_no_write()
    {
        using var handler = Handler(_ => Error(HttpStatusCode.Forbidden, "forbidden"));
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(GradeEditor));

        page.WaitForAssertion(() => Assert.Contains("do not have permission", page.Find("[role=alert]").TextContent));
        Assert.Empty(page.FindAll("form"));
        Assert.Empty(page.FindAll("[data-testid=current-score]"));
        Assert.DoesNotContain(handler.Requests, x => x.Method == "PUT");
    }

    [Fact]
    public async Task GRD_FR_03_course_name_is_fetched_once_while_paging_the_gradebook()
    {
        using var handler = Handler();
        using var crs = Handler(request => request.PathAndQuery == CoursePath ? Json(Course) : Error(HttpStatusCode.NotFound, "not_found"));
        await using var context = Context(handler, crs);
        var page = RenderPage(context, typeof(Gradebook));
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));
        page.WaitForAssertion(() => Assert.Contains("YM101", page.Find("[data-testid=course-label]").TextContent));

        await page.Find("button.crs-primary").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.NotNull(page.Find("tr[data-learner-id='5']")));
        Assert.Equal("Gradebook", page.Find("h1").TextContent);
        Assert.Single(crs.Requests);
    }

    [Fact]
    public async Task GRD_FR_01_editor_links_back_to_the_gradebook_when_the_course_is_known()
    {
        using var handler = Handler();
        await using var context = Context(handler);
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("assignments/10/learners/3/grade?courseId=7");
        var page = RenderPage(context, typeof(GradeEditor));

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=back-to-gradebook]")));
        Assert.Equal("courses/7/gradebook", page.Find("[data-testid=back-to-gradebook]").GetAttribute("href"));
        Assert.Equal("courses/7/gradebook", page.Find(".crs-breadcrumb a[href$='gradebook']").GetAttribute("href"));
        // Ders kimliği yalnızca gezinme içindir; GRD isteği değişmez.
        Assert.Equal(GradePath, Assert.Single(handler.Requests).PathAndQuery);
    }

    [Fact]
    public async Task GRD_FR_01_editor_without_course_has_no_gradebook_link()
    {
        using var handler = Handler();
        await using var context = Context(handler);
        var page = RenderPage(context, typeof(GradeEditor));
        page.WaitForAssertion(() => Assert.NotNull(page.Find("form")));
        Assert.Empty(page.FindAll("a[href$='gradebook']"));
    }
}
