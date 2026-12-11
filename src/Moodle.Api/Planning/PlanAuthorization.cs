using Moodle.Application.Abstractions;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Infrastructure.Fakes;

namespace Moodle.Api.Planning;

/// <summary>
/// PLAN yetkisi (GrdAuthorization deseni; kimlik her zaman oturumdan okunur). PLAN'ın doğal bağlamı bir ders
/// değil bir öğrencidir; bu yüzden genel <c>CapabilityRules</c>/<c>ContextRef.ForCourse</c> ders modeli
/// yerine kendi dar kuralını uygular (PLAN-NFR-01, PLAN-FR-05): bir plana yalnızca sahibi, o öğrencinin
/// atanmış danışmanı (ADV verisi, şimdilik <see cref="IAdvisorAssignmentQuery"/> sahtesiyle) veya site
/// yöneticisi (<see cref="CapabilityRules.PlanViewAll"/>) erişebilir.
/// </summary>
public sealed class PlanAuthorization(ICurrentUser user, IAccessPolicy policy, IAdvisorAssignmentQuery advisors)
{
    public int RequireSessionUserId()
    {
        RequireIdentity();
        return user.UserId!.Value;
    }

    /// <summary>PLAN-NFR-01/FR-05: çağıran, hedef öğrencinin kendisi, danışmanı veya site yöneticisi değilse 403.
    /// Çağıranın kimliğini döner — gizli ders görünürlüğü (<see cref="PlanRecommendationService"/>) buna göre
    /// değerlendirilir, hedef öğrenciye göre değil.</summary>
    public async Task<int> RequireCanViewAsync(int studentId, CancellationToken ct)
    {
        RequireIdentity();
        var callerId = user.UserId!.Value;
        if (callerId == studentId) return callerId;
        if (await policy.HasCapabilityAsync(callerId, CapabilityRules.PlanViewAll, ContextRef.Site, ct)) return callerId;
        if (await advisors.FindActiveAdvisorIdAsync(studentId, ct) == callerId) return callerId;
        throw new AppException("forbidden", "You do not have permission to view this student's plan.", 403);
    }

    private void RequireIdentity()
    {
        // Depodaki AUTH sahteleri yönetici gibi davranır; PLAN bu sahtelerle hiçbir ortamda açılmaz (GRD ile aynı kural).
        if (user is FakeCurrentUser or UnavailableIdentity || policy is FakeAccessPolicy or UnavailableIdentity)
            throw new AppException("auth_not_ready",
                "The real AUTH identity and permission services are not connected to the PLAN API yet.", 503);

        if (!user.IsAuthenticated || user.UserId is not > 0)
            throw new AppException("not_authenticated", "You need to log in.", 401);
    }
}
