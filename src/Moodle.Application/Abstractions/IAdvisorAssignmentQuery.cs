namespace Moodle.Application.Abstractions;

/// <summary>
/// Bir öğrencinin aktif danışmanını sorar (WBS-2 §3.3.1 "Danışman ataması", PLAN-FR-05). ADV henüz
/// yazılmadığından <c>Moodle.Infrastructure.Fakes.FakeAdvisorAssignmentQuery</c> kullanılır.
/// </summary>
public interface IAdvisorAssignmentQuery
{
    /// <returns>Aktif danışmanın kullanıcı kimliği; atanmamışsa <c>null</c>.</returns>
    Task<int?> FindActiveAdvisorIdAsync(int studentId, CancellationToken ct = default);
}
