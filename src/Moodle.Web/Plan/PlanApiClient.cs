using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;

namespace Moodle.Web.Plan;

public sealed class PlanApiException(HttpStatusCode status, string code, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
    public string Code { get; } = code;
}

/// <summary>PLAN'ın HTTP uçlarını çağırır (GrdApiClient deseni). Hata gövdeleri anlaşılır Türkçe mesaja çevrilir.</summary>
public sealed class PlanApiClient(HttpClient http) : IDisposable
{
    /// <summary>Kendi planım: öğrenci kimliği gönderilmez, sunucu oturumdan alır (PLAN-NFR-01).</summary>
    public Task<PlanResult> MyPlanAsync(CancellationToken ct = default) =>
        SendAsync<PlanResult>("students/me/plan", ct);

    /// <summary>Reddedilen ders için oturum sahibinin alternatifleri (ADV-FR-07).</summary>
    public Task<List<PlannedCourse>> MyAlternativesAsync(int rejectedCourseId, CancellationToken ct = default) =>
        SendAsync<List<PlannedCourse>>($"students/me/plan/alternatives/{rejectedCourseId}", ct);

    /// <summary>Danışman/yönetici salt okunur görünüm (PLAN-FR-05).</summary>
    public Task<PlanResult> PlanForAsync(int studentId, CancellationToken ct = default) =>
        SendAsync<PlanResult>($"students/{studentId}/plan", ct);

    private async Task<T> SendAsync<T>(string path, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/v1/" + path);
        HttpResponseMessage response;
        try { response = await http.SendAsync(request, ct); }
        catch (Exception ex) when (ex is HttpRequestException or JSException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        { throw new PlanApiException(0, "connection_failed", "Could not reach the server. Check your connection and try again."); }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw await ToExceptionAsync(response, ct);
            try
            {
                return await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct) ?? throw InvalidResponse();
            }
            catch (JsonException) { throw InvalidResponse(); }
        }
    }

    private static async Task<PlanApiException> ToExceptionAsync(HttpResponseMessage response, CancellationToken ct)
    {
        string? code = null;
        try
        {
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String)
                code = c.GetString();
        }
        catch (JsonException) { }

        return new PlanApiException(response.StatusCode, code ?? "request_failed", Friendly(response.StatusCode, code));
    }

    internal static string Friendly(HttpStatusCode status, string? code) => (status, code) switch
    {
        (HttpStatusCode.ServiceUnavailable, "auth_not_ready") =>
            "The plan is currently unavailable. The authentication and authorization system (AUTH) is not ready yet.",
        (HttpStatusCode.Unauthorized, _) =>
            "You need to log in to view the plan. Log in and try again.",
        (HttpStatusCode.Forbidden, _) =>
            "You do not have permission to view this student's plan.",
        (HttpStatusCode.NotFound, _) =>
            "The requested student or course was not found.",
        _ => "The action could not be completed. Please try again later."
    };

    private static PlanApiException InvalidResponse() =>
        new(0, "invalid_response", "The server did not return the expected response. Please try again.");

    public void Dispose() => http.Dispose();
}
