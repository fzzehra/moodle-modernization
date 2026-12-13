namespace Moodle.Web.Adv;

/// <summary>GET enrollment-requests?status=pending satırı. <c>Status</c> API'de sayı olarak döner (1 = Pending).</summary>
public sealed record AdvPendingRequest(
    int Id, int CourseId, string? CourseName, int StudentUserId, int Status, bool RequiresAdvisorApproval,
    DateTimeOffset CreatedAt, long Version, string? StudentName = null);

/// <summary>POST enrollment-requests/{id}/decision yanıtı (sözleşme EnrolmentRequestInfo). Status: 2 Approved, 3 Rejected.</summary>
public sealed record AdvDecidedRequest(
    int Id, int CourseId, int StudentUserId, int Status, bool RequiresAdvisorApproval,
    int? DecidedByUserId, DateTimeOffset? DecidedAt, string? Reason, DateTimeOffset CreatedAt, long Version);

/// <summary>Karar gövdesi: <c>decision</c> "approve" ya da "reject".</summary>
public sealed record AdvDecisionRequest(string Decision, string? Reason, long Version);
