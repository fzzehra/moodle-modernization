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
        { throw new AdvApiException(0, "connection_failed", "Sunucuya ulaşılamadı. Bağlantınızı kontrol edip yeniden deneyin."); }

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
            "Danışman onayları şu anda kullanılamıyor. Kimlik ve yetkilendirme sistemi (AUTH) henüz hazır değil.",
        (HttpStatusCode.Unauthorized, _) => "Talepleri görmek için oturum açmanız gerekiyor. Oturum açıp yeniden deneyin.",
        (HttpStatusCode.Forbidden, _) => "Bu talep için karar yetkiniz yok. Yalnızca öğrencinin danışmanı karar verebilir.",
        (HttpStatusCode.NotFound, _) => "Talep ya da ders bulunamadı. Listeyi yenileyin.",
        (HttpStatusCode.Conflict, "version_conflict") => "Bu talep siz incelerken değişti. Listeyi yenileyip yeniden deneyin.",
        (HttpStatusCode.Conflict, "adv_request_not_pending") => "Talep artık beklemede değil. Listeyi yenileyin.",
        (HttpStatusCode.Conflict, "adv_course_full") => "Dersin kontenjanı dolu. Talep beklemede kaldı.",
        (HttpStatusCode.Conflict, "adv_prerequisite_no_longer_met") => "Öğrenci zorunlu ön şartı artık sağlamıyor. Talep beklemede kaldı.",
        (HttpStatusCode.Conflict, "adv_enrolment_conflict") =>
            "Öğrencinin bu derste askıda, süresi dolmuş, henüz başlamamış ya da başka rolde bir kaydı var. Talep beklemede kaldı.",
        (HttpStatusCode.Conflict, "adv_already_enrolled") => "Öğrenci bu derse zaten kayıtlı; talep reddedilemez.",
        (HttpStatusCode.Conflict, _) => "İşlem mevcut kayıtlarla çakışıyor. Talep beklemede kaldı; listeyi yenileyin.",
        (HttpStatusCode.UnprocessableEntity, "adv_reason_required") => "Ret için gerekçe yazmanız gerekiyor.",
        (HttpStatusCode.UnprocessableEntity, "adv_reason_too_long") => "Gerekçe en fazla 1000 karakter olabilir.",
        (HttpStatusCode.UnprocessableEntity, _) when !string.IsNullOrWhiteSpace(message) => message,
        (HttpStatusCode.UnprocessableEntity or HttpStatusCode.BadRequest, _) => "İstek geçersiz. Sayfayı yenileyip yeniden deneyin.",
        _ => "İşlem tamamlanamadı. Lütfen daha sonra yeniden deneyin."
    };

    private static AdvApiException InvalidResponse() =>
        new(0, "invalid_response", "Sunucudan beklenen yanıt alınamadı. Lütfen yeniden deneyin.");

    public void Dispose() => http.Dispose();
}
