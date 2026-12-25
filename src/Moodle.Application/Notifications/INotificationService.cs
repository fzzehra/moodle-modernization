namespace Moodle.Application.Notifications;

public sealed record NotificationItem(long Id, string Type, string Title, string Url, DateTimeOffset CreatedAt, bool Read);

/// <param name="NextCursor">Sonraki sayfanın <c>cursor</c> değeri; başka kayıt yoksa <c>null</c>.</param>
public sealed record NotificationPage(IReadOnlyList<NotificationItem> Items, long? NextCursor);

/// <summary>YZ destekli (Claude Code). Kullanıcının kendi bildirimleri. <c>userId</c> her zaman oturumdan verilir.</summary>
public interface INotificationService
{
    const int DefaultLimit = 20;
    const int MaxLimit = 100;

    /// <summary>Yeniden eskiye; <paramref name="cursor"/> verilirse kimliği ondan küçük kayıtlar.</summary>
    /// <exception cref="Errors.AppException">422 <c>invalid_limit</c> veya <c>invalid_cursor</c>.</exception>
    Task<NotificationPage> ListAsync(int userId, long? cursor, int limit, CancellationToken ct = default);

    Task<int> CountUnreadAsync(int userId, CancellationToken ct = default);

    /// <summary>Tekrar çağrılabilir; ilk okunma anı korunur.</summary>
    /// <exception cref="Errors.AppException">404: kayıt yok ya da başkasının.</exception>
    Task MarkReadAsync(int userId, long id, CancellationToken ct = default);

    Task MarkAllReadAsync(int userId, CancellationToken ct = default);
}
