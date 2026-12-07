using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Infrastructure.Courses;
using Npgsql;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code): <see cref="IStudentCapacityGate"/>; kilit yalnızca <see cref="AdvDbContext"/> bağlantısında alınır (K1).
/// Danışma kilidi yalnızca aynı veritabanında anlamlıdır: ADV ve CRS bağlantı dizeleri (ADV_CONNECTION_STRING /
/// CRS_CONNECTION_STRING, yoksa ConnectionStrings__Default) aynı sunucu, port ve veritabanını göstermelidir; aksi halde
/// hiçbir yazım yapılmadan hata verilir. Yapılandırma eksikse K6 davranışı geçerlidir (hata bağlantı açılışında).
/// </summary>
public sealed class AdvStudentCapacityGate(AdvDbContext db, CrsDbContext crs) : IStudentCapacityGate
{
    public const string DifferentDatabaseMessage =
        "K1: ADV ve CRS bağlantıları aynı PostgreSQL veritabanını göstermelidir (ADV_CONNECTION_STRING ve CRS_CONNECTION_STRING).";

    public async Task<T> RunAsync<T>(int courseId, Func<int?, Task<T>> write, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(write);
        EnsureSameDatabase(db.Database.GetConnectionString(), crs.Database.GetConnectionString());
        // Çağıran ADV transaction'ı açtıysa ona katılır; danışma kilidi aynı oturumda yeniden girilebilir.
        await using var owned = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        // U-8: K1 → ders yaşam döngüsü kilidi. Süren bir silme commit/rollback olana kadar beklenir; ADV bağlantısı kopsa
        // bile kilit CRS transaction'ındadır. Dersin varlığını ve silme durumunu yazım kendi sırasıyla kilit altında okur
        // (CRS komutu ders satırı + silme işi; CRS elle kayıt ders satırı), böylece mevcut hata öncelikleri değişmez.
        await AdvCourseLifecycleLock.AcquireForWriteAsync(db, crs, [courseId], ct);
        var max = await db.CourseCapacities.AsNoTracking()
            .Where(x => x.CourseId == courseId).Select(x => x.MaxActiveStudents).SingleOrDefaultAsync(ct);
        var result = await write(max);
        if (owned is not null) await owned.CommitAsync(CancellationToken.None);
        return result;
    }

    /// <summary>Hata mesajı yapılandırma değeri içermez.</summary>
    internal static void EnsureSameDatabase(string? adv, string? crs)
    {
        if (string.IsNullOrWhiteSpace(adv) || string.IsNullOrWhiteSpace(crs))
            return; // Yapılandırılmamış bağlam: K6 kesicisi ilk bağlantıda anlaşılır hatayı verir.
        NpgsqlConnectionStringBuilder a, c;
        try
        {
            a = new NpgsqlConnectionStringBuilder(adv);
            c = new NpgsqlConnectionStringBuilder(crs);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException(DifferentDatabaseMessage); // Ayrıştırıcı hatası değer içerebilir.
        }
        if (!string.Equals(a.Host, c.Host, StringComparison.OrdinalIgnoreCase) || a.Port != c.Port
            || !string.Equals(a.Database, c.Database, StringComparison.Ordinal))
            throw new InvalidOperationException(DifferentDatabaseMessage);
    }
}
