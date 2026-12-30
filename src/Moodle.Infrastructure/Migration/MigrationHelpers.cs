using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace Moodle.Infrastructure.DataMigration;

/// <summary>AUTH/CRS adımlarının ortak yardımcıları. Moodle sütun türleri (int/smallint/bigint) için dayanıklı okuma.</summary>
internal static class MigrationHelpers
{
    public static long L(this DbDataReader r, int i) => Convert.ToInt64(r.GetValue(i), System.Globalization.CultureInfo.InvariantCulture);

    public static long? LN(this DbDataReader r, int i) => r.IsDBNull(i) ? null : r.L(i);

    public static string S(this DbDataReader r, int i) => r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i)) ?? "";

    /// <summary>Moodle'da 0 "yok" demektir; geçerli bir Unix saniyesi ise zaman döner.</summary>
    public static DateTimeOffset? Time(long unixSeconds) =>
        unixSeconds > 0 && unixSeconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds()
            ? DateTimeOffset.FromUnixTimeSeconds(unixSeconds)
            : null;

    public static bool FitsInt(long id) => id is > 0 and <= int.MaxValue;

    /// <summary>
    /// Moodle id'leri elle verildiği için identity sayacı en büyük id'nin altında kalmasın (aksi halde sonraki INSERT çakışır).
    /// Tablo ve sütun adı ile en büyük id parametre olarak gider; SQL metnine değer eklenmez.
    /// </summary>
    public static async Task ResetSequenceAsync(DbContext db, string table, string column, IQueryable<int> ids, CancellationToken ct)
    {
        long maxId = await ids.MaxAsync(id => (int?)id, ct) ?? 0;
        await db.Database.ExecuteSqlAsync($"""
            SELECT setval(seq, GREATEST(COALESCE(pg_sequence_last_value(seq), 0), {maxId}))
            FROM (SELECT pg_get_serial_sequence({table}, {column})::regclass AS seq) s
            WHERE seq IS NOT NULL
            """, ct);
    }
}
