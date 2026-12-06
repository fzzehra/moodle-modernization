using System.Buffers.Binary;
using Microsoft.EntityFrameworkCore;
using Moodle.Application.Errors;
using Moodle.Application.Files;
using Moodle.Domain.Files;
using Npgsql;

namespace Moodle.Infrastructure.Files;

/// <summary>
/// Çöp kutusu ve geri yükleme (WBS-4 §6; WBS-2 §3.6.4, Y sınıfı, öncelik C). Moodle'da çöpteki dosyayı kullanıcının geri alacağı bir yol
/// yoktu (<c>trash_file_system</c> yalnızca aynı içerik yeniden yüklenince diski kurtarır); yeni sistemde silme
/// <see cref="FileEntry.DeletedAt"/> ile çöpe taşır ve kayıt bekleme süresi boyunca buradan geri alınır.
/// <para>Eşzamanlılık: kayıt satırı <c>FOR UPDATE</c> ile kilitlenir (temizliğin <c>DELETE</c>'i ve ikinci bir geri
/// yükleme bekler, sonra koşulu yeniden değerlendirir); içerik için yükleme/silme/temizlikle aynı
/// <c>pg_advisory_xact_lock</c> anahtarı alınır ve <c>file_blob.OrphanedAt</c> temizlenir (FILE-BUG-04 deseni).
/// Etkin kayıtlarda (alan, yol, ad) benzersiz dizini (<c>DeletedAt IS NULL</c>) son korumadır: yarışta 409 döner.</para>
/// </summary>
public sealed class FileTrashService(FilesDbContext db, IFilePolicyRegistry policies, TimeProvider clock, FileService files)
    : IFileTrashService
{
    public async Task<IReadOnlyList<TrashedFile>> ListTrashAsync(int userId, FileArea area, CancellationToken ct = default)
    {
        if (!FileTrashRules.HasTrash(area) || !await CanWriteAsync(userId, area, ct)) throw AppException.NotFound();
        var settings = await db.Settings.AsNoTracking().SingleAsync(ct);
        var cutoff = FileRetentionRules.Cutoff(clock.GetUtcNow(), settings.TrashRetentionHours);

        var inArea = db.Entries.AsNoTracking().Where(e => e.ContextId == area.ContextId && e.Component == area.Component
            && e.Area == area.Area && e.ItemId == area.ItemId);
        var trashed = await inArea.Where(e => e.DeletedAt != null && e.DeletedAt > cutoff)
            .OrderByDescending(e => e.DeletedAt).ThenByDescending(e => e.Id).ToListAsync(ct);
        var active = (await inArea.Where(e => e.DeletedAt == null).Select(e => new { e.Path, e.Name }).ToListAsync(ct))
            .GroupBy(e => e.Path).ToDictionary(g => g.Key, g => g.Select(e => e.Name).ToHashSet(StringComparer.Ordinal));

        return trashed.Select(e =>
        {
            var taken = active.TryGetValue(e.Path, out var names) && names.Contains(e.Name);
            var suggested = taken && !e.IsDirectory ? UploadValidation.UniqueName(e.Name, names!) : null;
            return new TrashedFile(e.Id, e.Name, e.Path, e.SizeBytes, e.MimeType, e.DeletedAt!.Value,
                FileTrashRules.PurgeAt(e.DeletedAt.Value, settings.TrashRetentionHours), taken, suggested);
        }).ToList();
    }

    public async Task<FileMeta> RestoreAsync(int userId, long fileId, string? newName = null, CancellationToken ct = default)
    {
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(ct) : null;

        // Satır kilidi: temizlik (PurgeExpiredTrash) ve eşzamanlı ikinci geri yükleme bu işlem bitene kadar bekler.
        var entry = await db.Entries
            .FromSql($"SELECT * FROM file_entry WHERE \"Id\" = {fileId} AND \"DeletedAt\" IS NOT NULL FOR UPDATE")
            .SingleOrDefaultAsync(ct) ?? throw AppException.NotFound();
        var area = new FileArea(entry.ContextId, entry.Component, entry.Area, entry.ItemId);
        if (!FileTrashRules.HasTrash(area) || !await CanWriteAsync(userId, area, ct)) throw AppException.NotFound();

        var settings = await db.Settings.AsNoTracking().SingleAsync(ct);
        var now = clock.GetUtcNow();
        if (!FileTrashRules.IsRestorable(entry.DeletedAt, settings.TrashRetentionHours, now)) throw FileTrashRules.Expired();

        var name = FileTrashRules.RestoreName(entry.Name, newName);
        var nameTaken = await db.Entries.AnyAsync(e => e.ContextId == entry.ContextId && e.Component == entry.Component
            && e.Area == entry.Area && e.ItemId == entry.ItemId && e.Path == entry.Path && e.Name == name
            && e.DeletedAt == null, ct);
        if (nameTaken) throw FileTrashRules.NameConflict(name);

        // FILE-FR-09, BR-10: özel dosya geri gelince kotaya yeniden sayılır; kota aşılıyorsa geri yükleme reddedilir.
        if (entry.Component == "user" && entry.OwnerUserId is { } owner)
        {
            var (used, limit) = await files.GetQuotaAsync(owner, ct);
            if (limit > 0 && used + entry.SizeBytes > limit)
                throw AppException.Validation("quota_exceeded", "Kullanıcı kotası aşıldı.");
        }

        // İçerik: yükleme/silme/temizlikle aynı anahtar. Kayıt çöpteyken temizlik içeriği silmez (çöpteki kayıt da
        // kullanım sayılır), yine de satır yoksa kayıt bozuk demektir ve geri yükleme yapılmaz.
        var key = BinaryPrimitives.ReadInt64BigEndian(Convert.FromHexString(entry.ContentHash));
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({key})", ct);
        var blob = await db.Blobs.FromSql($"SELECT * FROM file_blob WHERE \"ContentHash\" = {entry.ContentHash} FOR UPDATE")
            .SingleOrDefaultAsync(ct) ?? throw AppException.NotFound();
        blob.OrphanedAt = null;

        entry.Name = name;
        entry.DeletedAt = null;
        entry.UpdatedAt = now;
        try
        {
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw FileTrashRules.NameConflict(name); // aynı anda aynı ada yükleme veya geri yükleme
        }
        return new FileMeta(entry.Id, entry.Name, entry.Path, entry.SizeBytes, entry.MimeType, entry.ContentHash,
            entry.OwnerUserId, entry.CreatedAt);
    }

    private Task<bool> CanWriteAsync(int userId, FileArea area, CancellationToken ct) =>
        policies.Find(area.Component)?.CanWriteAsync(userId, area, ct) ?? Task.FromResult(false);
}
