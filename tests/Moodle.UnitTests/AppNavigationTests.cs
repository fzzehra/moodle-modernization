using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Web.Layout;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): üst menü. "File settings" yalnız SiteAdmin rolüne görünür; kullanıcı adı, parola
/// değiştirme ve çıkış sağdaki hesap menüsündedir; oturum yoksa yalnız "Log in" görünür.
/// </summary>
public sealed class AppNavigationTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("Manager", false)]
    [InlineData("SiteAdmin", true)]
    public void File_settings_link_is_shown_only_to_site_admins(string? role, bool visible)
    {
        using var context = new BunitContext();
        var auth = context.AddAuthorization();
        auth.SetAuthorized("ogrenci1");
        if (role is not null) auth.SetRoles(role);

        var nav = context.Render<NavMenu>();

        Assert.Equal(visible, nav.FindAll("a[href='admin/files']").Count == 1);
        Assert.Contains("Courses", nav.Markup);
        Assert.DoesNotContain("Assignments (choose course)", nav.Markup);
        Assert.DoesNotContain("Log out", nav.Markup); // hesap menüsüne taşındı
    }

    [Theory]
    [InlineData("courses/7/my-grades", "Grades")]
    [InlineData("courses/7/gradebook", "Grades")]
    [InlineData("courses/7/gradebook?cursor=5", "Grades")]
    [InlineData("assignments/10/learners/3/grade?courseId=7", "Grades")]
    [InlineData("courses/7/my-grades/", "Grades")]
    [InlineData("Courses/7/GradeBook", "Grades")]
    [InlineData("COURSES/7/MY-GRADES/?x=1", "Grades")]
    [InlineData("assignments/10/learners/3/grade/", "Grades")]
    [InlineData("Assignments/10/Learners/3/Grade#score", "Grades")]
    [InlineData("courses/x/gradebook", "Courses")]
    [InlineData("courses/7/gradebook/extra", "Courses")]
    [InlineData("courses/7/gradebook//", "Courses")]
    [InlineData("grades", "Grades")]
    [InlineData("courses", "Courses")]
    [InlineData("courses/7", "Courses")]
    [InlineData("courses/7/assignments", "Courses")]
    [InlineData("courses/7/files", "Courses")]
    [InlineData("assignments/10/submissions", null)]
    [InlineData("plan", "My plan")]
    public void Grade_pages_select_Grades_and_other_pages_keep_their_menu_item(string path, string? selected)
    {
        using var context = new BunitContext();
        context.AddAuthorization().SetAuthorized("ogrenci1");
        context.Services.GetRequiredService<NavigationManager>().NavigateTo(path);

        var nav = context.Render<NavMenu>();

        string[] expected = selected is null ? [] : [selected];
        Assert.Equal(expected, nav.FindAll("a.active").Select(a => a.TextContent));
        Assert.Equal(expected, nav.FindAll("a[aria-current=page]").Select(a => a.TextContent));
    }

    [Fact]
    public void Account_menu_shows_user_name_with_change_password_and_log_out()
    {
        using var context = new BunitContext();
        context.AddAuthorization().SetAuthorized("ogrenci1");

        var menu = context.Render<AccountMenu>();

        Assert.Equal("ogrenci1", menu.Find("details.app-account summary .app-user").TextContent);
        Assert.Equal("O", menu.Find(".app-avatar").TextContent);
        Assert.NotNull(menu.Find(".app-account-menu a[href='change-password']"));
        Assert.Equal("Log out", menu.Find(".app-account-menu a[href='/logout']").TextContent);
        Assert.Empty(menu.FindAll("a.app-login"));
    }

    [Fact]
    public void Account_menu_shows_log_in_when_signed_out()
    {
        using var context = new BunitContext();
        context.AddAuthorization();

        var menu = context.Render<AccountMenu>();

        Assert.Equal("Log in", menu.Find("a.app-login").TextContent);
        Assert.Empty(menu.FindAll("details.app-account"));
    }
}
