using System.Buffers.Binary;
using Microsoft.EntityFrameworkCore;
using Moodle.Application.Errors;
using Moodle.Application.Files;
using Moodle.Domain.Files;

namespace Moodle.Infrastructure.Files;

/// <summary>
/// Gerçek <see cref="IFileService"/> gerçeklemesi (WBS-2 §3.6). Taslak/yükleme (FILE-FR-01, 07, 08, 10, 11)
/// temel bir baz olarak burada yazılmıştır; Aslı Ceren bunun üzerine ad benzersizleştirme, boyut/tür
/// doğrulaması ve antivirüs taramasını ekleyecektir (aynı sınıf, sıradaki PR). Bu PR'ın kapsamı:
/// kalıcı alana kaydetme (FR-02), yetkili indirme (FR-03), yetkisiz erişimde 404 (FR-04, BR-11, 12),
/// silme ve çöp (FR-05, BR-13, 14), kullanıcı kotası (FR-09, BR-10) ve kota hesabı hatasının (BUG-01)
/// yeni sistemde tekrarlanmaması.
/// </summary>
public sealed class FileService(FilesDbContext db, IFileStore store, IFilePolicyRegistry policies, TimeProvider clock, DraftUploadService uploads) : IFileService
{
    public async Task<DraftInfo> CreateDraftAsync(int userId, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var draft = new FileDraft { OwnerUserId = userId, CreatedAt = now, LastActivityAt = now };
        db.Drafts.Add(draft);
        await db.SaveChangesAsync(ct);
        var settings = await SettingsAsync(ct);
        return new DraftInfo(draft.DraftId, now.AddHours(settings.DraftTtlHours));
    }

    public async Task<FileMeta> AddToDraftAsync(int userId, long draftId, string name, Stream content,
        string path = "/", bool overwrite = false, CancellationToken ct = default)
    {
        var (used,limit)=await GetQuotaAsync(userId,ct);
        return await uploads.AddAsync(userId,draftId,name,content,path,overwrite,ct,
            limit<=0 ? long.MaxValue : Math.Max(0,limit-used));
    }
    public async Task<IReadOnlyList<FileMeta>> ListDraftAsync(int userId, long draftId, string path = "/", CancellationToken ct = default)
    {
        await RequireOwnDraftAsync(userId, draftId, ct);
        var area = DraftArea(userId, draftId);
        return await ActiveEntries(area, path).ToListAsync(ct) is var rows
            ? rows.Select(ToMeta).ToList() : [];
    }

    public async Task DeleteFromDraftAsync(int userId, long draftId, long fileId, CancellationToken ct = default)
    {
        var draft = await RequireOwnDraftAsync(userId, draftId, ct);
        var area = DraftArea(userId, draftId);
        var entry = await db.Entries.SingleOrDefaultAsync(
            e => e.Id == fileId && e.DeletedAt == null && e.ContextId == area.ContextId
                && e.Component == area.Component && e.Area == area.Area && e.ItemId == area.ItemId, ct)
            ?? throw AppException.NotFound();
        // FILE-BUG-04: file_blob'u kilitlenmiş aralıkta yazmak için yarış koruması, bkz. SoftDeleteAsync.
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(ct) : null;
        await SoftDeleteAsync(entry, ct);
        draft.LastActivityAt = clock.GetUtcNow(); // FILE-BUG-02: taslaktan silme de etkinliktir
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
    }

    // FILE-FR-02: taslaktaki dosyalar kalıcı alana taşınır.
    public async Task<IReadOnlyList<FileMeta>> CommitAsync(
        int userId, long draftId, FileArea target, bool replace = true, CancellationToken ct = default)
    {
        var draft = await RequireOwnDraftAsync(userId, draftId, ct);
        if (!await CanWriteAsync(userId, target, ct)) throw AppException.NotFound();
        // Real course files must commit before CRS deletion, or be rejected after it.
        var courseTarget = policies.Find(target.Component) is CourseFilePolicy;
        // FILE-BUG-04: replace=true soft-deletes old file_blob-referencing entries below (SoftDeleteAsync),
        // which needs the same advisory-lock-then-save-then-commit ordering as upload/cleanup; always ensure
        // an ambient transaction, not only for course targets.
        await using var courseTransaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(ct) : null;
        if (courseTarget)
        {
            var rows = await db.Database.SqlQuery<int>($"SELECT \"Id\" AS \"Value\" FROM crs_courses WHERE \"Id\"={target.ContextId} FOR KEY SHARE").ToListAsync(ct);
            if (rows.Count == 0) throw AppException.NotFound();
        }


        var sourceArea = DraftArea(userId, draftId);
        var draftEntries = await ActiveEntries(sourceArea, null).ToListAsync(ct);

        if (replace)
            foreach (var old in await ActiveEntries(target, null).ToListAsync(ct))
                await SoftDeleteAsync(old, ct);

        var now = clock.GetUtcNow();
        draft.LastActivityAt = now; // FILE-BUG-02: kaydetme de etkinliktir
        foreach (var entry in draftEntries)
        {
            entry.ContextId = target.ContextId;
            entry.Component = target.Component;
            entry.Area = target.Area;
            entry.ItemId = target.ItemId;
            entry.UpdatedAt = now;
        }
        await db.SaveChangesAsync(ct);
        if (courseTransaction is not null) await courseTransaction.CommitAsync(ct);
        return draftEntries.Select(ToMeta).ToList();
    }

    public async Task<IReadOnlyList<FileMeta>> ListAsync(int userId, FileArea area, string path = "/", CancellationToken ct = default)
    {
        if (!await CanReadAsync(userId, area, ct)) throw AppException.NotFound();
        return (await ActiveEntries(area, path).ToListAsync(ct)).Select(ToMeta).ToList();
    }

    public async Task<FileMeta> GetMetaAsync(int userId, long fileId, CancellationToken ct = default) =>
        ToMeta(await RequireReadableEntryAsync(userId, fileId, ct));

    // FILE-FR-03, BR-11, 12: yetkili indirme; taslak dosyalar her zaman indirmeye zorlanır.
    public async Task<FileContent> OpenAsync(int userId, long fileId, bool download = false, CancellationToken ct = default)
    {
        var entry = await RequireReadableEntryAsync(userId, fileId, ct);
        var stream = await store.OpenReadAsync(entry.ContentHash, ct) ?? throw AppException.NotFound();
        var forceDownload = download || entry.Area == "draft";
        return new FileContent(ToMeta(entry), stream, forceDownload);
    }

    // FILE-FR-05, BR-13, 14: silme çöpe taşır (DeletedAt); içerik başka etkin kayıt kullanmıyorsa boşa düşer.
    public async Task DeleteAsync(int userId, long fileId, CancellationToken ct = default)
    {
        var entry = await db.Entries.SingleOrDefaultAsync(e => e.Id == fileId && e.DeletedAt == null, ct)
            ?? throw AppException.NotFound();
        if (!await CanWriteAsync(userId, AreaOf(entry), ct)) throw AppException.NotFound();
        // FILE-BUG-04: file_blob'u kilitlenmiş aralıkta yazmak için yarış koruması, bkz. SoftDeleteAsync.
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(ct) : null;
        await SoftDeleteAsync(entry, ct);
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
    }

    // FILE-FR-09, BR-10, BUG-01: kalıcı (taslak olmayan) dosyaların toplamı; her kayıt tekil sayılır
    // (Moodle (contenthash, filename) çiftine göre tekilleştirip eksik sayıyordu, bkz. WBS-1 §4.6.5).
    public async Task<(long UsedBytes, long LimitBytes)> GetQuotaAsync(int userId, CancellationToken ct = default)
    {
        var used = await db.Entries.AsNoTracking()
            .Where(e => e.OwnerUserId == userId && e.Component == "user" && e.Area != "draft" && e.DeletedAt == null)
            .SumAsync(e => (long?)e.SizeBytes, ct) ?? 0;
        var limit = (await SettingsAsync(ct)).UserQuotaBytes;
        return (used, limit);
    }

    private async Task<FileEntry> RequireReadableEntryAsync(int userId, long fileId, CancellationToken ct)
    {
        var entry = await db.Entries.SingleOrDefaultAsync(e => e.Id == fileId && e.DeletedAt == null, ct)
            ?? throw AppException.NotFound();
        if (!await CanReadAsync(userId, AreaOf(entry), ct)) throw AppException.NotFound();
        return entry;
    }

    private async Task<FileDraft> RequireOwnDraftAsync(int userId, long draftId, CancellationToken ct)
    {
        var draft = await db.Drafts.FindAsync([draftId], ct) ?? throw AppException.NotFound();
        // FILE-BR-12: taslak yalnızca sahibine görünür; başkasının taslağı "bulunamadı" sayılır.
        if (draft.OwnerUserId != userId) throw AppException.NotFound();
        return draft;
    }

    private Task<bool> CanReadAsync(int userId, FileArea area, CancellationToken ct) =>
        policies.Find(area.Component)?.CanReadAsync(userId, area, ct) ?? Task.FromResult(false);

    private Task<bool> CanWriteAsync(int userId, FileArea area, CancellationToken ct) =>
        policies.Find(area.Component)?.CanWriteAsync(userId, area, ct) ?? Task.FromResult(false);

    private static FileArea DraftArea(int userId, long draftId) => new(userId, "user", "draft", draftId);
    private static FileArea AreaOf(FileEntry e) => new(e.ContextId, e.Component, e.Area, e.ItemId);

    private IQueryable<FileEntry> ActiveEntries(FileArea area, string? path) => db.Entries.Where(e =>
        e.ContextId == area.ContextId && e.Component == area.Component && e.Area == area.Area
        && e.ItemId == area.ItemId && e.DeletedAt == null && (path == null || e.Path == path));

    private Task<FileEntry?> FindEntryAsync(FileArea area, string path, string name, CancellationToken ct) =>
        db.Entries.SingleOrDefaultAsync(e =>
            e.ContextId == area.ContextId && e.Component == area.Component && e.Area == area.Area
            && e.ItemId == area.ItemId && e.Path == path && e.Name == name && e.DeletedAt == null, ct);

    // FILE-BUG-04: upload (DraftUploadService) ve temizlik (FileMaintenanceService) aynı içerik hash'i
    // üzerinde pg_advisory_xact_lock/pg_advisory_lock alıyor; silme de aynı anahtar uzayını kilitlemeden
    // file_blob.OrphanedAt'ı işaretlerse, temizlik tam o anda aynı içeriği zaten silinmiş sayıp (yarış)
    // kaydı olup dosyası olmayan içerik üretebilirdi. Çağıranlar bu metodu her zaman açık bir transaction
    // içinde çağırır (bkz. DeleteAsync/DeleteFromDraftAsync/CommitAsync) ki kilit, SaveChangesAsync ile aynı
    // commit'e kadar tutulsun — FileCourseDeletedExtension'daki ile aynı desen.
    private async Task SoftDeleteAsync(FileEntry entry, CancellationToken ct)
    {
        entry.DeletedAt = clock.GetUtcNow();
        var key = BinaryPrimitives.ReadInt64BigEndian(Convert.FromHexString(entry.ContentHash));
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({key})", ct);
        var stillUsed = await db.Entries.AnyAsync(
            e => e.ContentHash == entry.ContentHash && e.Id != entry.Id && e.DeletedAt == null, ct);
        if (!stillUsed)
        {
            var blob = await db.Blobs.FindAsync([entry.ContentHash], ct);
            if (blob is not null) blob.OrphanedAt = clock.GetUtcNow();
        }
    }

    private Task<FileSetting> SettingsAsync(CancellationToken ct) => db.Settings.AsNoTracking().SingleAsync(ct);

    private static FileMeta ToMeta(FileEntry e) =>
        new(e.Id, e.Name, e.Path, e.SizeBytes, e.MimeType, e.ContentHash, e.OwnerUserId, e.CreatedAt);
}
