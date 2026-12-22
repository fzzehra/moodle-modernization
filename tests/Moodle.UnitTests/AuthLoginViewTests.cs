using System.Net;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Web.Auth;
using Moodle.Web.Pages;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): giriş ve parola değiştirme sayfalarının görünümü. Kimlikler, başlıklar, düğme metinleri ve
/// uyarı rolleri değişmez; tasarımdaki çalışmayan öğeler (hatırla, parolamı unuttum, SSO, göz düğmesi) bulunmaz.
/// </summary>
public sealed class AuthLoginViewTests
{
    private static BunitContext Context()
    {
        var handler = new CrsWebHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent)));
        var context = new BunitContext();
        context.Services.AddSingleton(new AuthApiClient(new HttpClient(handler) { BaseAddress = new("http://localhost/") }));
        return context;
    }

    [Fact]
    public void AUTH_FR_01_Login_keeps_its_fields_heading_and_single_submit_button()
    {
        using var context = Context();
        var page = context.Render<Login>();

        Assert.Equal("Log in", Assert.Single(page.FindAll("h1")).TextContent);
        Assert.Equal("Username", page.Find("label[for=username]").TextContent);
        Assert.Equal("Password", page.Find("label[for=password]").TextContent);
        Assert.Equal("password", page.Find("#password").GetAttribute("type"));
        Assert.Equal("Log in", Assert.Single(page.FindAll("button")).TextContent.Trim());
        Assert.Equal("submit", page.Find("button").GetAttribute("type"));
        Assert.Empty(page.FindAll("a.app-login")); // menüdeki bağlantı sınıfı yalnız menüye aittir
    }

    [Fact]
    public void AUTH_FR_01_Login_has_no_decorative_controls_that_do_nothing()
    {
        using var context = Context();
        var text = context.Render<Login>().Markup;

        foreach (var removed in new[] { "Remember me", "Forgot password", "SSO", "NetID", "Northbridge", "Student Portal", "Help", "Privacy", "GPA", "advisor" })
            Assert.DoesNotContain(removed, text, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(context.Render<Login>().FindAll("input[type=checkbox]"));
    }

    [Fact]
    public void AUTH_FR_01_Login_feature_boxes_are_plain_text_and_not_in_the_tab_order()
    {
        using var context = Context();
        var features = context.Render<Login>().FindAll("[data-testid=login-features] li");

        Assert.Equal(
            ["Browse and enrol", "Deadlines and uploads", "Your grades per course", "Recommended courses"],
            features.Select(li => li.QuerySelector("b")!.TextContent));
        Assert.All(features, li => Assert.Empty(li.QuerySelectorAll("a,button,input,[tabindex]")));
    }

    [Fact]
    public void AUTH_FR_09_Change_password_is_a_card_with_status_message_and_all_fields()
    {
        using var context = Context();
        var nav = context.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        nav.NavigateTo("/change-password?required=true");
        var page = context.Render<ChangePassword>();

        Assert.NotNull(page.Find(".app-login-page > section.app-login-card"));
        Assert.Equal("Change password", Assert.Single(page.FindAll("h1")).TextContent);
        Assert.Contains("You need to change your password to continue.", page.Find("[role=status]").TextContent);
        foreach (var id in new[] { "current-password", "new-password", "confirm-password" })
            Assert.Equal("password", page.Find("#" + id).GetAttribute("type"));
        Assert.Equal("Change password", page.Find("button[type=submit]").TextContent.Trim());
        Assert.Empty(page.FindAll(".app-login-features"));
    }
}
