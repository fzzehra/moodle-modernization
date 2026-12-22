using System.Net;
using System.Net.Http.Headers;

namespace Moodle.IntegrationTests;

/// <summary>
/// Bilinmeyen sayfa adresleri Routes'taki 404 kartını gösterir (durum kodu 404 kalır); API, statik dosya ve
/// sayfa dışı istekler eskisi gibi gövdesiz/JSON 404 döner.
/// </summary>
public sealed class NotFoundPageTests(GrdUnavailableAuthFactory factory) : IClassFixture<GrdUnavailableAuthFactory>
{
    private static HttpRequestMessage Get(string path, string accept)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Accept.ParseAdd(accept);
        return request;
    }

    [Theory]
    [InlineData("/olmayan-sayfa")]
    [InlineData("/courses/999999/olmayan")]
    public async Task Unknown_page_address_shows_the_not_found_card_with_status_404(string path)
    {
        using var client = factory.CreateClient();
        var response = await client.SendAsync(Get(path, "text/html"));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<h1>Page not found</h1>", html);
        Assert.Contains("crs-panel", html);
        Assert.Contains("app-shell", html);
        Assert.Contains("Back to home", html);
    }

    [Fact]
    public async Task Direct_visit_of_the_not_found_page_renders_the_card()
    {
        using var client = factory.CreateClient();
        var response = await client.SendAsync(Get("/not-found", "text/html"));
        Assert.True(response.IsSuccessStatusCode);
        Assert.Contains("<h1>Page not found</h1>", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/api/v1/olmayan-uc", "text/html")]
    [InlineData("/api/v1/olmayan-uc", "application/json")]
    public async Task Api_404_is_unchanged(string path, string accept)
    {
        using var client = factory.CreateClient();
        var response = await client.SendAsync(Get(path, accept));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("Page not found", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/olmayan.png", "text/html")]
    [InlineData("/_content/Moodle.Web/olmayan.css", "text/html")]
    [InlineData("/olmayan-sayfa", "application/json")]
    [InlineData("/olmayan-sayfa", "*/*")]
    public async Task Non_page_requests_keep_the_plain_404(string path, string accept)
    {
        using var client = factory.CreateClient();
        var response = await client.SendAsync(Get(path, accept));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("Page not found", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Post_to_an_unknown_page_address_is_not_rewritten()
    {
        using var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/olmayan-sayfa") { Content = new StringContent("x") };
        request.Headers.Accept.ParseAdd("text/html");
        var response = await client.SendAsync(request);
        Assert.DoesNotContain("Page not found", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Known_pages_still_answer_200()
    {
        using var client = factory.CreateClient();
        var response = await client.SendAsync(Get("/courses/1/my-grades", "text/html"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
