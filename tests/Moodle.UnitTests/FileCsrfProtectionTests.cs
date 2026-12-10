using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Api;
using Moodle.Api.Files;
using Moodle.Application.Abstractions;
using Moodle.Application.Errors;
using Moodle.Application.Files;

namespace Moodle.UnitTests;

/// <summary>
/// Ekip kararı (10.12.2026): DELETE /files/{id} ve POST /files/{id}/restore diğer FILE yazma uçlarıyla aynı
/// <see cref="CookieWriteProtection"/> süzgecinden geçer. Uç gerçek RequestDelegate'iyle çağrılır; çerezle oturum
/// açmış kullanıcının jetonsuz isteği işleyiciye ulaşmadan 400 invalid_csrf alır, geçerli jetonla işleyiciye ulaşır.
/// </summary>
public sealed class FileCsrfProtectionTests
{
    private sealed class HandlerReached : Exception;

    public class Unused<T> : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => throw new HandlerReached();
    }

    private sealed class Antiforgery(bool valid) : IAntiforgery
    {
        public int Validations { get; private set; }
        public AntiforgeryTokenSet GetAndStoreTokens(HttpContext httpContext) => throw new NotSupportedException();
        public AntiforgeryTokenSet GetTokens(HttpContext httpContext) => throw new NotSupportedException();
        public Task<bool> IsRequestValidAsync(HttpContext httpContext) => Task.FromResult(valid);
        public void SetCookieTokenAndHeader(HttpContext httpContext) => throw new NotSupportedException();
        public Task ValidateRequestAsync(HttpContext httpContext)
        {
            Validations++;
            return valid ? Task.CompletedTask : Task.FromException(new AntiforgeryValidationException("missing token"));
        }
    }

    private static (RequestDelegate Handler, IServiceProvider Services) Endpoint(string method, string pattern, Antiforgery antiforgery)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddSingleton<IAntiforgery>(antiforgery);
        builder.Services.AddSingleton(DispatchProxy.Create<ICurrentUser, Unused<ICurrentUser>>());
        builder.Services.AddSingleton(DispatchProxy.Create<IFileService, Unused<IFileService>>());
        builder.Services.AddSingleton(DispatchProxy.Create<IFileTrashService, Unused<IFileTrashService>>());
        var app = builder.Build();
        app.MapFileEndpoints();
        app.MapFileTrashEndpoints();
        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(s => s.Endpoints).OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == pattern
                && e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Contains(method));
        return (endpoint.RequestDelegate!, app.Services);
    }

    private static DefaultHttpContext Request(IServiceProvider services, string method, string path, long fileId, bool cookieUser)
    {
        var http = new DefaultHttpContext { RequestServices = services.CreateScope().ServiceProvider };
        http.Request.Method = method;
        http.Request.Path = path;
        http.Request.RouteValues["fileId"] = fileId.ToString();
        if (cookieUser) http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "7")], "Cookies"));
        return http;
    }

    public static TheoryData<string, string, string> WriteEndpoints => new()
    {
        { "DELETE", "/api/v1/files/{fileId:long}", "/api/v1/files/5" },
        { "POST", "/api/v1/files/{fileId:long}/restore", "/api/v1/files/5/restore" },
    };

    [Theory]
    [MemberData(nameof(WriteEndpoints))]
    public async Task Cookie_user_without_token_is_rejected_before_the_handler(string method, string pattern, string path)
    {
        var antiforgery = new Antiforgery(valid: false);
        var (handler, services) = Endpoint(method, pattern, antiforgery);

        var error = await Assert.ThrowsAsync<AppException>(() => handler(Request(services, method, path, 5, cookieUser: true)));

        Assert.Equal("invalid_csrf", error.Code);
        Assert.Equal(400, error.StatusCode);
        Assert.Equal(1, antiforgery.Validations);
    }

    [Theory]
    [MemberData(nameof(WriteEndpoints))]
    public async Task Cookie_user_with_valid_token_reaches_the_handler(string method, string pattern, string path)
    {
        var antiforgery = new Antiforgery(valid: true);
        var (handler, services) = Endpoint(method, pattern, antiforgery);

        await Assert.ThrowsAsync<HandlerReached>(() => handler(Request(services, method, path, 5, cookieUser: true)));
        Assert.Equal(1, antiforgery.Validations);
    }
}
