using System.Data.Common;

namespace Moodle.Application.DataMigration;

/// <summary>
/// Adımın dışarıya erişimi: Moodle kaynağı (yalnızca okuma), kimlik eşleme tablosu ve deneme modu.
/// Hedef DbContext'leri her adım kendi modülünden <see cref="Services"/> ile alır.
/// </summary>
/// <param name="Source">Moodle veritabanına açık, salt okunur kullanılacak bağlantı.</param>
/// <param name="IdMap">migration_id_map erişimi. Deneme modunda yazmalar kalıcı olmaz.</param>
/// <param name="DryRun">Doğruysa adım hedefe yazmaz, yalnızca sayar.</param>
/// <param name="Services">Hedef tarafı servisleri (DbContext vb.).</param>
public sealed record MigrationContext(
    DbConnection Source,
    IIdMap IdMap,
    bool DryRun,
    IServiceProvider Services);
