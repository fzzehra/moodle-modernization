namespace Moodle.Application.Files;

/// <summary>Çöpteki bir kayıt (WBS-2 §3.6.4). <see cref="SuggestedName"/> yalnızca ad çakışması varken doludur.</summary>
public sealed record TrashedFile(
    long FileId,
    string Name,
    string Path,
    long SizeBytes,
    string MimeType,
    DateTimeOffset DeletedAt,
    DateTimeOffset PurgeAt,
    bool NameTaken,
    string? SuggestedName);

/// <summary>
/// Çöp kutusu ve geri yükleme (WBS-4 §6; WBS-2 §3.6.4, Y sınıfı, öncelik C). Silme (FILE-FR-05) kaydı çöpe taşır; çöp bekleme süresi
/// (<c>TrashRetentionHours</c>) dolmadan bu servisle geri alınabilir. Yetki <see cref="IFilePolicy.CanWriteAsync"/>
/// ile denetlenir; yetkisiz veya olmayan kayıt "bulunamadı" (404) sayılır (FILE-BR-11). Yetkili kullanıcı için
/// süresi dolmuş ama henüz temizlenmemiş kayıt <c>410 restore_expired</c> döner.
/// Taslak alanının çöpü yoktur (taslaktan silinen dosya geri alınmaz).
/// </summary>
public interface IFileTrashService
{
    /// <summary>Alanın süresi dolmamış çöp kayıtları, en son silinen önce.</summary>
    Task<IReadOnlyList<TrashedFile>> ListTrashAsync(int userId, FileArea area, CancellationToken ct = default);

    /// <summary>
    /// Kaydı aynı alana ve yola geri yükler. Aynı adda etkin bir kayıt varsa <c>409 file_name_conflict</c>;
    /// <paramref name="newName"/> verilirse kayıt o adla (aynı uzantı) geri gelir.
    /// </summary>
    Task<FileMeta> RestoreAsync(int userId, long fileId, string? newName = null, CancellationToken ct = default);
}
