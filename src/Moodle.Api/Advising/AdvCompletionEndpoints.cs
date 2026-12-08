using System.Text.Json.Serialization;
using Moodle.Application.Advising;
using Moodle.Application.Auth;

namespace Moodle.Api.Advising;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CompletionRequest([property: JsonRequired] DateTimeOffset CompletedAt);

public static class AdvCompletionEndpoints
{
    public static IEndpointRouteBuilder MapAdvCompletionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1/courses/{courseId:int}/completions").WithTags("ADV");
        api.MapGet("", async (int courseId, ICompletionManagementService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(courseId, ct)));

        api.MapPut("/{studentUserId:int}", async (int courseId, int studentUserId, CompletionRequest request,
            ICompletionManagementService service, CancellationToken ct) =>
            TypedResults.Ok(await service.PutAsync(courseId, studentUserId, request.CompletedAt, ct)))
            .AddEndpointFilter<CookieWriteProtection>();

        api.MapDelete("/{studentUserId:int}", async (int courseId, int studentUserId,
            ICompletionManagementService service, CancellationToken ct) =>
        {
            await service.DeleteAsync(courseId, studentUserId, ct);
            return TypedResults.NoContent();
        }).AddEndpointFilter<CookieWriteProtection>();

        return endpoints;
    }
}
