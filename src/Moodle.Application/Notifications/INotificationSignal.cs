namespace Moodle.Application.Notifications;

/// <summary>
/// YZ destekli (Claude Code). Açık sayfalara "bildirimlerin değişti" sinyali; içerik taşımaz, içerik API'den okunur.
/// Kayıt esastır, sinyal iyileştirmedir: gönderilemezse zil sonraki sayfa yüklemesinde güncellenir.
/// </summary>
public interface INotificationSignal
{
    Task ChangedAsync(IReadOnlyCollection<int> userIds, CancellationToken ct = default);
}
