using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace Moodle.Web.Layout;

public enum MenuSection { Courses, Grades }

/// <summary>
/// YZ destekli (Claude Code): not sayfalarının adresi "courses/..." ya da "assignments/..." ile başlar; menüde yine de
/// "Grades" seçili görünür. <c>active</c> sınıfını ve <c>aria-current</c> özniteliğini NavLink koyar.
/// </summary>
public sealed class SectionNavLink : NavLink
{
    private static readonly Regex GradePages = new(
        @"^(courses/\d+/(my-grades|gradebook)|assignments/\d+/learners/\d+/grade)/?([?#]|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    [Parameter, EditorRequired] public MenuSection Section { get; set; }

    protected override bool ShouldMatch(string uriAbsolute) =>
        GradePages.IsMatch(Navigation.ToBaseRelativePath(uriAbsolute))
            ? Section == MenuSection.Grades
            : base.ShouldMatch(uriAbsolute);
}
