using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Moodle.Application.Notifications;

namespace Moodle.Api.Notifications;

/// <summary>
/// YZ destekli (Claude Code). <c>/hubs/notifications</c>: yalnız sunucudan istemciye <c>changed</c> sinyali. İstemcinin
/// çağırabileceği yöntem yoktur. Kullanıcı eşlemesi çerezdeki kimlikten (NameIdentifier) gelir.
/// </summary>
[Authorize]
public sealed class NotificationHub : Hub
{
    public const string Path = "/hubs/notifications";
    public const string Changed = "changed";
}

public sealed class SignalRNotificationSignal(IHubContext<NotificationHub> hub) : INotificationSignal
{
    public Task ChangedAsync(IReadOnlyCollection<int> userIds, CancellationToken ct = default) =>
        hub.Clients.Users(userIds.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToArray())
            .SendAsync(NotificationHub.Changed, ct);
}
