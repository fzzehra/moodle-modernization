using Moodle.Application.Planning;

namespace Moodle.Api.Planning;

/// <summary>
/// PLAN-FR-01–05, PLAN-NFR-01, ADV-FR-07 (WBS-1 §5, §4.3.9; WBS-4 iş dağılımı: İrem). ADV henüz
/// yazılmadığından (Sinem/Fatma Zehra, WBS-4) girdi verisi sahte gerçeklemeyle gelir — bkz.
/// <c>Moodle.Infrastructure.Fakes.FakePrerequisiteQuery</c>/<c>FakeCapacityQuery</c>/<c>FakeAdvisorAssignmentQuery</c>
/// ve <c>DependencyInjection.cs</c>'teki kayıt notu.
/// </summary>
public static class PlanEndpoints
{
    public static IServiceCollection AddPlanApi(this IServiceCollection services)
    {
        services.AddScoped<PlanAuthorization>();
        services.AddScoped<PlanRecommendationService>();
        return services;
    }

    public static IEndpointRouteBuilder MapPlanEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1").WithTags("PLAN");

        // PLAN-FR-01–04, PLAN-NFR-01: öğrencinin kendi planı; kimlik yalnızca oturumdan alınır (GRD-FR-02 deseni).
        // Kendi planını gören öğrenci için çağıran da aynı kişidir (callerId == studentId).
        api.MapGet("/students/me/plan", async (PlanAuthorization auth, PlanRecommendationService plan, CancellationToken ct) =>
        {
            var studentId = auth.RequireSessionUserId();
            return TypedResults.Ok(await plan.BuildPlanAsync(studentId, callerId: studentId, ct));
        });

        // ADV-FR-07: reddedilen bir ders için alternatif öneri, PLAN'ın kendi önerilen listesinden.
        api.MapGet("/students/me/plan/alternatives/{rejectedCourseId:int}", async (int rejectedCourseId,
            PlanAuthorization auth, PlanRecommendationService plan, CancellationToken ct) =>
        {
            var studentId = auth.RequireSessionUserId();
            return TypedResults.Ok(await plan.SuggestAlternativesAsync(studentId, callerId: studentId, rejectedCourseId, ct));
        });

        // PLAN-FR-05: danışman/yönetici salt okunur görünüm. Gizli ders görünürlüğü çağıranın (danışman/
        // yönetici) yetkisine göre değerlendirilir, hedef öğrencinin değil (bkz. PlanRecommendationService).
        api.MapGet("/students/{studentId:int}/plan", async (int studentId, PlanAuthorization auth,
            PlanRecommendationService plan, CancellationToken ct) =>
        {
            var callerId = await auth.RequireCanViewAsync(studentId, ct);
            return TypedResults.Ok(await plan.BuildPlanAsync(studentId, callerId, ct));
        });

        return endpoints;
    }
}
