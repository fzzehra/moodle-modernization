using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;

namespace Moodle.Web.Adv;

public sealed class AdvApiException(HttpStatusCode status, string code, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
    public string Code { get; } = code;
}

/// <summary>ADV 2 danışman uçlarını çağırır (GrdApiClient deseni). Hata gövdeleri anlaşılır Türkçe mesaja çevrilir.</summary>
public sealed partial class AdvApiClient(HttpClient http) : IDisposable
{
    /// <summary>Oturumdaki danışmanın bekleyen talepleri (ADV-FR-04). Danışman kimliği gönderilmez.</summary>
    public Task<List<AdvPendingRequest>> PendingAsync(CancellationToken ct = default) =>
        SendAsync<List<AdvPendingRequest>>(HttpMethod.Get, "enrollment-requests?status=pending", null, ct);

    public Task<AdvDecidedRequest> DecideAsync(int requestId, AdvDecisionRequest request, CancellationToken ct = default) =>
        SendAsync<AdvDecidedRequest>(HttpMethod.Post, $"enrollment-requests/{requestId}/decision", request, ct);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, "api/v1/" + path);
        if (body is not null) request.Content = JsonContent.Create(body, body.GetType());
        HttpResponseMessage response;
        try { response = await http.SendAsync(request, ct); }
        catch (Exception ex) when (ex is HttpRequestException or JSException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        { throw new AdvApiException(0, "connection_failed", "Could not reach the server. Check your connection and try again."); }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw await ToExceptionAsync(response, path.StartsWith("courses/", StringComparison.Ordinal), ct);
            if (response.StatusCode == HttpStatusCode.NoContent && method == HttpMethod.Delete)
                return default!;
            try
            {
                return await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct) ?? throw InvalidResponse();
            }
            catch (JsonException) { throw InvalidResponse(); }
        }
    }

    private static async Task<AdvApiException> ToExceptionAsync(HttpResponseMessage response, bool management, CancellationToken ct)
    {
        string? code = null;
        string? message = null;
        try
        {
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
            {
                if (error.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String) code = c.GetString();
                if (error.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String) message = m.GetString();
            }
        }
        catch (JsonException) { }

        return new AdvApiException(response.StatusCode, code ?? "request_failed", management ? ManagementMessage(response.StatusCode, code, message) : Friendly(response.StatusCode, code, message));
    }

    /// <summary>
    /// Kullanıcıya gösterilen mesaj. ADV'nin iş kuralı kodları (409/422) arayüzün kendi metniyle anlatılır;
    /// 409'larda talebin beklemede kaldığı söylenir (sözleşme §5.6). İç ayrıntı sızmaz.
    /// </summary>
    public static string Friendly(HttpStatusCode status, string? code, string? message) => (status, code) switch
    {
        (HttpStatusCode.ServiceUnavailable, "auth_not_ready") =>
            "Advisor approvals are currently unavailable. The authentication and authorization system (AUTH) is not ready yet.",
        (HttpStatusCode.Unauthorized, _) => "You need to log in to view requests. Log in and try again.",
        (HttpStatusCode.Forbidden, _) => "You cannot decide on this request. Only the student's advisor can decide.",
        (HttpStatusCode.NotFound, _) => "The request or course was not found. Refresh the list.",
        (HttpStatusCode.Conflict, "version_conflict") => "This request changed while you were reviewing it. Refresh the list and try again.",
        (HttpStatusCode.Conflict, "adv_request_not_pending") => "The request is no longer pending. Refresh the list.",
        (HttpStatusCode.Conflict, "adv_course_full") => "The course is full. The request remains pending.",
        (HttpStatusCode.Conflict, "adv_prerequisite_no_longer_met") => "The student no longer meets a required prerequisite. The request remains pending.",
        (HttpStatusCode.Conflict, "adv_enrolment_conflict") =>
            "The student has a suspended, expired, not yet started or different-role enrolment in this course. The request remains pending.",
        (HttpStatusCode.Conflict, "adv_already_enrolled") => "The student is already enrolled in this course; the request cannot be rejected.",
        (HttpStatusCode.Conflict, _) => "The action conflicts with existing records. The request remains pending; refresh the list.",
        (HttpStatusCode.UnprocessableEntity, "adv_reason_required") => "You need to give a reason to reject.",
        (HttpStatusCode.UnprocessableEntity, "adv_reason_too_long") => "The reason can be at most 1000 characters.",
        (HttpStatusCode.UnprocessableEntity, _) when !string.IsNullOrWhiteSpace(message) => message,
        (HttpStatusCode.UnprocessableEntity or HttpStatusCode.BadRequest, _) => "Invalid request. Refresh the page and try again.",
        _ => "The action could not be completed. Please try again later."
    };

    private static AdvApiException InvalidResponse() =>
        new(0, "invalid_response", "The server did not return the expected response. Please try again.");

    public void Dispose() => http.Dispose();
}
