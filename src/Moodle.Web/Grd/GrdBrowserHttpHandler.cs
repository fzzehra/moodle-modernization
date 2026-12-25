using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Moodle.Web.Grd;

/// <summary>
/// İstekleri tarayıcıda gönderir; API kullanıcının gerçek aynı-kaynak oturumunu alır
/// (CrsBrowserHttpHandler deseni). Sunucu tarafında döngü isteği, çerez kopyalama veya sahte kimlik yoktur.
/// </summary>
public sealed class GrdBrowserHttpHandler(IJSRuntime js) : HttpMessageHandler, IAsyncDisposable
{
    private readonly Lazy<Task<IJSObjectReference>> _module = new(() =>
        js.InvokeAsync<IJSObjectReference>("import", "./_content/Moodle.Web/grd-api.js").AsTask());

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var module = await _module.Value;
        var result = await module.InvokeAsync<BrowserResponse>("send", ct,
            request.RequestUri!.PathAndQuery, request.Method.Method,
            request.Content is null ? null : await request.Content.ReadAsStringAsync(ct));
        var content = result.Stream is null ? result.Body ?? "" : await ReadAsync(result.Stream, ct);
        return new((System.Net.HttpStatusCode)result.Status)
        { Content = new StringContent(content, Encoding.UTF8, "application/json") };
    }

    private const long MaxResponseBytes = 10 * 1024 * 1024;

    /// <summary>Büyük yanıt (uzun geri bildirim) devreyi koparmasın diye parça parça okunur.</summary>
    private static async Task<string> ReadAsync(IJSStreamReference reference, CancellationToken ct)
    {
        try
        {
            await using (reference)
            {
                await using var stream = await reference.OpenReadStreamAsync(MaxResponseBytes, ct);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                return await reader.ReadToEndAsync(ct);
            }
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or ArgumentOutOfRangeException)
        {
            throw new HttpRequestException("The response could not be read.", ex);
        }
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

    public sealed record BrowserResponse(int Status, string? Body, IJSStreamReference? Stream = null);
}

public static class GrdWebRegistration
{
    public static IServiceCollection AddGrdWeb(this IServiceCollection services)
    {
        services.AddScoped<GrdBrowserHttpHandler>();
        services.AddScoped(sp => new GrdApiClient(new HttpClient(sp.GetRequiredService<GrdBrowserHttpHandler>(), disposeHandler: false)
        { BaseAddress = new Uri(sp.GetRequiredService<NavigationManager>().BaseUri) }));
        return services;
    }
}
