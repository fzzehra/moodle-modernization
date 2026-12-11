using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;

namespace Moodle.Api.Advising;

/// <summary>
/// Uygunluk yanıtı: sözleşmedeki <see cref="EnrolmentEligibility"/> alanları, K4 <c>adv.request.create</c> sonucu ve
/// ikisinin birleşimi. <see cref="CanSubmit"/> yalnızca ADV kuralları sağlanıyor ve oturum sahibi bu derste talep
/// oluşturabiliyorsa true olur; böylece uygunluk ve <c>POST</c> aynı kullanıcılara aynı cevabı verir.
/// </summary>
public sealed record AdvEligibilityView(
    int CourseId,
    AdvPrerequisiteView Prerequisites,
    CourseCapacityInfo Capacity,
    bool RequiresAdvisorApproval,
    bool AlreadyActiveStudent,
    bool HasConflictingEnrolment,
    EnrolmentRequestInfo? PendingRequest,
    bool RequestCreateAllowed,
    bool CanSubmit)
{
    public static AdvEligibilityView From(EnrolmentEligibility e, bool requestCreateAllowed,
        PrerequisiteDisclosure hard, PrerequisiteDisclosure soft) => new(
        e.CourseId, AdvPrerequisiteView.From(e.Prerequisites, hard, soft), e.Capacity, e.RequiresAdvisorApproval,
        e.AlreadyActiveStudent, e.HasConflictingEnrolment, e.PendingRequest, requestCreateAllowed,
        requestCreateAllowed && e.CanSubmit);
}

public sealed record AdvPrerequisiteView(
    int StudentUserId,
    int CourseId,
    PrerequisiteEvaluationStatus Status,
    IReadOnlyList<PrerequisiteRuleInfo> UnmetHard,
    IReadOnlyList<PrerequisiteRuleInfo> UnmetSoft,
    bool HardSatisfied,
    bool HasHiddenHardPrerequisite,
    bool HasHiddenSoftPrerequisite,
    string? HiddenPrerequisiteMessage)
{
    public static AdvPrerequisiteView From(PrerequisiteEvaluation evaluation,
        PrerequisiteDisclosure hard, PrerequisiteDisclosure soft) => new(
        evaluation.StudentUserId, evaluation.CourseId, evaluation.Status,
        hard.Visible.Select(item => item.Rule).ToArray(), soft.Visible.Select(item => item.Rule).ToArray(),
        evaluation.HardSatisfied, hard.HasHidden, soft.HasHidden,
        hard.HasHidden || soft.HasHidden ? PrerequisiteVisibility.HiddenMessage : null);
}

public sealed record AdvSubmissionView(
    EnrolmentRequestInfo Request,
    IReadOnlyList<PrerequisiteRuleInfo> SoftWarnings,
    bool Created,
    bool HasHiddenSoftPrerequisite,
    string? HiddenPrerequisiteMessage)
{
    public static AdvSubmissionView From(EnrolmentRequestResult result, PrerequisiteDisclosure soft) => new(
        result.Request, soft.Visible.Select(item => item.Rule).ToArray(), result.Created, soft.HasHidden,
        soft.HasHidden ? PrerequisiteVisibility.HiddenMessage : null);
}

/// <summary>
/// YZ destekli (Claude Code). ADV 1 (Sinem) öğrenci kayıt talebi uçları; iş kuralları <see cref="IEnrolmentRequestService"/>'tedir
/// (sözleşme §5.5, §6), bu sınıf yalnızca kimlik, K4 yeteneği ve öğrenci kapsamını uygular.
/// <list type="bullet">
/// <item><c>GET /courses/{courseId}/enrollment-eligibility</c>: oturum sahibinin bu derse talep verip veremeyeceği (geçici yol).</item>
/// <item><c>POST /courses/{courseId}/enrollment-requests</c>: talep oluşturma (WBS-2 §3.3.2). Yeni talep <c>201</c> +
/// <c>Location</c>; var olan kendi yarım kalmış talebi tamamlanıp döndürüldüyse <c>200</c>.</item>
/// <item><c>GET /enrollment-requests/mine</c>: oturum sahibinin talepleri (geçici yol).</item>
/// <item><c>GET /enrollment-requests/{requestId}</c>: talep sahibi, öğrencinin etkin danışmanı veya site yöneticisi; diğerlerine 404.</item>
/// </list>
/// Öğrenci kimliği her zaman oturumdan alınır; sorguda ya da gövdede gelen herhangi bir değer (ör. <c>studentUserId</c>) 400'dür.
/// </summary>
public static class AdvStudentEndpoints
{
    public const string EligibilityRoute = "/courses/{courseId:int}/enrollment-eligibility";
    public const string SubmitRoute = "/courses/{courseId:int}/enrollment-requests";
    public const string MineRoute = "/enrollment-requests/mine";
    public const string DetailRoute = "/enrollment-requests/{requestId:int}";

    public static IEndpointRouteBuilder MapAdvStudentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1").WithTags("ADV");

        api.MapGet(EligibilityRoute, async (int courseId, HttpRequest http, AdvAuthorization auth,
            IEnrolmentRequestService requests, PrerequisiteVisibility visibility, CancellationToken ct) =>
        {
            var userId = auth.RequireSession();
            RejectStudentSelection(http);
            var eligibility = await requests.GetEligibilityAsync(courseId, ct);   // 404: bilinmeyen ya da gizli ders
            var allowed = await auth.HasAsync(userId, CapabilityRules.AdvRequestCreate, ContextRef.ForCourse(courseId), ct);
            var hard = await visibility.ProjectAsync(userId, eligibility.Prerequisites.UnmetHard, ct);
            var soft = await visibility.ProjectAsync(userId, eligibility.Prerequisites.UnmetSoft, ct);
            return TypedResults.Ok(AdvEligibilityView.From(eligibility, allowed, hard, soft));
        });

        api.MapPost(SubmitRoute, async (int courseId, HttpRequest http, AdvAuthorization auth,
            IEnrolmentRequestService requests, PrerequisiteVisibility visibility, CancellationToken ct) =>
        {
            var userId = auth.RequireSession();
            RejectStudentSelection(http);
            // K4: derste etkin rolü olan ya da site yöneticisi olan talep veremez. 403, dersle ilişkisi olmayan birine
            // dersin varlığını açmaz; varlık, görünürlük ve diğer kurallar servistedir (404 → 409 → 422 → 409).
            if (await auth.HasAsync(userId, CapabilityRules.AdvRequestCreate, ContextRef.ForCourse(courseId), ct))
            {
                var result = await requests.SubmitAsync(courseId, ct);
                var view = AdvSubmissionView.From(result, await visibility.ProjectAsync(userId, result.SoftWarnings, ct));
                return result.Created
                    ? (IResult)TypedResults.Created($"/api/v1/enrollment-requests/{result.Request.Id}", view)
                    : TypedResults.Ok(view);
            }
            // K4 reddetti. Tek istisna yarım kalan otomatik onaydır: CRS kaydı yapılmış (öğrenci artık etkin Student, bu
            // yüzden K4 reddeder) ama talep güncellenememiştir. Servis yalnızca oturum sahibinin danışman onayı gerektirmeyen
            // Pending talebini, etkin Student kaydını kilit altında doğrulayarak tamamlar; yeni talep ya da CRS yazımı yoktur.
            // Koşullar sağlanmazsa (yönetici, başka rol, askıdaki kayıt, onay gerektiren talep, talep yok) 403 korunur.
            var recovered = await requests.CompleteOwnHalfFinishedAsync(courseId, ct)
                ?? throw AdvAuthorization.Forbidden();
            var soft = await visibility.ProjectAsync(userId, recovered.SoftWarnings, ct);
            return TypedResults.Ok(AdvSubmissionView.From(recovered, soft));
        }).AddEndpointFilter<CookieWriteProtection>();

        api.MapGet(MineRoute, async (HttpRequest http, AdvAuthorization auth, IEnrolmentRequestService requests,
            CancellationToken ct) =>
        {
            auth.RequireSession();
            RejectStudentSelection(http);
            return TypedResults.Ok(await requests.ListMineAsync(ct));
        });

        api.MapGet(DetailRoute, async (int requestId, HttpRequest http, AdvAuthorization auth,
            IEnrolmentRequestService requests, CancellationToken ct) =>
        {
            auth.RequireSession();
            RejectStudentSelection(http);
            return TypedResults.Ok(await requests.GetAsync(requestId, ct));
        });

        return endpoints;
    }

    /// <summary>
    /// Öğrenci kapsamı: istekte öğrenci seçilemez (GRD <c>my-grades</c> ile aynı kural). Sorguda herhangi bir parametre ya
    /// da gövde gelirse 400 döner; böylece <c>studentUserId</c> gibi alanlar sessizce yok sayılmaz.
    /// </summary>
    internal static void RejectStudentSelection(HttpRequest request)
    {
        if (request.Query.Count > 0 || request.ContentLength > 0 || request.Headers.TransferEncoding.Count > 0)
            throw new AppException("student_selection_not_allowed",
                "Enrolment requests are processed only for the logged-in user; the request cannot include a student or any other parameter.", 400);
    }
}
