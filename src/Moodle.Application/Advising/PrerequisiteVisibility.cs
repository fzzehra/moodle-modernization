using Moodle.Application.Abstractions;

namespace Moodle.Application.Advising;

public sealed record VisiblePrerequisite(PrerequisiteRuleInfo Rule, CourseInfo Course);
public sealed record PrerequisiteDisclosure(IReadOnlyList<VisiblePrerequisite> Visible, bool HasHidden);

/// <summary>Projects unmet rules for the caller. The original evaluation remains the source of eligibility decisions.</summary>
public sealed class PrerequisiteVisibility(ICourseDirectory courses, IAccessPolicy access)
{
    public const string HiddenMessage =
        "This course has a prerequisite you do not have permission to view; contact your advisor.";

    public async Task<PrerequisiteDisclosure> ProjectAsync(
        int callerId, IReadOnlyList<PrerequisiteRuleInfo> rules, CancellationToken ct = default)
    {
        var visible = new List<VisiblePrerequisite>(rules.Count);
        foreach (var rule in rules)
        {
            var course = await courses.FindAsync(rule.RequiredCourseId, ct);
            if (course is not null && (course.Visible ||
                await access.HasCapabilityAsync(callerId, "course.viewhidden", ContextRef.ForCourse(course.Id), ct)))
                visible.Add(new VisiblePrerequisite(rule, course));
        }
        return new PrerequisiteDisclosure(visible, visible.Count != rules.Count);
    }
}
