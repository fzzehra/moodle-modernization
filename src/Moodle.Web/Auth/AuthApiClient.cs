using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;

namespace Moodle.Web.Auth;

public sealed class AuthApiException(HttpStatusCode status, string code, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
    public string Code { get; } = code;
}

public sealed record AuthLoginResult(bool Authenticated, bool RequiresPasswordChange);
public sealed record AuthSession(bool Authenticated, string? Username);
public sealed record AuthPermissions(int CourseId, IReadOnlyList<string>? Permissions);

public sealed class AuthApiClient(HttpClient http) : IDisposable
{
    public Task<AuthLoginResult> LoginAsync(string username, string password, CancellationToken ct = default) =>
        WriteAsync<AuthLoginResult>(HttpMethod.Post, "login", new { username, password }, ct);

    public Task LogoutAsync(CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "logout", null, ct);

    public Task<AuthSession> SessionAsync(CancellationToken ct = default) =>
        WriteAsync<AuthSession>(HttpMethod.Get, "session", null, ct);

    /// <summary>Çağıranın ders bağlamındaki yetkileri: mevcut <c>GET /api/v1/auth/permissions</c> (AUTH-FR-02, 03, 07).</summary>
    public Task<AuthPermissions> PermissionsAsync(int courseId, IReadOnlyCollection<string> capabilities, CancellationToken ct = default) =>
        WriteAsync<AuthPermissions>(HttpMethod.Get,
            $"permissions?courseId={courseId}&capabilities={Uri.EscapeDataString(string.Join(',', capabilities))}", null, ct);

    /// <summary>Yanıt istenen derse aitse ve yetkiyi açıkça içeriyorsa true; aksi her durumda false.</summary>
    public async Task<bool> HasCapabilityAsync(int courseId, string capability, CancellationToken ct = default)
    {
        var result = await PermissionsAsync(courseId, [capability], ct);
        return result.CourseId == courseId && result.Permissions is { } granted && granted.Contains(capability, StringComparer.Ordinal);
    }

    public Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "change-password", new { currentPassword, newPassword }, ct);

    private async Task<T> WriteAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var response = await SendAsync(method, path, body, ct);
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct)
                ?? throw InvalidResponse();
        }
        catch (JsonException) { throw InvalidResponse(); }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, "api/v1/auth/" + path);
        if (body is not null) request.Content = JsonContent.Create(body);
        HttpResponseMessage response;
        try { response = await http.SendAsync(request, ct); }
        catch (Exception ex) when (ex is HttpRequestException or JSException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        { throw new AuthApiException(0, "connection_failed", "Could not reach the server. Check your connection and try again."); }
        if (response.IsSuccessStatusCode) return response;

        using (response)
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
            var friendly = code switch
            {
                "invalid_credentials" => "Invalid username or password.",
                "account_locked" => "Your account has been locked after too many failed attempts. Please try again later.",
                "current_password_invalid" => "The current password is incorrect.",
                "not_authenticated" => "You need to log in.",
                "password_change_required" => "You need to change your password to continue.",
                _ when !string.IsNullOrWhiteSpace(message) => message,
                _ => "The action could not be completed. Please try again later.",
            };
            throw new AuthApiException(response.StatusCode, code ?? "request_failed", friendly);
        }
    }

    private static AuthApiException InvalidResponse() => new(0, "invalid_response", "The server did not return the expected response. Please try again.");
    public void Dispose() => http.Dispose();
}
