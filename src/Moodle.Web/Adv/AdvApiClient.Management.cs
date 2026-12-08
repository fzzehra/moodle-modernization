using System.Globalization;
using System.Net;

namespace Moodle.Web.Adv;

public sealed partial class AdvApiClient
{
    public Task<List<AdvCompletion>> CompletionsAsync(int courseId, CancellationToken ct = default) =>
        SendAsync<List<AdvCompletion>>(HttpMethod.Get, $"courses/{courseId}/completions", null, ct);

    public Task<AdvCompletion> SaveCompletionAsync(int courseId, int studentId, DateTimeOffset completedAt,
        CancellationToken ct = default) =>
        SendAsync<AdvCompletion>(HttpMethod.Put, $"courses/{courseId}/completions/{studentId}",
            new { CompletedAt = completedAt.ToUniversalTime() }, ct);

    public Task DeleteCompletionAsync(int courseId, int studentId, CancellationToken ct = default) =>
        SendAsync<object?>(HttpMethod.Delete, $"courses/{courseId}/completions/{studentId}", null, ct);

    public Task<AdvCourseSettings> SettingsAsync(int courseId, CancellationToken ct = default) =>
        SendAsync<AdvCourseSettings>(HttpMethod.Get, $"courses/{courseId}/advising-settings", null, ct);

    public Task<AdvCourseSettings> SaveSettingsAsync(int courseId, AdvSettingsUpdate update,
        CancellationToken ct = default) =>
        SendAsync<AdvCourseSettings>(HttpMethod.Put, $"courses/{courseId}/advising-settings", update, ct);

    private static string ManagementMessage(HttpStatusCode status, string? code, string? message) => (status, code) switch
    {
        (HttpStatusCode.Unauthorized, _) => "Bu sayfayı kullanmak için oturum açın.",
        (HttpStatusCode.Forbidden, _) => "Bu ders için yönetim yetkiniz yok.",
        (HttpStatusCode.NotFound, _) => message ?? "Ders veya hedef kullanıcı bulunamadı.",
        (HttpStatusCode.ServiceUnavailable, "auth_not_ready") => "Kimlik ve yetkilendirme sistemi henüz hazır değil.",
        (HttpStatusCode.Conflict, "adv_completion_imported") => "Moodle’dan aktarılan kayıt değiştirilemez veya silinemez.",
        (HttpStatusCode.Conflict, "version_conflict") => "Ayarlar başka bir işlemle değişti. Taslağınız duruyor. Güncel ayarları yükleyip karşılaştırın.",
        (HttpStatusCode.UnprocessableEntity, _) => message ?? "Girilen değerleri kontrol edin.",
        (HttpStatusCode.BadRequest, _) => "İstek geçersiz. Girilen değerleri kontrol edin.",
        _ => "İşlem tamamlanamadı. Lütfen yeniden deneyin."
    };
}

public sealed record AdvCompletion(int StudentUserId, int CourseId, DateTimeOffset CompletedAt, int Source)
{
    public bool IsManual => Source == 1;
}

public sealed record AdvCourseSettings(int CourseId, int? MaxActiveStudents, bool RequiresAdvisorApproval, long Version);
public sealed record AdvSettingsUpdate(int? MaxActiveStudents, bool RequiresAdvisorApproval, long Version);

internal static class AdvCompletionUtc
{
    private const string InputFormat = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF";

    public static string Format(DateTimeOffset time) =>
        time.UtcDateTime.ToString(InputFormat, CultureInfo.InvariantCulture);

    public static bool TryParse(string? value, out DateTimeOffset time) =>
        DateTimeOffset.TryParseExact(value, ["yyyy-MM-dd'T'HH:mm", InputFormat], CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out time);
}
