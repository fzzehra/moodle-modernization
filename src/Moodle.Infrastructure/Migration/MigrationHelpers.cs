#pragma warning disable EF1002 // tablo/sütun adları sabit, kullanıcı girdisi değil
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

    /// <summary>Moodle id'leri elle verildiği için identity sayacı en büyük id'nin altında kalmasın (aksi halde sonraki INSERT çakışır).</summary>
    public static Task ResetSequenceAsync(DbContext db, string table, string column, CancellationToken ct) =>
        db.Database.ExecuteSqlRawAsync($"""
            SELECT setval(seq, GREATEST(COALESCE(pg_sequence_last_value(seq), 0), (SELECT COALESCE(MAX("{column}"), 0) FROM {table})))
            FROM (SELECT pg_get_serial_sequence('{table}', '{column}')::regclass AS seq) s
            WHERE seq IS NOT NULL
            """, ct);
}
