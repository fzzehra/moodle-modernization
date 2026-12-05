namespace Moodle.Application.DataMigration;

/// <summary>
/// migration_id_map: (entity, moodle_id) → new_id. Moodle id'leri korunsa bile her aktarılan satır buraya yazılır;
/// böylece yeni id alan varlıklar (ör. dosya) ve WBS-5 doğrulaması aynı tabloyu kullanır.
/// </summary>
public interface IIdMap
{
    Task<long?> FindAsync(string entity, long moodleId, CancellationToken ct);

    /// <summary>Eşlemeyi ekler ya da günceller.</summary>
    Task SetAsync(string entity, long moodleId, long newId, CancellationToken ct);

    /// <summary>Tabloda hiç satır var mı? (Boş hedef koruması için.)</summary>
    Task<bool> AnyAsync(CancellationToken ct);
}

/// <summary>Hedefte aktarım dışı (ör. örnek) veri var mı? Boş değilse ve eşleme tablosu boşsa araç başlamaz.</summary>
public interface ITargetDataProbe
{
    Task<bool> HasDataAsync(CancellationToken ct);
}
