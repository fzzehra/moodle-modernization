using System.Net;
using System.Text.RegularExpressions;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): gerçek sunucu MudBlazor betiğini ve stil dosyasını sunar. Stil bağlantısı henüz
/// sayfaya eklenmez (genel CSS sıfırlaması görünümü bozduğu için tema aşamasında eklenecek).
/// </summary>
public sealed class MudBlazorHostingTests(CrsUnavailableAuthFactory factory) : IClassFixture<CrsUnavailableAuthFactory>
{
    [Fact]
    public async Task Shell_loads_MudBlazor_script_and_the_package_assets_are_served()
    {
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync("/courses");

        var script = Regex.Match(html, "<script src=\"([^\"]*_content/MudBlazor/[^\"]*)\"");
        Assert.True(script.Success);
        foreach (var asset in new[] { WebUtility.HtmlDecode(script.Groups[1].Value), "/_content/MudBlazor/MudBlazor.min.css" })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(asset)).StatusCode);
    }
}
