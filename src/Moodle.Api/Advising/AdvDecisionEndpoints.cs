using System.Text.Json.Serialization;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Fakes;

namespace Moodle.Api.Advising;

/// <summary>POST .../decision gövdesi: <c>decision</c> ("approve" | "reject") ve <c>version</c> zorunlu, bilinmeyen alan 400.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AdvisorDecisionBody(
    [property: JsonRequired] string Decision,
    string? Reason,
    [property: JsonRequired] long Version)
{
    /// <exception cref="AppException">422 <c>invalid_decision</c>.</exception>
    public AdvisorDecisionRequest ToRequest() => new(
        Decision?.Trim().ToLowerInvariant() switch
        {
            "approve" => AdvisorDecision.Approve,
            "reject" => AdvisorDecision.Reject,
            _ => throw AppException.Validation("invalid_decision", "Decision must be 'approve' or 'reject'."),
        },
        Reason, Version);
}

/// <summary>Danışmanın bekleyen talep satırı: sözleşmedeki <see cref="EnrolmentRequestInfo"/> alanları ve ders ve öğrenci adı (yalnız gösterim).</summary>
public sealed record AdvPendingRequestView(
    int Id, int CourseId, string? CourseName, int StudentUserId, EnrolmentRequestStatus Status, bool RequiresAdvisorApproval,
    DateTimeOffset CreatedAt, long Version, string? StudentName = null);

/// <summary>
/// ADV 2 uçlarının kimlik ön kontrolü. Karar yetkisi servistedir: danışmanlık ders rolü değil, ADV ataması olduğu için
/// (K4) yetenek tek başına yetmez. AUTH yer tutucuları ADV'yi açamaz (<see cref="AdvAuthorization"/> ile aynı kural).
/// </summary>
public sealed class AdvDecisionAuthorization(ICurrentUser user, IAccessPolicy policy)
{
    public void RequireSession()
    {
        if (user is FakeCurrentUser or UnavailableIdentity || policy is FakeAccessPolicy or UnavailableIdentity)
            throw new AppException("auth_not_ready",
                "The real AUTH identity and permission services are not connected to the ADV API yet.", 503);
        if (!user.IsAuthenticated || user.UserId is not > 0)
            throw new AppException("not_authenticated", "You need to log in.", 401);
    }
}

/// <summary>
/// YZ destekli (Claude Code). ADV 2 (Fatma Zehra) danışman karar uçları, WBS-2 §3.3.2:
/// <c>GET /enrollment-requests?status=pending[&amp;advisorId=]</c>, <c>POST /enrollment-requests/{id}/decision</c>.
/// ADV-FR-04, ADV-FR-05, ADV-NFR-01.
/// </summary>
public static class AdvDecisionEndpoints
{
    public static IServiceCollection AddAdvDecisionApi(this IServiceCollection services)
    {
        services.AddScoped<AdvDecisionAuthorization>();
        return services;
    }

    public static IEndpointRouteBuilder MapAdvDecisionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1/enrollment-requests").WithTags("ADV");

        api.MapGet("", async (string? status, int? advisorId, AdvDecisionAuthorization auth, IAdvisorDecisionService decisions,
            ICourseDirectory courses, IUserNameQuery users, CancellationToken ct) =>
        {
            auth.RequireSession();
            if (!string.Equals(status, "pending", StringComparison.OrdinalIgnoreCase))
                throw AppException.Validation("invalid_status", "Only status=pending is supported.");
            var pending = await decisions.ListPendingAsync(advisorId, ct);
            var names = new Dictionary<int, string?>();
            foreach (var courseId in pending.Select(r => r.CourseId).Distinct())
                names[courseId] = (await courses.FindAsync(courseId, ct))?.FullName;
            // Yalnız listede görünen (yani karar verebileceği) öğrencilerin adı okunur.
            var students = await users.GetDisplayNamesAsync(pending.Select(r => r.StudentUserId).ToList(), ct);
            return TypedResults.Ok(pending.Select(r => new AdvPendingRequestView(r.Id, r.CourseId, names[r.CourseId],
                r.StudentUserId, r.Status, r.RequiresAdvisorApproval, r.CreatedAt, r.Version,
                students.GetValueOrDefault(r.StudentUserId))).ToList());
        });

        api.MapPost("/{requestId:int}/decision", async (int requestId, AdvisorDecisionBody body, AdvDecisionAuthorization auth,
            IAdvisorDecisionService decisions, CancellationToken ct) =>
        {
            auth.RequireSession();
            return TypedResults.Ok(await decisions.DecideAsync(requestId, body.ToRequest(), ct));
        }).AddEndpointFilter<CookieWriteProtection>();

        return endpoints;
    }
}
