using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;

namespace Moodle.Infrastructure.Advising;

/// <summary>YZ destekli (Claude Code): gerçek <see cref="IAdvisorAssignmentQuery"/>; öğrencinin etkin danışmanı ADV atama verisinden (K4).
/// Kısmi benzersiz indeks öğrenci başına en fazla bir etkin atama garanti eder. Arayüz değiştirilmedi.</summary>
public sealed class AdvAdvisorAssignmentQuery(AdvDbContext adv) : IAdvisorAssignmentQuery
{
    public Task<int?> FindActiveAdvisorIdAsync(int studentId, CancellationToken ct = default) =>
        studentId <= 0
            ? Task.FromResult<int?>(null)
            : adv.AdvisorAssignments.AsNoTracking().Where(a => a.StudentUserId == studentId && a.Active)
                .Select(a => (int?)a.AdvisorUserId).SingleOrDefaultAsync(ct);
}
