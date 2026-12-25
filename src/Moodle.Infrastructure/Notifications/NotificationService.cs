using Microsoft.EntityFrameworkCore;
using Moodle.Application.Errors;
using Moodle.Application.Notifications;

namespace Moodle.Infrastructure.Notifications;

/// <summary>YZ destekli (Claude Code). Her sorgu alıcıyla süzülür; başkasının bildirimi yokmuş gibi davranır.</summary>
public sealed class NotificationService(NtfDbContext db, INotificationSignal signal, TimeProvider clock) : INotificationService
{
    public async Task<NotificationPage> ListAsync(int userId, long? cursor, int limit, CancellationToken ct = default)
    {
        if (limit is < 1 or > INotificationService.MaxLimit)
            throw AppException.Validation("invalid_limit", $"Limit must be between 1 and {INotificationService.MaxLimit}.");
        if (cursor is <= 0)
            throw AppException.Validation("invalid_cursor", "Cursor must be a positive number.");

        var query = db.Notifications.AsNoTracking().Where(n => n.RecipientUserId == userId);
        if (cursor is { } before) query = query.Where(n => n.Id < before);
        var items = await query.OrderByDescending(n => n.Id).Take(limit + 1)
            .Select(n => new NotificationItem(n.Id, n.Type, n.Title, n.Url, n.CreatedAt, n.ReadAt != null)).ToListAsync(ct);
        if (items.Count <= limit) return new(items, null);
        items.RemoveAt(limit);
        return new(items, items[^1].Id);
    }

    public Task<int> CountUnreadAsync(int userId, CancellationToken ct = default) =>
        db.Notifications.CountAsync(n => n.RecipientUserId == userId && n.ReadAt == null, ct);

    public async Task MarkReadAsync(int userId, long id, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var changed = await db.Notifications.Where(n => n.Id == id && n.RecipientUserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct);
        if (changed > 0)
            await signal.ChangedAsync([userId], ct);   // Kullanıcının diğer sekmeleri de güncellensin.
        else if (!await db.Notifications.AnyAsync(n => n.Id == id && n.RecipientUserId == userId, ct))
            throw AppException.NotFound("Notification not found.");
    }

    public async Task MarkAllReadAsync(int userId, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        if (await db.Notifications.Where(n => n.RecipientUserId == userId && n.ReadAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct) > 0)
            await signal.ChangedAsync([userId], ct);
    }
}
