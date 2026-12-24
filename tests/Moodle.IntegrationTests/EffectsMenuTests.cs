using System.Net;
using System.Text.RegularExpressions;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code). Aşama 14: "Effects" menüsü kabuk HTML'indedir (giriş yapılmamışken de), tema ve sim izi
/// düğmeleri aynı data-* öznitelikleriyle menüye taşınmıştır, mevsim betiği/stilleri ve süsler sunulur.
/// </summary>
public sealed partial class EffectsMenuTests(GrdUnavailableAuthFactory factory) : IClassFixture<GrdUnavailableAuthFactory>
{
    [GeneratedRegex(@"effects[^""]*\.css")]
    private static partial Regex EffectsCss();

    [GeneratedRegex(@"js/seasons[^""]*\.js")]
    private static partial Regex SeasonsScript();

    [GeneratedRegex("<button[^>]*data-theme-toggle")]
    private static partial Regex ThemeButton();

    [GeneratedRegex("<button[^>]*data-trail-toggle")]
    private static partial Regex TrailButton();

    [Theory]
    [InlineData("/login")]
    [InlineData("/courses")]
    public async Task Effects_menu_is_in_the_shell_with_the_existing_toggle_selectors(string path)
    {
        using var client = factory.CreateClient();
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<details class=\"app-effects\"", html);
        Assert.Contains("data-theme-toggle", html);
        Assert.Contains("data-trail-toggle", html);
        Assert.Contains("data-season-toggle", html);
        Assert.Contains("data-season-select", html);
        foreach (var value in new[] { "auto", "winter", "spring", "summer", "autumn" })
            Assert.Contains($"<option value=\"{value}\"", html);
        Assert.Contains("app-season-art", html);
        Assert.Matches(EffectsCss(), html);
        Assert.Matches(SeasonsScript(), html);
        Assert.DoesNotContain("app-theme-toggle", html);
        Assert.DoesNotContain("app-trail-toggle", html);
        // Tema düğmesi tek kalır (menü dışında ikinci düğme yok).
        Assert.Single(ThemeButton().Matches(html));
        Assert.Single(TrailButton().Matches(html));
    }

    [Theory]
    [InlineData("/_content/Moodle.Web/js/seasons.js")]
    [InlineData("/_content/Moodle.Web/effects.css")]
    public async Task Effects_assets_are_served(string path)
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
    }
}
