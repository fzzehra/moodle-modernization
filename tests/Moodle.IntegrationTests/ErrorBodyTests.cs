using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moodle.Application.Errors;

namespace Moodle.IntegrationTests;

/// <summary>K3: beklenmeyen hatada yığın izi ve iç ayrıntı istemciye dönmez. K6: günlüğe sahte satır eklenemez (CWE-117).</summary>
public class ErrorBodyTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string MiddlewareCategory = "Moodle.Api.Errors.ApiErrorMiddleware";
    private readonly HttpClient _client;
    private readonly CapturingLoggerProvider _logs = new();
    private string? _observedPath;

    public ErrorBodyTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.WithWebHostBuilder(b => b
            .ConfigureLogging(logging => logging.AddProvider(_logs))
            .Configure(app =>
            {
                app.UseMiddleware<Moodle.Api.Errors.ApiErrorMiddleware>();
                app.Run(ctx =>
                {
                    var path = ctx.Request.Path.Value ?? "";
                    if (path.StartsWith("/api/test/kayit", StringComparison.Ordinal))
                    {
                        _observedPath = path;
                        throw new InvalidOperationException("günlük testi");
                    }

                    return path switch
                    {
                        "/api/test/patla" => throw new InvalidOperationException("gizli iç ayrıntı: Server=db;Password=x"),
                        "/api/test/yok" => throw AppException.NotFound("Ödev bulunamadı."),
                        _ => Task.CompletedTask,
                    };
                });
            })).CreateClient();
    }

    [Fact]
    public async Task Beklenmeyen_hata_500_doner_ve_ayrinti_sizdirmaz()
    {
        var res = await _client.GetAsync("/api/test/patla");
        var body = await res.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);
        Assert.DoesNotContain("gizli", body);
        Assert.DoesNotContain("Password", body);
        Assert.DoesNotContain("   at ", body);
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("internal_error", doc.RootElement.GetProperty("error").GetProperty("code").GetString());

        var entry = Assert.Single(_logs.Entries, e => e.Category == MiddlewareCategory);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("İstek işlenirken beklenmeyen hata: /api/test/patla", entry.Message);
        Assert.IsType<InvalidOperationException>(entry.Exception);
    }

    [Fact]
    public async Task AppException_kendi_durum_kodu_ve_mesajiyla_doner()
    {
        var res = await _client.GetAsync("/api/test/yok");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        Assert.Equal("Ödev bulunamadı.", doc.RootElement.GetProperty("error").GetProperty("message").GetString());
    }

    [Fact]
    public async Task Yoldaki_satir_sonu_gunluge_sahte_satir_olarak_yazilmaz()
    {
        var res = await _client.GetAsync("/api/test/kayit%0D%0Afail:%20sahte%0Asatir");

        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        Assert.Equal("internal_error", doc.RootElement.GetProperty("error").GetProperty("code").GetString());

        // Ön koşul: kodlanmış CR/LF, middleware'e çözülmüş kontrol karakteri olarak ulaşır.
        Assert.NotNull(_observedPath);
        Assert.Contains('\r', _observedPath);
        Assert.Contains('\n', _observedPath);

        var entry = Assert.Single(_logs.Entries, e => e.Category == MiddlewareCategory);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.DoesNotContain('\r', entry.Message);
        Assert.DoesNotContain('\n', entry.Message);
        Assert.Equal("İstek işlenirken beklenmeyen hata: /api/test/kayit%0D%0Afail:%20sahte%0Asatir", entry.Message);
        Assert.IsType<InvalidOperationException>(entry.Exception);
    }

    private sealed record LogEntry(string Category, LogLevel Level, string Message, Exception? Exception);

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<LogEntry> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, Entries);

        public void Dispose() { }

        private sealed class CapturingLogger(string category, ConcurrentQueue<LogEntry> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
                => entries.Enqueue(new LogEntry(category, logLevel, formatter(state, exception), exception));
        }
    }
}
