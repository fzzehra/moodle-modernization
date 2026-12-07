using Microsoft.EntityFrameworkCore;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code): K1 ders başına ADV kontenjan kilidi (docs/ADV-Ortak-Sozlesmeler-v3.md §6).
/// <c>pg_advisory_xact_lock(0x41445643 'ADVC', courseId)</c>; transaction bitince kendiliğinden bırakılır ve
/// kontenjan satırının var olmasını gerektirmez.
/// Tek sahip kuralı: bu kilit YALNIZCA <see cref="AdvDbContext"/> bağlantısında, bu yardımcıyla alınır. CRS
/// (<c>ICourseEnrolmentCommand</c> dahil) bu anahtarı asla istemez; aynı istek içinde ikinci bir bağlantıda aynı
/// kilidi beklemek PostgreSQL'in göremediği bir kendi kendini kilitleme olur.
/// </summary>
public static class AdvCourseCapacityLock
{
    public const int Namespace = 0x41445643;

    /// <exception cref="InvalidOperationException">Açık bir transaction yoksa: xact kilidi otomatik commit'te
    /// komut biter bitmez bırakılır ve hiçbir şeyi korumaz.</exception>
    public static async Task AcquireAsync(AdvDbContext db, int courseId, CancellationToken ct)
    {
        RequireTransaction(db, courseId);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Namespace}, {courseId})", ct);
    }

    internal static Task<bool> TryAcquireAsync(AdvDbContext db, int courseId, CancellationToken ct)
    {
        RequireTransaction(db, courseId);
        return db.Database.SqlQuery<bool>($"""
            SELECT pg_try_advisory_xact_lock({Namespace}, {courseId}) AS "Value"
            """).SingleAsync(ct);
    }

    private static void RequireTransaction(AdvDbContext db, int courseId)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(courseId);
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("ADV kontenjan kilidi açık bir ADV transaction'ı içinde alınmalıdır.");
    }
}
