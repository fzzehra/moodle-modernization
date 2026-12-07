using Moodle.Application.Abstractions;

namespace Moodle.Infrastructure.Fakes;

/// <summary>Sahte gerçekleme: danışman danisman1 (kullanıcı kimliği 5), örnek veride ogrenci1/ogrenci2'ye (6, 7) atanmıştır.
/// Tüm atamalar etkindir; iki metot aynı tablodan okur, böylece gerçek gerçeklemeyle tutarlı kalır.</summary>
public sealed class FakeAdvisorAssignmentQuery : IAdvisorAssignmentQuery
{
    private static readonly IReadOnlyDictionary<int, int> Assignments = new Dictionary<int, int> { [6] = 5, [7] = 5 };

    public Task<int?> FindActiveAdvisorIdAsync(int studentId, CancellationToken ct = default) =>
        Task.FromResult(Assignments.TryGetValue(studentId, out var advisorId) ? (int?)advisorId : null);

    public Task<IReadOnlyList<int>> GetAdviseeIdsAsync(int advisorId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<int>>(advisorId <= 0
            ? []
            : Assignments.Where(a => a.Value == advisorId).Select(a => a.Key).Order().ToList());
}
