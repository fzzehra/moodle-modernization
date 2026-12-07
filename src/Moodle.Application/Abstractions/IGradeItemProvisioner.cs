namespace Moodle.Application.Abstractions;

/// <summary>
/// YZ destekli (Claude Code). GRD'nin sunduğu ortak arayüz (WBS-5 T-GRD-03 kalem bulgusu): ödevin ana not kalemini,
/// Moodle'daki gibi ödev oluşturulurken açmak için kullanılır (<c>mod/assign/locallib.php:904</c> →
/// <c>lib.php:1011</c>). Gerçekleme GRD'dedir; çağıran (ASG) yalnızca bu arayüze bağlıdır.
/// </summary>
public interface IGradeItemProvisioner
{
    /// <summary>
    /// İdempotent: ödevin kalemi yoksa varsayılan 0–100 sınırlarla oluşturur; varsa hiçbir alanını değiştirmez
    /// (ad, sınırlar, kilit, gizlilik ve öğrenci notları korunur). Eşzamanlı çağrılar tek kalem üretir.
    /// Geçersiz girdi 422, bilinmeyen ders 404, kalem başka bir derse bağlıysa 409.
    /// GRD bağlamında açık bir transaction yokken çağrılmalıdır.
    /// </summary>
    /// <returns>Ödevin not kaleminin kimliği.</returns>
    Task<int> EnsureAssignmentItemAsync(int assignmentId, int courseId, string title, CancellationToken ct = default);

    /// <summary>
    /// Ödev oluşturma için: kalemi çağıranın açık transaction'ında, aynı fiziksel bağlantı üzerinden açar; commit ya da
    /// rollback çağıranındır, bu yüzden kalem açılamazsa ödev kaydı da geri alınır. Kurallar ve hata kodları
    /// diğer aşırı yüklemeyle aynıdır. GRD yapılandırması çağıranla aynı veritabanını (host, port, veritabanı, kullanıcı)
    /// göstermiyorsa hiçbir şey yazmadan 503 <c>grade_item_transaction_unavailable</c> verir.
    /// GRD ders kilidi bu transaction içinde alınır; çağıran aynı kilidi tutuyorsa yeniden girilir, ayrı bağlantıda beklenmez.
    /// </summary>
    Task<int> EnsureAssignmentItemAsync(int assignmentId, int courseId, string title, System.Data.Common.DbTransaction transaction,
        CancellationToken ct = default);
}
