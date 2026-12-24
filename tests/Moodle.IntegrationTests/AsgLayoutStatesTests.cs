using System.Net;
using System.Net.Http.Json;
using Moodle.Application.Assignments;
using Moodle.Domain.Assignments;

namespace Moodle.IntegrationTests;

public sealed class AsgLayoutListTests(AsgFixture fixture) : IClassFixture<AsgFixture>
{
    [Fact]
    public async Task Empty_error_and_populated_course_pages_keep_feedback_and_encode_titles()
    {
        using var teacher = fixture.Client(2);
        var empty = WebUtility.HtmlDecode(await teacher.GetStringAsync("/courses/1/assignments"));
        Assert.Contains("This course has no assignments.", empty);
        Assert.DoesNotContain("role=\"alert\"", empty);
        var missing = await teacher.GetStringAsync("/courses/99/assignments");
        Assert.Contains("role=\"alert\"", missing);
        Assert.DoesNotContain("StackTrace", missing);

        var created = await teacher.PostAsJsonAsync("/api/v1/courses/1/assignments",
            new CreateAssignment(1, "<b>Sentetik başlık</b>", "Açıklama", null, null, null, true, ["text"]));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var assignment = (await created.Content.ReadFromJsonAsync<Assignment>())!;
        using var learner = fixture.Client();
        var list = await learner.GetStringAsync("/courses/1/assignments");
        Assert.Contains("&lt;b&gt;", list);
        Assert.DoesNotContain("<b>Sentetik", list);
        Assert.Contains($"/assignments/{assignment.Id}", list);
        Assert.DoesNotContain("This course has no assignments.", WebUtility.HtmlDecode(list));

        var teacherView = await teacher.GetStringAsync($"/assignments/{assignment.Id}");
        var learnerView = await learner.GetStringAsync($"/assignments/{assignment.Id}");
        Assert.Contains($"/assignments/{assignment.Id}/submissions\"", teacherView);
        Assert.DoesNotContain($"/assignments/{assignment.Id}/submit\"", teacherView);
        Assert.Contains($"/assignments/{assignment.Id}/submit\"", learnerView);
        Assert.DoesNotContain($"/assignments/{assignment.Id}/submissions\"", learnerView);

        // Görünüm: stil dosyası sayfaya bağlanır, sunulur; ayrıntı satırları ve liste işaretlemesi korunur.
        Assert.Contains("_content/Moodle.Web/asg.css", list);
        Assert.Contains("asg-rows", teacherView);
        Assert.Equal(HttpStatusCode.OK, (await learner.GetAsync("/_content/Moodle.Web/asg.css")).StatusCode);
    }
}

public sealed class AsgLayoutFileTests(V2Fixture fixture) : IClassFixture<V2Fixture>
{
    [Fact]
    public async Task Mixed_submission_shows_saved_file_to_owner_and_teacher_then_becomes_read_only()
    {
        var assignment = await fixture.ExistingAssignment();
        using var learner = await fixture.Login();
        var draftResponse = await learner.PostAsync("/api/v1/file-drafts/", null);
        Assert.Equal(HttpStatusCode.Created, draftResponse.StatusCode);
        var draft = await draftResponse.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        var draftId = draft.GetProperty("draftId").GetInt64();
        using var upload = await FileUploadV2Tests.Upload(learner, draftId, "ui-proof.txt", "synthetic UI file"u8.ToArray());
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var mine = $"/api/v1/assignments/{assignment.Id}/my-submission";
        var saved = await learner.PutAsJsonAsync(mine, new SaveSubmission("Sentetik metin", 0, draftId));
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        var submission = (await saved.Content.ReadFromJsonAsync<Submission>())!;
        var path = $"/assignments/{assignment.Id}/submit";
        var editable = WebUtility.HtmlDecode(await learner.GetStringAsync(path));
        Assert.DoesNotContain("role=\"alert\"", editable);
        Assert.Contains("Submission files", editable);
        Assert.Contains("Saved files", editable);
        Assert.Contains("ui-proof.txt", editable);
        Assert.Contains("saveSubmission", editable);

        using var teacher = await fixture.Login("v2-teacher");
        var detail = await teacher.GetStringAsync($"/assignments/{assignment.Id}/submissions/{submission.Id}");
        Assert.Contains("ui-proof.txt", detail);
        Assert.Contains("Sentetik metin", WebUtility.HtmlDecode(detail));
        var confirmed = await learner.PostAsJsonAsync(mine + "/submit", new SubmitSubmission(submission.Version));
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        var readOnly = WebUtility.HtmlDecode(await learner.GetStringAsync(path));
        Assert.Contains("The submission can no longer be edited", readOnly);
        Assert.Contains("ui-proof.txt", readOnly);
        Assert.DoesNotContain("saveSubmission", readOnly);
    }
}
