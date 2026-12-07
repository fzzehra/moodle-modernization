namespace Moodle.Application.Abstractions;

public sealed record AssignmentInfo(
    int Id,
    int CourseId,
    string Title,
    DateTimeOffset? OpensAt,
    DateTimeOffset? DueAt,
    DateTimeOffset? CutoffAt,
    bool RequiresConfirmation);

/// <summary>Ödev bilgisini diğer modüllere (GRD) sunar. Gerçek gerçekleme ASG modülündedir (Aslı Ceren).</summary>
public interface IAssignmentQuery
{
    /// <returns>Ödev yoksa <c>null</c>.</returns>
    Task<AssignmentInfo?> FindAsync(int assignmentId, CancellationToken ct = default);

    /// <summary>Öğrenci ödevi göndermiş mi (taslak sayılmaz)?</summary>
    Task<bool> HasSubmittedAsync(int assignmentId, int learnerId, CancellationToken ct = default);

    /// <summary><see cref="ListAsync"/> çağrısında bir sayfada istenebilecek en fazla ödev.</summary>
    const int MaxListLimit = 1000;

    /// <summary>
    /// Tüm derslerdeki ödevleri kimliğe göre artan sırada, keyset sayfalamayla listeler. YZ destekli (Claude Code);
    /// GRD not kalemi tamamlaması (T-GRD-03) için eklendi.
    /// Sonuç, kimliği <paramref name="afterId"/>'den büyük en fazla <paramref name="limit"/> ödevdir. Sonraki sayfa için
    /// son ödevin kimliği verilir; boş liste başka ödev olmadığını gösterir. Yetki denetimi yapmaz (modüller arası okuma).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="afterId"/> negatifse veya <paramref name="limit"/>
    /// 1–<see cref="MaxListLimit"/> aralığında değilse.</exception>
    Task<IReadOnlyList<AssignmentInfo>> ListAsync(int afterId, int limit, CancellationToken ct = default);
}
