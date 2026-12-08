using Moodle.Api.Errors;
using Moodle.Application.Abstractions;
using Moodle.Application.Errors;
using Moodle.Application.Files;

namespace Moodle.Api.Files;

/// <summary>Geri yükleme isteği; <see cref="Name"/> boşsa dosya eski adıyla geri gelir.</summary>
public sealed record RestoreRequest(string? Name = null);

/// <summary>
/// Çöp kutusu ve geri yükleme uçları (WBS-4 §6; WBS-2 §3.6.4, Y sınıfı, öncelik C). Silme (DELETE /files/{id}) kaydı çöpe taşır;
/// bu uçlar çöpü listeler ve bekleme süresi dolmadan geri alır. Yetkisiz/olmayansa 404, süresi dolmuşsa 410 <c>restore_expired</c>,
/// aynı adda etkin dosya varsa 409 <c>file_name_conflict</c>, kota aşılırsa 422 <c>quota_exceeded</c>.
/// </summary>
public static class FileTrashEndpoints
{
    public static IEndpointRouteBuilder MapFileTrashEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1").WithTags("FILE").AddEndpointFilter<CookieWriteProtection>();

        api.MapGet("/file-areas/{contextId:int}/{component}/{area}/{itemId:long}/trash",
            async (int contextId, string component, string area, long itemId,
                ICurrentUser user, IFileTrashService trash, CancellationToken ct) =>
            {
                var userId = RequireAuthenticated(user);
                var result = await trash.ListTrashAsync(userId, new FileArea(contextId, component, area, itemId), ct);
                return Results.Ok(new { files = result });
            }).Errors(401, 404);

        api.MapPost("/files/{fileId:long}/restore",
            async (long fileId, RestoreRequest? request, ICurrentUser user, IFileTrashService trash, CancellationToken ct) =>
            {
                var userId = RequireAuthenticated(user);
                return Results.Ok(await trash.RestoreAsync(userId, fileId, request?.Name, ct));
            }).Produces<FileMeta>(200).Errors(400, 401, 404, 409, 410, 422);

        return endpoints;
    }

    private static int RequireAuthenticated(ICurrentUser user) =>
        user.IsAuthenticated && user.UserId is > 0
            ? user.UserId!.Value
            : throw new AppException("not_authenticated", "Oturum açmanız gerekiyor.", 401);

    private static RouteHandlerBuilder Errors(this RouteHandlerBuilder endpoint, params int[] statuses)
    {
        foreach (var status in statuses) endpoint.Produces<ApiErrorResponse>(status);
        return endpoint;
    }
}
