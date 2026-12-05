using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Moodle.Web.Plan;

/// <summary>İstekleri tarayıcıda gönderir; API kullanıcının gerçek aynı-kaynak oturumunu alır (GrdBrowserHttpHandler deseni).</summary>
public sealed class PlanBrowserHttpHandler(IJSRuntime js) : HttpMessageHandler, IAsyncDisposable
{
    private readonly Lazy<Task<IJSObjectReference>> _module = new(() =>
        js.InvokeAsync<IJSObjectReference>("import", "./_content/Moodle.Web/plan-api.js").AsTask());

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var module = await _module.Value;
        var result = await module.InvokeAsync<BrowserResponse>("send", ct,
            request.RequestUri!.PathAndQuery, request.Method.Method);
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

public static class PlanWebRegistration
{
    public static IServiceCollection AddPlanWeb(this IServiceCollection services)
    {
        services.AddScoped<PlanBrowserHttpHandler>();
        services.AddScoped(sp => new PlanApiClient(new HttpClient(sp.GetRequiredService<PlanBrowserHttpHandler>(), disposeHandler: false)
        { BaseAddress = new Uri(sp.GetRequiredService<NavigationManager>().BaseUri) }));
        return services;
    }
}
