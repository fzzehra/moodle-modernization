using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;

namespace Moodle.Infrastructure.Advising;

/// <summary>YZ destekli (Claude Code): gerçek <see cref="IAdvisorAssignmentQuery"/>; danışman atamaları ADV atama verisinden (K4).
/// Kısmi benzersiz indeks öğrenci başına en fazla bir etkin atama garanti eder; danışmanın öğrencileri
/// <c>(AdvisorUserId, Active)</c> indeksinden okunur.</summary>
public sealed class AdvAdvisorAssignmentQuery(AdvDbContext adv) : IAdvisorAssignmentQuery
{
    public Task<int?> FindActiveAdvisorIdAsync(int studentId, CancellationToken ct = default) =>
        studentId <= 0
            ? Task.FromResult<int?>(null)
            : adv.AdvisorAssignments.AsNoTracking().Where(a => a.StudentUserId == studentId && a.Active)
                .Select(a => (int?)a.AdvisorUserId).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<int>> GetAdviseeIdsAsync(int advisorId, CancellationToken ct = default)
    {
        if (advisorId <= 0)
            return [];
        return await adv.AdvisorAssignments.AsNoTracking().Where(a => a.AdvisorUserId == advisorId && a.Active)
            .Select(a => a.StudentUserId).Distinct().OrderBy(id => id).ToListAsync(ct);
    }
}
