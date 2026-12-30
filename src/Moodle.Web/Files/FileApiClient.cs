using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;
using Moodle.Web.Assignments;

namespace Moodle.Web.Files;

public sealed class FileApiException(HttpStatusCode status, string code, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
    public string Code { get; } = code;

    /// <summary>Yazma işlemi yetki nedeniyle reddedildi (FILE yetkisizlikte 404 döner, FILE-BR-11).</summary>
    public bool IsDenied => Status is HttpStatusCode.Forbidden or HttpStatusCode.NotFound;
}

/// <summary>
/// FILE HTTP uçlarını çağırır (GrdApiClient deseni; WBS-2 §3.6.4). Hata gövdeleri anlaşılır Türkçe mesaja çevrilir.
/// Yükleme uçları (<c>/file-drafts</c>) yoksa (404/405) <c>upload_unavailable</c> hatası verilir.
/// </summary>
public sealed class FileApiClient(HttpClient http) : IDisposable
{
    public const string UploadUnavailable = "upload_unavailable";

    // ---- Alanlar ve dosyalar (FILE-FR-02, 03, 04, 05) ----

    public async Task<IReadOnlyList<FileItem>> ListAsync(FileAreaRef area, string path = "/", CancellationToken ct = default) =>
        (await SendAsync<FileListResponse>(HttpMethod.Get,
            $"{area.Path}/files" + (path == "/" ? "" : "?path=" + Uri.EscapeDataString(path)), null, ct)).Files;

    public Task<FileItem> MetaAsync(long fileId, CancellationToken ct = default) =>
        SendAsync<FileItem>(HttpMethod.Get, $"files/{fileId}", null, ct);

    /// <summary>
    /// İndirme bağlantısı (göreli). Tarayıcı aynı kaynaktaki oturum çereziyle doğrudan açar; içerik Blazor devresinden geçmez.
    /// </summary>
    public static string DownloadUrl(long fileId) => $"api/v1/files/{fileId}/content?download=true";

    public Task DeleteAsync(long fileId, CancellationToken ct = default) =>
        SendNoContentAsync(HttpMethod.Delete, $"files/{fileId}", ct);

    public Task<FileQuota> QuotaAsync(CancellationToken ct = default) =>
        SendAsync<FileQuota>(HttpMethod.Get, "users/me/quota", null, ct);

    // ---- Çöp kutusu ve geri yükleme (WBS-4 §6; WBS-2 §3.6.4) ----

    public async Task<IReadOnlyList<TrashedFileItem>> TrashAsync(FileAreaRef area, CancellationToken ct = default) =>
        (await SendAsync<TrashListResponse>(HttpMethod.Get, $"{area.Path}/trash", null, ct)).Files;

    /// <summary>Kaydı çöpten geri alır; <paramref name="newName"/> verilirse dosya o adla (aynı uzantı) geri gelir.</summary>
    public Task<FileItem> RestoreAsync(long fileId, string? newName = null, CancellationToken ct = default) =>
        SendAsync<FileItem>(HttpMethod.Post, $"files/{fileId}/restore", JsonContent.Create(new { name = newName }), ct);

    // ---- Yükleme: taslak → kalıcı alan (FILE-FR-01, 02; FILE-BR-05) ----

    public Task<FileDraftInfo> CreateDraftAsync(CancellationToken ct = default) =>
        UploadEndpointAsync(() => SendAsync<FileDraftInfo>(HttpMethod.Post, "file-drafts", null, ct));

    /// <summary>Sunucunun yükleme sınırları (<c>GET /file-drafts/limits</c>).</summary>
    public Task<FileUploadLimits> UploadLimitsAsync(CancellationToken ct = default) => UploadEndpointAsync(() =>
        SendAsync<FileUploadLimits>(HttpMethod.Get, "file-drafts/limits", null, ct));

    /// <summary>Sunucunun 413 yanıtıyla aynı hata; dosya gönderilmeden önce verilir.</summary>
    internal static FileApiException TooLarge() => new(HttpStatusCode.RequestEntityTooLarge, "file_too_large",
        Friendly(HttpStatusCode.RequestEntityTooLarge, "file_too_large", null));

    public Task<FileUploadResult> UploadToDraftAsync(long draftId, string fileName, string? contentType, Stream content,
        CancellationToken ct = default) => UploadEndpointAsync(() =>
    {
        var form = new MultipartFormDataContent();
        var file = new StreamContent(content);
        file.Headers.ContentType = MediaTypeHeaderValue.TryParse(contentType, out var type)
            ? type : new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        return SendAsync<FileUploadResult>(HttpMethod.Post, $"file-drafts/{draftId}/files", form, ct);
    });

    /// <summary>Taslaktakileri alana kaydeder; <paramref name="replace"/> varsayılan olarak kapalıdır, alandaki dosyalar korunur.</summary>
    public async Task<IReadOnlyList<FileItem>> CommitAsync(FileAreaRef area, long draftId, bool replace = false,
        CancellationToken ct = default) =>
        (await SendAsync<FileListResponse>(HttpMethod.Post, $"{area.Path}/commit",
            JsonContent.Create(new { draftId, replace }), ct)).Files;

    // ---- Yönetici (FILE-FR-12; FILE-BR-04, 05, 08, 10) ----

    public Task<FileSettingsDto> SettingsAsync(CancellationToken ct = default) =>
        SendAsync<FileSettingsDto>(HttpMethod.Get, "admin/file-settings", null, ct);

    public Task<FileSettingsDto> SaveSettingsAsync(FileSettingsDto settings, CancellationToken ct = default) =>
        SendAsync<FileSettingsDto>(HttpMethod.Put, "admin/file-settings", JsonContent.Create(settings), ct);

    public Task<FileMaintenanceResult> RunMaintenanceAsync(CancellationToken ct = default) =>
        SendAsync<FileMaintenanceResult>(HttpMethod.Post, "admin/file-maintenance/run", null, ct);

    // ---- Taşıma ----

    private static async Task<T> UploadEndpointAsync<T>(Func<Task<T>> call)
    {
        try { return await call(); }
        catch (FileApiException ex) when (ex.Status is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed)
        {
            throw new FileApiException(ex.Status, UploadUnavailable,
                "Upload is currently unavailable. The file list and deletion still work.");
        }
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, HttpContent? content, CancellationToken ct)
    {
        using var response = await SendRawAsync(method, path, content, ct);
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct) ?? throw InvalidResponse();
        }
        catch (JsonException) { throw InvalidResponse(); }
    }

    private async Task SendNoContentAsync(HttpMethod method, string path, CancellationToken ct)
    {
        using var _ = await SendRawAsync(method, path, null, ct);
    }

    private async Task<HttpResponseMessage> SendRawAsync(HttpMethod method, string path, HttpContent? content, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, "api/v1/" + path) { Content = content };
        HttpResponseMessage response;
        try { response = await http.SendAsync(request, ct); }
        catch (Exception ex) when (ex is HttpRequestException or JSException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        { throw new FileApiException(0, "connection_failed", "Could not reach the server. Check your connection and try again."); }

        if (response.IsSuccessStatusCode) return response;
        using (response) throw await ToExceptionAsync(response, ct);
    }

    private static async Task<FileApiException> ToExceptionAsync(HttpResponseMessage response, CancellationToken ct)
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

        return new FileApiException(response.StatusCode, code ?? "request_failed", Friendly(response.StatusCode, code, message));
    }

    /// <summary>
    /// Kullanıcıya gösterilen mesaj. Sunucu mesajı yalnızca 422'de gösterilir (doğrulama, kota, antivirüs mesajları
    /// kullanıcıya yazılmıştır); diğer durumlarda iç ayrıntı sızmasın diye arayüzün kendi metni kullanılır.
    /// </summary>
    internal static string Friendly(HttpStatusCode status, string? code, string? message) => (status, code) switch
    {
        (HttpStatusCode.ServiceUnavailable, "auth_not_ready") =>
            "File actions are currently unavailable. The authentication and authorization system (AUTH) is not ready yet. You can use this page once it is ready.",
        (HttpStatusCode.Unauthorized, _) =>
            "You need to log in to access files. Log in and try again.",
        (HttpStatusCode.Forbidden, _) =>
            "You do not have permission to do this.",
        (HttpStatusCode.NotFound, _) =>
            "The file or file area was not found, or you do not have permission to do this.",
        (HttpStatusCode.Conflict, "maintenance_running") =>
            "Cleanup is already running. Wait for it to finish and try again.",
        (HttpStatusCode.Conflict, "name_conflict") =>
            "A file with this name already exists. Rename the file and try again.",
        (HttpStatusCode.Conflict, "file_name_conflict") =>
            "An active file with this name exists. Enter a new name (same extension) and restore again.",
        (HttpStatusCode.Gone, "restore_expired") =>
            "The restore period has expired. This file will be permanently deleted by cleanup.",
        (HttpStatusCode.Conflict, _) =>
            "The action conflicts with existing records. Refresh the page and try again.",
        (HttpStatusCode.RequestEntityTooLarge, _) =>
            "The file exceeds the allowed size limit. Choose a smaller file.",
        (HttpStatusCode.UnsupportedMediaType, _) =>
            "This file type is not accepted here.",
        (HttpStatusCode.UnprocessableEntity, _) when !string.IsNullOrWhiteSpace(message) => message,
        (HttpStatusCode.UnprocessableEntity, _) =>
            "The entered value is invalid. Check the fields and try again.",
        (HttpStatusCode.BadRequest, "invalid_name") =>
            "The new name is invalid. Enter a name that follows the file name rules and keeps the extension.",
        (HttpStatusCode.BadRequest, _) =>
            "Invalid request. Refresh the page and try again.",
        _ => "The action could not be completed. Please try again later."
    };

    private static FileApiException InvalidResponse() =>
        new(0, "invalid_response", "The server did not return the expected response. Please try again.");

    public void Dispose() => http.Dispose();
}
