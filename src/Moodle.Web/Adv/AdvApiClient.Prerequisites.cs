using System.Net;

namespace Moodle.Web.Adv;

// YZ destekli (Claude Code). ADV 1 (Sinem) ön koşul yönetimi uçları (ADV-FR-01, sözleşme §8 K9/K9b). İş kuralları
// (kendine ön koşul, tekrar, döngü, görünürlük, sürüm) sunucudadır; istemci yalnızca istek gönderir ve kodu iletiye çevirir.
public sealed partial class AdvApiClient
{
    /// <summary>GET: dersin kuralları. Çağıranın göremediği gerekli derse ait kural sunucuda listeden çıkarılır (K9b).</summary>
    public Task<List<AdvPrerequisiteRule>> PrerequisitesAsync(int courseId, CancellationToken ct = default) =>
        SendAsync<List<AdvPrerequisiteRule>>(HttpMethod.Get, $"courses/{courseId}/prerequisites", null, ct);

    /// <summary>POST: yeni kural; sunucu <c>201</c> ve sürüm 1 ile döner.</summary>
    public Task<AdvPrerequisiteRule> CreatePrerequisiteAsync(int courseId, AdvPrerequisiteCreate request,
        CancellationToken ct = default) =>
        SendAsync<AdvPrerequisiteRule>(HttpMethod.Post, $"courses/{courseId}/prerequisites", request, ct);

    /// <summary>PUT: kuralın tam yeni hâli; dört alan da gönderilir (<c>note: null</c> notu siler).</summary>
    public Task<AdvPrerequisiteRule> UpdatePrerequisiteAsync(int courseId, int ruleId, AdvPrerequisiteUpdate request,
        CancellationToken ct = default) =>
        SendAsync<AdvPrerequisiteRule>(HttpMethod.Put, $"courses/{courseId}/prerequisites/{ruleId}", request, ct);

    /// <summary>DELETE: <c>?version=N</c> zorunlu; eskimiş sürüm <c>409 version_conflict</c>.</summary>
    public Task DeletePrerequisiteAsync(int courseId, int ruleId, long version, CancellationToken ct = default) =>
        SendAsync<object?>(HttpMethod.Delete, $"courses/{courseId}/prerequisites/{ruleId}?version={version}", null, ct);
}

/// <summary>Sunucunun <c>PrerequisiteRuleInfo</c> yanıtı. <c>Kind</c> sayıdır: 1 zorunlu (Hard), 2 önerilen (Soft).</summary>
public sealed record AdvPrerequisiteRule(int Id, int CourseId, int RequiredCourseId, int Kind, string? Note, long Version);

public sealed record AdvPrerequisiteCreate(int RequiredCourseId, int Kind, string? Note);

public sealed record AdvPrerequisiteUpdate(int RequiredCourseId, int Kind, string? Note, long Version);

/// <summary>Ön koşul sayfasının iletileri: sunucu kodlarını ön koşul bağlamında anlatır. İç ayrıntı göstermez.</summary>
public static class AdvPrerequisiteMessages
{
    public const int Hard = 1;
    public const int Soft = 2;

    /// <summary>Sunucunun not sütunu sınırı; yalnızca alan ipucudur, doğrulama sunucudadır.</summary>
    public const int NoteMaxLength = 1000;

    public static string KindName(int kind) => kind switch
    {
        Hard => "Zorunlu (Hard)",
        Soft => "Önerilen (Soft)",
        _ => $"Bilinmeyen tür ({kind})"
    };

    /// <summary>Sayfa ve bağlantı bu yetkiyi mevcut AUTH permissions ucuyla doğrudan sorgular (sunucudaki ad).</summary>
    public const string ManageCapability = "adv.prerequisite.manage";

    /// <summary>Yetki sorgusu başarısızsa sayfa yönetim denetimlerini göstermez; sunucu ayrıntısı yansıtılmaz.</summary>
    public static AdvApiException AccessCheckFailed(Moodle.Web.Auth.AuthApiException error) => error.Status == HttpStatusCode.Unauthorized
        ? new(HttpStatusCode.Unauthorized, error.Code, "Oturum açmanız gerekiyor.")
        : new(error.Status, error.Code, "Yetki bilgisi alınamadı; yönetim denetimleri gösterilmiyor. Yeniden deneyin.");

    public static AdvApiException Denied() =>
        new(HttpStatusCode.Forbidden, "forbidden", "Bu dersin ön koşullarını yönetme yetkiniz yok.");

    public static string For(AdvApiException error) => (error.Status, error.Code) switch
    {
        (HttpStatusCode.Conflict, "adv_prerequisite_cycle") =>
            "Bu ön koşul doğrudan ya da dolaylı bir döngü oluşturur. Başka bir ders seçin.",
        (HttpStatusCode.Conflict, "adv_prerequisite_duplicate") =>
            "Bu ders zaten ön koşul olarak tanımlı. Mevcut satırı düzenleyebilirsiniz.",
        (HttpStatusCode.UnprocessableEntity, "adv_prerequisite_self") => "Ders kendisine ön koşul olarak eklenemez.",
        (HttpStatusCode.NotFound, "course_not_found") =>
            "Ön koşul dersi bulunamadı. Ders kimliğini kontrol edin.",
        (HttpStatusCode.Conflict, "version_conflict") =>
            "Ön koşul başka bir işlemle değişti. Girdiğiniz değerler duruyor; güncel listeyi yükleyip yeniden kaydedin.",
        (HttpStatusCode.NotFound, _) => "Ders ya da ön koşul bulunamadı. Listeyi yenileyin.",
        (HttpStatusCode.Forbidden, _) => "Bu dersin ön koşullarını yönetme yetkiniz yok.",
        _ => error.Message
    };
}
