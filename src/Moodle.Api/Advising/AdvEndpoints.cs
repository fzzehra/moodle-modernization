using System.Text.Json.Serialization;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Infrastructure.Fakes;

namespace Moodle.Api.Advising;

/// <summary>
/// PUT .../advising-settings gövdesi. Üç alan da zorunludur (eksik alan 400): <c>maxActiveStudents: null</c> sınırsız
/// demektir, eksik alanla karışmaz. Bilinmeyen alan 400. İlk kayıtta <c>version</c> 0'dır.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AdvisingSettingsRequest(
    [property: JsonRequired] int? MaxActiveStudents,
    [property: JsonRequired] bool RequiresAdvisorApproval,
    [property: JsonRequired] long Version);

/// <summary>ADV uçlarının kimlik ve yetki kontrolü (CRS ile aynı kural: AUTH yer tutucuları ADV'yi açamaz).</summary>
public sealed class AdvAuthorization(ICurrentUser user, IAccessPolicy policy)
{
    /// <summary>Oturum sahibinin kimliği. AUTH yer tutucusu 503, oturumsuz 401.</summary>
    public int RequireSession()
    {
        if (user is FakeCurrentUser or UnavailableIdentity || policy is FakeAccessPolicy or UnavailableIdentity)
            throw new AppException("auth_not_ready",
                "The real AUTH identity and permission services are not connected to the ADV API yet.", 503);
        if (!user.IsAuthenticated || user.UserId is not > 0)
            throw new AppException("not_authenticated", "You need to log in.", 401);
        return user.UserId.Value;
    }

    /// <summary>Oturum (<see cref="RequireSession"/>) ve ardından yetenek; yetenek yoksa 403.</summary>
    public async Task RequireAsync(string capability, ContextRef context, CancellationToken ct)
    {
        var userId = RequireSession();
        if (!await policy.HasCapabilityAsync(userId, capability, context, ct))
            throw Forbidden();
    }

    /// <summary>Tek tip 403 (<c>forbidden</c>).</summary>
    public static AppException Forbidden() => new("forbidden", "You do not have permission to do this.", 403);

    /// <summary>Yeteneği sorar, hata fırlatmaz. Çağıran önce <see cref="RequireSession"/> çağırmış olmalıdır.</summary>
    public Task<bool> HasAsync(int userId, string capability, ContextRef context, CancellationToken ct) =>
        policy.HasCapabilityAsync(userId, capability, context, ct);
}

/// <summary>
/// YZ destekli (Claude Code). ADV 1 (Sinem) yönetim uçları. Yol, WBS-2 §3.3.2'de tanımlı değildir; geçici tasarım
/// kararıdır (WBS-4 §1.11). Yetki: <c>adv.capacity.manage</c>, ders bağlamında (K4: site yöneticisi ya da dersin öğretmeni).
/// </summary>
public static class AdvEndpoints
{
    public const string SettingsRoute = "/courses/{courseId:int}/advising-settings";

    public static IServiceCollection AddAdvApi(this IServiceCollection services)
    {
        services.AddScoped<AdvAuthorization>();
        return services;
    }

    public static IEndpointRouteBuilder MapAdvEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1").WithTags("ADV");

        api.MapGet(SettingsRoute, async (int courseId, AdvAuthorization auth, ICourseAdvisingSettingsService settings,
            CancellationToken ct) =>
        {
            await auth.RequireAsync(CapabilityRules.AdvCapacityManage, ContextRef.ForCourse(courseId), ct);
            return TypedResults.Ok(await settings.GetAsync(courseId, ct));
        });

        api.MapPut(SettingsRoute, async (int courseId, AdvisingSettingsRequest request, AdvAuthorization auth,
            ICourseAdvisingSettingsService settings, CancellationToken ct) =>
        {
            await auth.RequireAsync(CapabilityRules.AdvCapacityManage, ContextRef.ForCourse(courseId), ct);
            return TypedResults.Ok(await settings.UpdateAsync(courseId,
                new CourseAdvisingSettingsUpdate(request.MaxActiveStudents, request.RequiresAdvisorApproval, request.Version), ct));
        }).AddEndpointFilter<CookieWriteProtection>();

        return endpoints;
    }
}
