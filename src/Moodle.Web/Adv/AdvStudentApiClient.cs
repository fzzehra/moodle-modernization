using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;
using Moodle.Web.Crs;

namespace Moodle.Web.Adv;

/// <summary>
/// YZ destekli (Claude Code). ADV 1 (Sinem) öğrenci uçlarını çağırır (AdvApiClient ve GrdApiClient deseni). Öğrenci kimliği
/// hiçbir istekte gönderilmez; sunucu oturumdan alır. Hiçbir istek gövde ya da sorgu parametresi taşımaz (sunucu bunları
/// <c>student_selection_not_allowed</c> ile reddeder). Hata gövdeleri öğrenciye yönelik Türkçe mesaja çevrilir.
/// </summary>
public sealed class AdvStudentApiClient(HttpClient http) : IDisposable
{
    public async Task<AdvEligibility> EligibilityAsync(int courseId, CancellationToken ct = default) =>
        (await SendAsync<AdvEligibility>(HttpMethod.Get, $"courses/{courseId}/enrollment-eligibility", ct)).Body;

    /// <summary>Talep oluşturur. <c>201</c> yeni talep, <c>200</c> var olan kendi yarım kalmış talebinin tamamlanmasıdır.</summary>
    public async Task<AdvSubmitResult> SubmitAsync(int courseId, CancellationToken ct = default)
    {
        var (status, body) = await SendAsync<AdvSubmitResult>(HttpMethod.Post, $"courses/{courseId}/enrollment-requests", ct);
        return body with { Created = status == HttpStatusCode.Created };
    }

    public async Task<List<AdvStudentRequest>> MineAsync(CancellationToken ct = default) =>
        (await SendAsync<List<AdvStudentRequest>>(HttpMethod.Get, "enrollment-requests/mine", ct)).Body;

    public async Task<AdvStudentRequest> RequestAsync(int requestId, CancellationToken ct = default) =>
        (await SendAsync<AdvStudentRequest>(HttpMethod.Get, $"enrollment-requests/{requestId}", ct)).Body;

    private async Task<(HttpStatusCode Status, T Body)> SendAsync<T>(HttpMethod method, string path, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, "api/v1/" + path);
        HttpResponseMessage response;
        try { response = await http.SendAsync(request, ct); }
        catch (Exception ex) when (ex is HttpRequestException or JSException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        { throw new AdvApiException(0, "connection_failed", "Sunucuya ulaşılamadı. Bağlantınızı kontrol edip yeniden deneyin."); }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw await ToExceptionAsync(response, ct);
            try
            {
                return (response.StatusCode, await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct) ?? throw InvalidResponse());
            }
            catch (JsonException) { throw InvalidResponse(); }
        }
    }

    private static async Task<AdvApiException> ToExceptionAsync(HttpResponseMessage response, CancellationToken ct)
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

        return new AdvApiException(response.StatusCode, code ?? "request_failed", Friendly(response.StatusCode, code, message));
    }

    /// <summary>
    /// Öğrenciye gösterilen mesaj. Sunucu mesajı yalnızca <c>adv_prerequisite_not_met</c> (422) için gösterilir; o mesaj
    /// sağlanmayan dersleri adıyla sayması için öğrenciye yazılmıştır (sözleşme §5.4). Diğer durumlarda iç ayrıntı sızmaz.
    /// </summary>
    public static string Friendly(HttpStatusCode status, string? code, string? message) => (status, code) switch
    {
        (HttpStatusCode.ServiceUnavailable, "auth_not_ready") =>
            "Kayıt talepleri şu anda kullanılamıyor. Kimlik ve yetkilendirme sistemi (AUTH) henüz hazır değil.",
        (HttpStatusCode.Unauthorized, _) => "Kayıt talepleri için oturum açmanız gerekiyor. Oturum açıp yeniden deneyin.",
        (HttpStatusCode.Forbidden, _) =>
            "Bu derse kayıt talebi oluşturamazsınız. Derste zaten bir rolünüz varsa ya da site yöneticisiyseniz talep oluşturulamaz.",
        (HttpStatusCode.NotFound, _) => "Ders ya da talep bulunamadı. Bağlantıyı kontrol edin ya da taleplerinizi yeniden açın.",
        (HttpStatusCode.Conflict, "adv_already_enrolled") => "Bu derse zaten kayıtlısınız; yeni talep oluşturulmadı.",
        (HttpStatusCode.Conflict, "adv_request_pending") =>
            "Bu ders için bekleyen bir talebiniz var. Durumunu \"Kayıt taleplerim\" sayfasından izleyebilirsiniz.",
        (HttpStatusCode.Conflict, "adv_course_full") => "Dersin kontenjanı dolu; talep oluşturulmadı.",
        (HttpStatusCode.Conflict, "adv_enrolment_conflict") =>
            "Bu derste askıda, süresi dolmuş, henüz başlamamış ya da başka rolde bir kaydınız var; talep oluşturulamaz. Ders yöneticinize başvurun.",
        (HttpStatusCode.Conflict, "adv_course_deleted") => "Ders silinmiş ya da silinmekte; talebiniz işlenemedi.",
        (HttpStatusCode.Conflict, _) => "İşlem mevcut kayıtlarla çakışıyor. Sayfayı yenileyip yeniden deneyin.",
        (HttpStatusCode.UnprocessableEntity, "adv_prerequisite_not_met") when !string.IsNullOrWhiteSpace(message) => message,
        (HttpStatusCode.UnprocessableEntity, "adv_prerequisite_not_met") => "Dersin zorunlu ön şartlarını henüz sağlamıyorsunuz.",
        (HttpStatusCode.UnprocessableEntity or HttpStatusCode.BadRequest, _) => "İstek geçersiz. Sayfayı yenileyip yeniden deneyin.",
        _ => "İşlem tamamlanamadı. Lütfen daha sonra yeniden deneyin."
    };

    private static AdvApiException InvalidResponse() =>
        new(0, "invalid_response", "Sunucudan beklenen yanıt alınamadı. Lütfen yeniden deneyin.");

    public void Dispose() => http.Dispose();
}

/// <summary>
/// Ders adları CRS'nin mevcut <c>GET courses/{id}</c> ucundan alınır (GrdCourseHeading deseni); ADV yanıtları ad taşımaz.
/// Ad alınamazsa (403 gizli ders, 404, ağ, AUTH) sessizce "Ders #id" gösterilir; ad hatası sayfayı hiçbir zaman bozmaz.
/// </summary>
public static class AdvCourseNames
{
    public static async Task<Dictionary<int, CrsCourse>> ResolveAsync(CrsApiClient courses, IEnumerable<int> ids, CancellationToken ct)
    {
        var result = new Dictionary<int, CrsCourse>();
        foreach (var id in ids.Where(id => id > 0).Distinct())
        {
            try
            {
                var course = await courses.CourseAsync(id, ct);
                if (course.Id == id) result[id] = course;
            }
            catch (CrsApiException) { }
        }
        return result;
    }

    public static string Label(IReadOnlyDictionary<int, CrsCourse> names, int courseId) =>
        names.TryGetValue(courseId, out var course) ? $"{course.FullName} ({course.ShortName})" : $"Ders #{courseId}";
}
