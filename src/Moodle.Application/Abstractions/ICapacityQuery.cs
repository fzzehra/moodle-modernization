namespace Moodle.Application.Abstractions;

/// <param name="MaxActiveStudents">null = sınırsız.</param>
/// <param name="ActiveStudents">Rol Student, askıda değil, tarih aralığında olan tüm kayıtlar. Bekleyen talepler sayılmaz.</param>
public sealed record CourseCapacityInfo(int CourseId, int? MaxActiveStudents, int ActiveStudents)
{
    public bool IsFull => MaxActiveStudents is { } max && ActiveStudents >= max;
    public int? Remaining => MaxActiveStudents is { } max ? Math.Max(0, max - ActiveStudents) : null;
}

/// <summary>
/// ADV (Sinem, bkz. docs/ADV-Ortak-Sozlesmeler-v3.md §5.2 — bu dosya o öneriyle birebir aynıdır): kilit
/// almadan okunan anlık kontenjan görüntüsü; gösterim, erken red ve PLAN için kullanılır. Bağlayıcı değildir:
/// bağlayıcı değer ADV servislerince kilit altında okunur ve bağlayıcı kontrolü ICourseEnrolmentCommand yapar.
/// ADV henüz yazılmadığından (ADV-BUG-04, WBS-1 §4.3.5) gerçek gerçekleme yoktur; bu arayüz
/// <see cref="Moodle.Infrastructure.Fakes.FakeCapacityQuery"/> ile karşılanır.
/// </summary>
public interface ICapacityQuery
{
    /// <returns>Ders yoksa null.</returns>
    Task<CourseCapacityInfo?> GetAsync(int courseId, CancellationToken ct = default);

    /// <summary>Bilinmeyen dersler sonuçta yer almaz.</summary>
    Task<IReadOnlyList<CourseCapacityInfo>> GetAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default);
}
