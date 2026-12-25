using Moodle.Application.Abstractions;
using Moodle.Application.Errors;
using Moodle.Application.Notifications;

namespace Moodle.Api.Notifications;

/// <summary>
/// YZ destekli (Claude Code). Kullanıcının kendi bildirimleri (docs/NTF-Ortak-Olay-Sozlesmesi.md §6). Alıcı yalnız
/// oturumdan okunur; istekte kullanıcı kimliği alınmaz.
/// </summary>
public static class NotificationEndpoints
{
    public sealed record UnreadCount(int Count);

    public static IServiceCollection AddNotificationApi(this IServiceCollection services)
    {
        services.AddSignalR();
        services.AddSingleton<INotificationSignal, SignalRNotificationSignal>();
        return services;
    }

    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1/notifications").WithTags("NTF").AddEndpointFilter<CookieWriteProtection>();

        api.MapGet("", async (long? cursor, int? limit, ICurrentUser user, INotificationService notifications, CancellationToken ct) =>
            TypedResults.Ok(await notifications.ListAsync(UserId(user), cursor, limit ?? INotificationService.DefaultLimit, ct)));

        api.MapGet("/unread-count", async (ICurrentUser user, INotificationService notifications, CancellationToken ct) =>
            TypedResults.Ok(new UnreadCount(await notifications.CountUnreadAsync(UserId(user), ct))));

        api.MapPost("/{id:long}/read", async (long id, ICurrentUser user, INotificationService notifications, CancellationToken ct) =>
        {
            await notifications.MarkReadAsync(UserId(user), id, ct);
            return TypedResults.NoContent();
        });

        api.MapPost("/read-all", async (ICurrentUser user, INotificationService notifications, CancellationToken ct) =>
        {
            await notifications.MarkAllReadAsync(UserId(user), ct);
            return TypedResults.NoContent();
        });

        // Oturum süresi dolunca bağlantı da kapanır.
        endpoints.MapHub<NotificationHub>(NotificationHub.Path, options => options.CloseOnAuthenticationExpiration = true);
        return endpoints;
    }

    private static int UserId(ICurrentUser user) => user is { IsAuthenticated: true, UserId: > 0 and var id }
        ? id
        : throw new AppException("not_authenticated", "You need to log in.", 401);
}
