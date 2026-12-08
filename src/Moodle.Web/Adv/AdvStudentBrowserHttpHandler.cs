using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Moodle.Web.Adv;

/// <summary>
/// YZ destekli (Claude Code). ADV 1 öğrenci isteklerini tarayıcıda gönderir (AdvBrowserHttpHandler deseni, ayrı JS izin
/// listesiyle). API kullanıcının gerçek aynı-kaynak oturumunu alır; sunucu tarafında döngü isteği, çerez kopyalama veya
/// sahte kimlik yoktur. Öğrenci istekleri gövde taşımadığı için gövde gönderilmez.
/// </summary>
public sealed class AdvStudentBrowserHttpHandler(IJSRuntime js) : HttpMessageHandler, IAsyncDisposable
{
    private readonly Lazy<Task<IJSObjectReference>> _module = new(() =>
        js.InvokeAsync<IJSObjectReference>("import", "./_content/Moodle.Web/adv-student-api.js").AsTask());

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.Content is not null)
            throw new InvalidOperationException("ADV öğrenci istekleri gövde taşımaz.");
        var module = await _module.Value;
        var result = await module.InvokeAsync<BrowserResponse>("send", ct, request.RequestUri!.PathAndQuery, request.Method.Method);
        return new((System.Net.HttpStatusCode)result.Status)
        { Content = new StringContent(result.Body, Encoding.UTF8, "application/json") };
    }

    public async ValueTask DisposeAsync()
    {
        if (_module.IsValueCreated)
        {
            try { await (await _module.Value).DisposeAsync(); }
            catch (JSDisconnectedException) { }
            catch (JSException) { }
        }
        Dispose();
    }

    public sealed record BrowserResponse(int Status, string Body);
}

public static class AdvStudentWebRegistration
{
    public static IServiceCollection AddAdvStudentWeb(this IServiceCollection services)
    {
        services.AddScoped<AdvStudentBrowserHttpHandler>();
        services.AddScoped(sp => new AdvStudentApiClient(
            new HttpClient(sp.GetRequiredService<AdvStudentBrowserHttpHandler>(), disposeHandler: false)
            { BaseAddress = new Uri(sp.GetRequiredService<NavigationManager>().BaseUri) }));
        return services;
    }
}
