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
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    [Parameter, EditorRequired] public MenuSection Section { get; set; }

    protected override bool ShouldMatch(string uriAbsolute) =>
        IsGradePage(Navigation.ToBaseRelativePath(uriAbsolute))
            ? Section == MenuSection.Grades
            : base.ShouldMatch(uriAbsolute);

    // Sorgu ve parça yok sayılır, sondaki tek "/" ile büyük-küçük harf fark etmez.
    private static bool IsGradePage(string relativePath)
    {
        var path = relativePath.Split('?', '#')[0];
        if (path.EndsWith('/'))
        {
            path = path[..^1];
        }

        return path.ToLowerInvariant().Split('/') switch
        {
            ["courses", var course, "my-grades" or "gradebook"] => IsId(course),
            ["assignments", var assignment, "learners", var learner, "grade"] => IsId(assignment) && IsId(learner),
            _ => false,
        };
    }

    private static bool IsId(string segment) => segment.Length > 0 && segment.All(char.IsAsciiDigit);
}
