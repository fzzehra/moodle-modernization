using System.Net;
using System.Net.Http.Json;
using Moodle.Web.Auth;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): sayfaların düğme süzmesi için <c>GET /api/v1/auth/permissions</c> yanıtı.
/// <paramref name="grant"/> verilmezse istenen tüm yetenekler verilir (yönetici gibi); aksi hâlde yalnız döndürdükleri.
/// </summary>
internal static class AuthTestSupport
{
    public static AuthApiClient Permissions(Func<int, string, bool>? grant = null) =>
        new(new HttpClient(new PermissionsHandler(grant ?? ((_, _) => true))) { BaseAddress = new("http://localhost/") });

    private sealed class PermissionsHandler(Func<int, string, bool> grant) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var uri = request.RequestUri!;
            if (uri.AbsolutePath != "/api/v1/auth/permissions")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
            var courseId = int.Parse(query["courseId"]!);
            var granted = (query["capabilities"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Where(c => grant(courseId, c)).ToArray();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { courseId, permissions = granted }),
            });
        }
    }
}
