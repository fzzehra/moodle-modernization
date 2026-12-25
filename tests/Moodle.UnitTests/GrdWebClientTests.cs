using Microsoft.JSInterop;
using System.Net;
using System.Text;
using System.Text.Json;
using Moodle.Web.Grd;
using static Moodle.UnitTests.GrdWebTestSupport;

namespace Moodle.UnitTests;

/// <summary>GrdApiClient: doğru uçlar, gövde sözleşmesi ve kullanıcıya gösterilen hata mesajları.</summary>
public sealed class GrdWebClientTests
{
    [Fact]
    public async Task GRD_FR_01_grade_is_read_from_the_attempt_endpoint()
    {
        using var handler = Handler(_ => Json(GradedView));
        using var client = Client(handler);
        var view = await client.GradeAsync(10, 3, 2);
        Assert.Equal(85m, view.Assessment!.Score);
        Assert.Equal(new GrdWebRequest("GET", "/api/v1/assignments/10/learners/3/attempts/2/grade", null), Assert.Single(handler.Requests));
    }

    [Fact]
    public async Task GRD_FR_01_grade_is_saved_with_score_feedback_and_version_only()
    {
        using var handler = Handler(_ => Json(new GrdGradeSaveResult(Assessment, true, 0m, 100m)));
        using var client = Client(handler);
        var result = await client.SaveGradeAsync(10, 3, 0, new GradeWriteRequest(90.5m, "Güzel", 1));
        Assert.True(result.GradebookUpdated);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("PUT", request.Method);
        Assert.Equal(GradePath, request.PathAndQuery);
        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal(["score", "feedback", "version"], body.RootElement.EnumerateObject().Select(x => x.Name));
        Assert.Equal(90.5m, body.RootElement.GetProperty("score").GetDecimal());
        Assert.Equal("Güzel", body.RootElement.GetProperty("feedback").GetString());
        Assert.Equal(1, body.RootElement.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task GRD_NFR_01_my_grades_never_sends_a_learner_or_query()
    {
        using var handler = Handler();
        using var client = Client(handler);
        Assert.Equal(2, (await client.MyGradesAsync(7)).Items.Count);
        Assert.Equal(new GrdWebRequest("GET", MyGradesPath, null), Assert.Single(handler.Requests));
    }

    [Theory]
    [InlineData(null, null, GradebookPath)]
    [InlineData("4", null, GradebookPath + "?cursor=4")]
    [InlineData("4", 25, GradebookPath + "?cursor=4&limit=25")]
    [InlineData(null, 25, GradebookPath + "?limit=25")]
    public async Task GRD_FR_03_gradebook_passes_cursor_and_limit(string? cursor, int? limit, string expected)
    {
        using var handler = Handler(_ => Json(FirstPage));
        using var client = Client(handler);
        var book = await client.GradebookAsync(7, cursor, limit);
        Assert.Equal("4", book.NextCursor);
        Assert.Equal(expected, Assert.Single(handler.Requests).PathAndQuery);
    }

    [Theory]
    [InlineData(401, "not_authenticated", "need to log in")]
    [InlineData(403, "forbidden", "do not have permission")]
    [InlineData(404, "not_found", "not found")]
    [InlineData(409, "grade_locked", "This grade is protected in the gradebook")]
    [InlineData(409, "grade_overridden", "This grade is protected in the gradebook")]
    [InlineData(409, "version_conflict", "Someone else changed")]
    [InlineData(409, "conflict", "conflicts with existing records")]
    [InlineData(400, "learner_selection_not_allowed", "Invalid request")]
    [InlineData(503, "auth_not_ready", "AUTH")]
    [InlineData(500, "internal_error", "try again later")]
    public async Task GRD_errors_are_translated_without_showing_internal_messages(int status, string code, string expected)
    {
        using var handler = Handler(_ => Error((HttpStatusCode)status, code));
        using var client = Client(handler);
        var error = await Assert.ThrowsAsync<GrdApiException>(() => client.MyGradesAsync(7));
        Assert.Equal((HttpStatusCode)status, error.Status);
        Assert.Equal(code, error.Code);
        Assert.Contains(expected, error.Message);
        Assert.DoesNotContain("private", error.Message);
        Assert.Equal(code is "grade_locked" or "grade_overridden", error.IsProtectedGrade);
    }

    [Fact]
    public async Task GRD_BR_02_validation_message_from_the_server_is_shown_to_the_form()
    {
        using var handler = Handler(_ => Error(HttpStatusCode.UnprocessableEntity, "validation_failed", "Puan 0 ile 100 arasında olmalıdır."));
        using var client = Client(handler);
        var error = await Assert.ThrowsAsync<GrdApiException>(() => client.SaveGradeAsync(10, 3, 0, new(101m, null, 0)));
        Assert.Equal("Puan 0 ile 100 arasında olmalıdır.", error.Message);
    }

    [Fact]
    public async Task GRD_BR_02_validation_without_message_gets_a_generic_text()
    {
        using var handler = Handler(_ => new(HttpStatusCode.UnprocessableEntity) { Content = new StringContent("{}", Encoding.UTF8, "application/json") });
        using var client = Client(handler);
        var error = await Assert.ThrowsAsync<GrdApiException>(() => client.SaveGradeAsync(10, 3, 0, new(101m, null, 0)));
        Assert.Contains("invalid", error.Message);
        Assert.Equal("request_failed", error.Code);
    }

    [Theory]
    [InlineData("<html>private failure</html>")]
    [InlineData("[]")]
    [InlineData("null")]
    public async Task Nonstandard_error_bodies_do_not_crash_the_UI(string body)
    {
        using var handler = Handler(_ => new(HttpStatusCode.BadGateway) { Content = new StringContent(body, Encoding.UTF8) });
        using var client = Client(handler);
        var error = await Assert.ThrowsAsync<GrdApiException>(() => client.GradebookAsync(7));
        Assert.Equal(HttpStatusCode.BadGateway, error.Status);
        Assert.DoesNotContain("private", error.Message);
    }

    [Fact]
    public async Task Invalid_success_body_is_reported_as_invalid_response()
    {
        using var handler = Handler(_ => new(HttpStatusCode.OK) { Content = new StringContent("not json", Encoding.UTF8) });
        using var client = Client(handler);
        Assert.Equal("invalid_response", (await Assert.ThrowsAsync<GrdApiException>(() => client.MyGradesAsync(7))).Code);
    }

    [Fact]
    public async Task Network_failures_produce_a_retryable_message()
    {
        using var handler = new GrdWebHandler((_, _) => throw new HttpRequestException("private socket detail"));
        using var client = Client(handler);
        var error = await Assert.ThrowsAsync<GrdApiException>(() => client.GradeAsync(10, 3, 0));
        Assert.Equal("connection_failed", error.Code);
        Assert.DoesNotContain("private", error.Message);
    }

    [Theory]
    [InlineData(null, "—")]
    [InlineData(0d, "0")]
    [InlineData(85d, "85")]
    [InlineData(85.5, "85.5")]
    [InlineData(12.34567, "12.34567")]
    public void GRD_FR_02_scores_are_shown_with_dash_for_empty_and_Turkish_decimals(double? score, string expected) =>
        Assert.Equal(expected, GrdDisplay.Score((decimal?)score));

    [Fact]
    public async Task GRD_FR_02_handler_reads_a_large_response_from_the_browser_stream()
    {
        var feedback = new string('ğ', 40_000);
        var json = JsonSerializer.Serialize(
            new GrdMyGrades(7, [new(1, "Essay", 0m, 100m, null, feedback)]), JsonSerializerOptions.Web);
        var stream = new StreamReference(Encoding.UTF8.GetBytes(json));
        await using var handler = new GrdBrowserHttpHandler(
            new Runtime(new Module(new GrdBrowserHttpHandler.BrowserResponse(200, null, stream))));
        using var http = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("http://localhost/") };

        var grades = await new GrdApiClient(http).MyGradesAsync(7, CancellationToken.None);

        Assert.Equal(feedback, Assert.Single(grades.Items).Feedback);
        Assert.True(stream.Disposed);
    }

    [Fact]
    public async Task GRD_FR_01_handler_sends_path_method_and_body_to_the_browser()
    {
        var saved = JsonSerializer.Serialize(new GrdGradeSaveResult(Assessment, true, 0m, 100m), JsonSerializerOptions.Web);
        var module = new Module(new GrdBrowserHttpHandler.BrowserResponse(200, saved));
        var runtime = new Runtime(module);
        await using var handler = new GrdBrowserHttpHandler(runtime);
        using var http = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("http://localhost/") };

        await new GrdApiClient(http).SaveGradeAsync(10, 3, 0, new GradeWriteRequest(90.5m, "Good", 1));

        Assert.Equal(("import", "./_content/Moodle.Web/grd-api.js"), (runtime.Identifier, runtime.Args![0]));
        Assert.Equal("send", module.Identifier);
        Assert.Equal(GradePath, module.Args![0]);
        Assert.Equal("PUT", module.Args[1]);
        using var body = JsonDocument.Parse(Assert.IsType<string>(module.Args[2]));
        Assert.Equal(90.5m, body.RootElement.GetProperty("score").GetDecimal());
        Assert.Equal(1, body.RootElement.GetProperty("version").GetInt32());

        // Gövdesiz okuma isteğinde tarayıcıya gövde gitmez.
        using var response = await http.GetAsync(GradePath);
        Assert.Equal("GET", module.Args[1]);
        Assert.Null(module.Args[2]);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData(" \n\t ")]
    public void GRD_FR_01_whitespace_only_feedback_is_sent_as_null(string feedback) =>
        Assert.Null(new GradeEditModel { Score = 1m, Feedback = feedback }.ToRequest(1).Feedback);

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(TimeoutException))]
    [InlineData(typeof(ArgumentOutOfRangeException))]
    public async Task GRD_FR_02_unreadable_large_response_is_reported_as_connection_failure(Type failure)
    {
        var stream = new StreamReference([], (Exception)Activator.CreateInstance(failure)!);
        await using var handler = new GrdBrowserHttpHandler(
            new Runtime(new Module(new GrdBrowserHttpHandler.BrowserResponse(200, null, stream))));
        using var http = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("http://localhost/") };

        var error = await Assert.ThrowsAsync<GrdApiException>(() => new GrdApiClient(http).MyGradesAsync(7));

        Assert.Equal("connection_failed", error.Code);
        Assert.True(stream.Disposed);
    }

    private sealed class Runtime(Module module) : IJSRuntime
    {
        public string? Identifier { get; private set; }
        public object?[]? Args { get; private set; }
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args)
        {
            (Identifier, Args) = (identifier, args);
            return new((T)(object)module);
        }
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken ct, object?[]? args) => InvokeAsync<T>(identifier, args);
    }

    private sealed class Module(object response) : IJSObjectReference
    {
        public string? Identifier { get; private set; }
        public object?[]? Args { get; private set; }
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args)
        {
            (Identifier, Args) = (identifier, args);
            return new((T)response);
        }
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken ct, object?[]? args) => InvokeAsync<T>(identifier, args);
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class StreamReference(byte[] data, Exception? failure = null) : IJSStreamReference
    {
        public bool Disposed { get; private set; }
        public long Length => data.Length;
        public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken ct = default) =>
            failure is null ? new(new MemoryStream(data)) : ValueTask.FromException<Stream>(failure);
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => throw new NotSupportedException();
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken ct, object?[]? args) => throw new NotSupportedException();
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
    }
}
