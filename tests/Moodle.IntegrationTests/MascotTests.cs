using System.Net;
using System.Text.RegularExpressions;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code). Aşama 15: maskot kabuk HTML'indedir (giriş sayfası dahil), düğme etiketli ve SVG dekoratiftir,
/// Efekt menüsünde Maskot düğmesi vardır, script ve stil dosyaları sunulur.
/// </summary>
public sealed partial class MascotTests(GrdUnavailableAuthFactory factory) : IClassFixture<GrdUnavailableAuthFactory>
{
    [GeneratedRegex("<svg class=\"mc\"[^>]*aria-hidden=\"true\" focusable=\"false\"")]
    private static partial Regex OwlSvg();

    [GeneratedRegex(@"mascot[^""]*\.css")]
    private static partial Regex MascotCss();

    [GeneratedRegex(@"js/mascot[^""]*\.js")]
    private static partial Regex MascotScript();

    [GeneratedRegex("<button[^>]*data-mascot ")]
    private static partial Regex MascotButton();

    [Theory]
    [InlineData("/login")]
    [InlineData("/courses")]
    public async Task Mascot_is_in_the_shell_with_a_label_a_decorative_svg_and_a_menu_toggle(string path)
    {
        using var client = factory.CreateClient();
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("class=\"app-mascot\" data-mascot", html);
        Assert.Contains("aria-label=\"Bilge the owl", html);
        Assert.Matches(OwlSvg(), html);
        Assert.Contains("data-mascot-toggle", html);
        Assert.Matches(MascotCss(), html);
        Assert.Matches(MascotScript(), html);
        Assert.Single(MascotButton().Matches(html));
    }

    [Theory]
    [InlineData("/_content/Moodle.Web/js/mascot.js")]
    [InlineData("/_content/Moodle.Web/mascot.css")]
    public async Task Mascot_assets_are_served(string path)
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
    }
}
