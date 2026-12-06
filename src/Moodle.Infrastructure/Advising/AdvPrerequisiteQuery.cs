using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code): gerçek <see cref="IPrerequisiteQuery"/> (sözleşme §5.1). Salt okunur, yetki kontrolü yapmaz.
/// Bir ön şart, (öğrenci, gerekli ders) için <see cref="CompletedCourse"/> kaydı varsa sağlanmıştır; GRD'ye bağımlılık yoktur.
/// Yalnızca doğrudan kurallar değerlendirilir. Dersin varlığı CRS'den okunur.
/// </summary>
public sealed class AdvPrerequisiteQuery(AdvDbContext adv, CrsDbContext crs) : IPrerequisiteQuery
{
    public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(int courseId, CancellationToken ct = default) =>
        ListRulesAsync([courseId], ct);

    public async Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(courseIds);
        var ids = courseIds.Distinct().ToArray();
        return await adv.PrerequisiteRules.AsNoTracking().Where(r => ids.Contains(r.CourseId))
            .OrderBy(r => r.CourseId).ThenBy(r => r.Id).Select(r => ToInfo(r)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CompletedCourseInfo>> ListCompletedCoursesAsync(int studentUserId, CancellationToken ct = default)
    {
        RequireStudent(studentUserId);
        return await adv.CompletedCourses.AsNoTracking().Where(c => c.StudentUserId == studentUserId)
            .OrderBy(c => c.CourseId)
            .Select(c => new CompletedCourseInfo(c.StudentUserId, c.CourseId, c.CompletedAt, c.Source)).ToListAsync(ct);
    }

    public async Task<PrerequisiteEvaluation> EvaluateAsync(int studentUserId, int courseId, CancellationToken ct = default) =>
        (await EvaluateAsync(studentUserId, [courseId], ct)).Single();

    public async Task<IReadOnlyList<PrerequisiteEvaluation>> EvaluateAsync(
        int studentUserId, IReadOnlyCollection<int> courseIds, CancellationToken ct = default)
    {
        RequireStudent(studentUserId);
        ArgumentNullException.ThrowIfNull(courseIds);
        var ids = courseIds.Distinct().ToArray();
        var existing = (await crs.Courses.AsNoTracking().Where(c => ids.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct)).ToHashSet();
        var rules = await ListRulesAsync(existing, ct);
        var required = rules.Select(r => r.RequiredCourseId).Distinct().ToArray();
        var completed = (await adv.CompletedCourses.AsNoTracking()
            .Where(c => c.StudentUserId == studentUserId && required.Contains(c.CourseId))
            .Select(c => c.CourseId).ToListAsync(ct)).ToHashSet();

        return ids.Select(id =>
        {
            if (!existing.Contains(id))
                return new PrerequisiteEvaluation(studentUserId, id, PrerequisiteEvaluationStatus.CourseNotFound, [], []);
            var unmet = rules.Where(r => r.CourseId == id && !completed.Contains(r.RequiredCourseId)).ToList();
            return new PrerequisiteEvaluation(studentUserId, id, PrerequisiteEvaluationStatus.Evaluated,
                unmet.Where(r => r.Kind == PrerequisiteKind.Hard).ToList(), unmet.Where(r => r.Kind == PrerequisiteKind.Soft).ToList());
        }).ToList();
    }

    private static void RequireStudent(int studentUserId)
    {
        if (studentUserId <= 0)
            throw AppException.Validation("invalid_user", "Geçersiz kullanıcı.");
    }

    private static PrerequisiteRuleInfo ToInfo(PrerequisiteRule r) => new(r.Id, r.CourseId, r.RequiredCourseId, r.Kind, r.Note, r.Version);
}
