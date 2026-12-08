using Microsoft.EntityFrameworkCore;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code): U-8 protokolünün 1. katmanı, ön koşul grafiği kilidi (sözleşme §6,
/// <c>pg_advisory_xact_lock(0x41445647 'ADVG', 0)</c>). Derslerden bağımsız tek anahtardır; yalnızca ön koşul yönetim
/// servisinin grafik yazımları alır ve bütün K1 ve yaşam döngüsü kilitlerinden ÖNCE alınır. Ders silme ve silme temizliği
/// yalnızca kenar kaldırdığı için bu kilidi almaz. Yalnızca <see cref="AdvDbContext"/> bağlantısında alınır.
/// </summary>
public static class AdvPrerequisiteGraphLock
{
    public const int Namespace = 0x41445647;
    public const int Key = 0;

    /// <exception cref="InvalidOperationException">Açık bir ADV transaction'ı yoksa.</exception>
    public static Task AcquireAsync(AdvDbContext db, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Ön koşul grafiği kilidi açık bir ADV transaction'ı içinde alınmalıdır.");
        return db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Namespace}, {Key})", ct);
    }
}
