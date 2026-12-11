using System.Text.Json.Serialization;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;

namespace Moodle.Api.Advising;

/// <summary>POST .../prerequisites gövdesi. <c>kind</c>: 1 zorunlu (Hard), 2 önerilen (Soft). Bilinmeyen alan 400.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PrerequisiteCreateRequest(
    [property: JsonRequired] int RequiredCourseId,
    [property: JsonRequired] PrerequisiteKind Kind,
    string? Note);

/// <summary>PUT .../prerequisites/{ruleId} gövdesi: kuralın tam yeni hâli; dört alan da zorunlu (<c>note: null</c> notu siler).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PrerequisiteUpdateRequest(
    [property: JsonRequired] int RequiredCourseId,
    [property: JsonRequired] PrerequisiteKind Kind,
    [property: JsonRequired] string? Note,
    [property: JsonRequired] long Version);

/// <summary>
/// YZ destekli (Claude Code). ADV 1 (Sinem) ön koşul yönetimi uçları (ADV-FR-01, 03). İş kuralları ve kilitler
/// <see cref="IPrerequisiteManagementService"/>'tedir; bu sınıf yalnızca kimlik ve yetkiyi uygular.
/// <list type="bullet">
/// <item><description><c>GET</c> ve <c>POST /courses/{courseId}/prerequisites</c>: WBS-2 §3.3.2.</description></item>
/// <item><description><c>PUT</c> ve <c>DELETE /courses/{courseId}/prerequisites/{ruleId}</c> (<c>DELETE</c> için
/// <c>?version=</c> zorunlu): WBS-2 §3.3.2 ve sözleşme §8 K9.</description></item>
/// </list>
/// Yetki: yazımlar <c>adv.prerequisite.manage</c> (K4: site yöneticisi ya da dersin öğretmeni), ders bağlamında.
/// Listeleme "dersi görebilen herkes" (WBS-2): CRS'nin <c>GET /courses/{id}</c> kuralıyla aynı, <c>course.view</c> ve gizli
/// derste <c>course.viewhidden</c>. Listede çağıranın göremediği gerekli derse ait kural servis tarafından çıkarılır (K9b).
/// AUTH yer tutucuları 503 (<see cref="AdvAuthorization"/>).
/// </summary>
public static class AdvPrerequisiteEndpoints
{
    public const string ListRoute = "/courses/{courseId:int}/prerequisites";
    public const string RuleRoute = "/courses/{courseId:int}/prerequisites/{ruleId:int}";

    public static IEndpointRouteBuilder MapAdvPrerequisiteEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1").WithTags("ADV");

        api.MapGet(ListRoute, async (int courseId, AdvAuthorization auth, ICourseDirectory courses,
            IPrerequisiteManagementService prerequisites, CancellationToken ct) =>
        {
            await auth.RequireAsync("course.view", ContextRef.ForCourse(courseId), ct);
            var course = await courses.FindAsync(courseId, ct) ?? throw PrerequisiteRuleValidation.CourseNotFound();
            if (!course.Visible)
                await auth.RequireAsync("course.viewhidden", ContextRef.ForCourse(courseId), ct);
            return TypedResults.Ok(await prerequisites.ListAsync(courseId, ct));
        });

        api.MapPost(ListRoute, async (int courseId, PrerequisiteCreateRequest request, AdvAuthorization auth,
            IPrerequisiteManagementService prerequisites, CancellationToken ct) =>
        {
            await auth.RequireAsync(CapabilityRules.AdvPrerequisiteManage, ContextRef.ForCourse(courseId), ct);
            var rule = await prerequisites.CreateAsync(courseId,
                new PrerequisiteRuleCreate(request.RequiredCourseId, request.Kind, request.Note), ct);
            return TypedResults.Created($"/api/v1/courses/{courseId}/prerequisites/{rule.Id}", rule);
        }).AddEndpointFilter<CookieWriteProtection>();

        api.MapPut(RuleRoute, async (int courseId, int ruleId, PrerequisiteUpdateRequest request, AdvAuthorization auth,
            IPrerequisiteManagementService prerequisites, CancellationToken ct) =>
        {
            await auth.RequireAsync(CapabilityRules.AdvPrerequisiteManage, ContextRef.ForCourse(courseId), ct);
            return TypedResults.Ok(await prerequisites.UpdateAsync(courseId, ruleId,
                new PrerequisiteRuleUpdate(request.RequiredCourseId, request.Kind, request.Note, request.Version), ct));
        }).AddEndpointFilter<CookieWriteProtection>();

        api.MapDelete(RuleRoute, async (int courseId, int ruleId, long? version, AdvAuthorization auth,
            IPrerequisiteManagementService prerequisites, CancellationToken ct) =>
        {
            await auth.RequireAsync(CapabilityRules.AdvPrerequisiteManage, ContextRef.ForCourse(courseId), ct);
            if (version is null)
                throw new AppException("validation_failed", "The version query parameter is required for deletion.", 400);
            await prerequisites.DeleteAsync(courseId, ruleId, version.Value, ct);
            return TypedResults.NoContent();
        }).AddEndpointFilter<CookieWriteProtection>();

        return endpoints;
    }
}
