using Moodle.Application.Errors;

namespace Moodle.Application.Files;

/// <summary>Çöp ve geri yükleme için saf kurallar (WBS-4 §6). Veritabanına bağlı değildir.</summary>
public static class FileTrashRules
{
    /// <summary>Taslak alanının çöpü yoktur; taslaktan silinen dosya geri alınmaz.</summary>
    public static bool HasTrash(FileArea area) => !(area.Component == "user" && area.Area == "draft");

    /// <summary>Kaydın kalıcı silinmeye aday olacağı an (<see cref="FileRetentionRules.IsTrashExpired"/> ile aynı sınır).</summary>
    public static DateTimeOffset PurgeAt(DateTimeOffset deletedAt, int trashRetentionHours) =>
        deletedAt + TimeSpan.FromHours(trashRetentionHours);

    /// <summary>Geri yüklenebilir mi: çöpte ve süresi dolmamış (sınır anında dolmuş sayılır).</summary>
    public static bool IsRestorable(DateTimeOffset? deletedAt, int trashRetentionHours, DateTimeOffset now) =>
        deletedAt is { } at && !FileRetentionRules.IsTrashExpired(at, trashRetentionHours, now);

    /// <summary>
    /// Geri yüklemede kullanılacak ad. Yeni ad verilmezse eski ad; verilirse dosya adı kurallarına
    /// (<see cref="UploadValidation.Name"/>) uymalı ve uzantı değişmemelidir (MIME türü yüklemede içerikten belirlendi).
    /// Klasör kaydı (<c>"."</c>) yeniden adlandırılamaz.
    /// </summary>
    public static string RestoreName(string originalName, string? requestedName)
    {
        if (requestedName is null || requestedName == originalName) return originalName;
        if (originalName == ".")
            throw new AppException("invalid_name", "A folder entry cannot be restored with a new name.", 400);
        UploadValidation.Name(requestedName, "/");
        if (!string.Equals(Path.GetExtension(requestedName), Path.GetExtension(originalName), StringComparison.OrdinalIgnoreCase))
            throw new AppException("invalid_name", "The extension of a restored file cannot be changed.", 400);
        return requestedName;
    }

    /// <summary>WBS-2 §3.6.4: kayıt hâlâ çöpte ama bekleme süresi dolmuş (temizlik henüz silmemiş).</summary>
    public static AppException Expired() =>
        new("restore_expired", "The restore period has expired.", 410);

    public static AppException NameConflict(string name) =>
        AppException.Conflict("file_name_conflict", $"An active file named \"{name}\" exists; give a new name to restore.");
}
