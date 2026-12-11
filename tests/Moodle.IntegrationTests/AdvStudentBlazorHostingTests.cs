using System.Net;
using Moodle.Web.Adv;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code). ADV 1 öğrenci sayfaları gerçek hostta mevcut kabukla açılır, taşıma dosyası sunulur ve oturumsuz
/// API isteği öğrenci mesajına çevrilir (GrdBlazorHostingTests deseni; veritabanı gerekmez).
/// </summary>
public sealed class AdvStudentBlazorHostingTests(GrdUnavailableAuthFactory factory) : IClassFixture<GrdUnavailableAuthFactory>
{
    [Theory]
    [InlineData("/courses/1/enrollment", "Course enrolment", "Loading enrolment eli")]
    [InlineData("/my-enrollment-requests", "My enrolment requests", "Loading re")]
    [InlineData("/my-enrollment-requests/1", "Enrolment request", "Loading req")]
    public async Task ADV_student_pages_use_the_existing_shell_and_prerender_loading(string path, string heading, string loading)
    {
        using var client = factory.CreateClient();
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains($"<h1>{heading}</h1>", html);
        Assert.Contains("app-shell", html);
        Assert.Contains("My enrolment requests</a>", html); // NavMenu bağlantısı
        Assert.Contains("blazor.web", html);
        Assert.Contains(loading, html); // API yüklemesi etkileşimli render'dan sonra başlar.
        Assert.DoesNotContain("<form", html);
        Assert.DoesNotContain("<table", html);
    }

    [Fact]
    public async Task ADV_student_transport_is_served()
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/_content/Moodle.Web/adv-student-api.js")).StatusCode);
    }

    [Fact]
    public async Task ADV_real_API_anonymous_request_is_translated_for_the_student_UI()
    {
        using var client = new AdvStudentApiClient(factory.CreateClient());
        var error = await Assert.ThrowsAsync<AdvApiException>(() => client.MineAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, error.Status);
        Assert.Equal("not_authenticated", error.Code);
        Assert.Contains("need to log in", error.Message);
    }
}
