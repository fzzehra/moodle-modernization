namespace Moodle.Application.Abstractions;

/// <summary>
/// Danışman atamalarını sorar (WBS-2 §3.3.1 "Danışman ataması", PLAN-FR-05, K4). Gerçek gerçekleme ADV atama
/// verisinden okur (<c>Moodle.Infrastructure.Advising.AdvAdvisorAssignmentQuery</c>); geliştirme sahtesi
/// <c>Moodle.Infrastructure.Fakes.FakeAdvisorAssignmentQuery</c>'dir. Yalnızca etkin (<c>Active</c>) atamalar dikkate alınır;
/// geçmiş atamalar hiçbir metotta sonuç üretmez.
/// </summary>
public interface IAdvisorAssignmentQuery
{
    /// <returns>Aktif danışmanın kullanıcı kimliği; atanmamışsa veya kimlik geçersizse (≤ 0) <c>null</c>.</returns>
    Task<int?> FindActiveAdvisorIdAsync(int studentId, CancellationToken ct = default);

    /// <summary>YZ destekli (Claude Code): danışmanın etkin atamalarındaki öğrenciler (ADV altıncı ortak sözleşmesi).</summary>
    /// <returns>Öğrenci kullanıcı kimlikleri, artan sırada ve tekrarsız; etkin ataması yoksa veya kimlik geçersizse (≤ 0) boş liste.
    /// Sayfalama yoktur: danışman başına öğrenci sayısı küçük kabul edilir.</returns>
    Task<IReadOnlyList<int>> GetAdviseeIdsAsync(int advisorId, CancellationToken ct = default);
}
