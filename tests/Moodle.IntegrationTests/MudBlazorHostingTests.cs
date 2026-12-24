using System.Net;
using System.Text.RegularExpressions;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): gerçek sunucu MudBlazor betiğini, tema stillerini ve yerel yazı tiplerini sunar.
/// Sıra: MudBlazor (alt katman), app.css, theme.css.
/// </summary>
public sealed partial class MudBlazorHostingTests(CrsUnavailableAuthFactory factory) : IClassFixture<CrsUnavailableAuthFactory>
{
    [GeneratedRegex("<link rel=\"stylesheet\" href=\"([^\"]*)\"")]
    private static partial Regex StyleLink();

    [GeneratedRegex("<script src=\"([^\"]*_content/MudBlazor/[^\"]*)\"")]
    private static partial Regex MudBlazorScript();

    [Fact]
    public async Task Shell_serves_theme_styles_in_order_with_script_and_local_fonts()
    {
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync("/courses");
        Assert.Contains("<html lang=\"en\" data-theme=\"dark\">", html);

        var styles = StyleLink().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();
        var order = new[] { "mud-layer", "/app", "theme" }.Select(name => styles.FindIndex(s => s.Contains(name))).ToList();
        Assert.True(order[0] >= 0 && order[0] < order[1] && order[1] < order[2], string.Join(", ", styles));

        var script = MudBlazorScript().Match(html);
        Assert.True(script.Success);
        foreach (var asset in styles.Concat([
            WebUtility.HtmlDecode(script.Groups[1].Value),
            "/_content/MudBlazor/MudBlazor.min.css",
            "/_content/Moodle.Web/fonts/fraunces-latin.woff2",
            "/_content/Moodle.Web/fonts/fraunces-latin-ext.woff2",
            "/_content/Moodle.Web/fonts/red-hat-mono-latin-ext.woff2"]))
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(asset)).StatusCode);
    }
}
