using Microsoft.Extensions.Logging;
using Moodle.Application.Abstractions;
using Moodle.Application.Events;
using Moodle.Domain.Notifications;

namespace Moodle.Application.Notifications;

public sealed record NotificationDraft(int RecipientUserId, int? SenderUserId, string Type, string Title, string Url, int CourseId);

/// <summary>
/// YZ destekli (Claude Code). Ortak olaydan bildirim üretir: alıcı, metin ve bağlantı (docs/NTF-Ortak-Olay-Sozlesmesi.md §5).
/// Diğer modülleri yalnız ortak sorgu arayüzleriyle okur. Ders ya da ödev artık yoksa boş liste döner.
/// </summary>
public sealed class NotificationComposer(
    ICourseDirectory courses, IAssignmentQuery assignments, IAssignmentLearnerQuery learners, ICourseTeacherQuery teachers,
    IAdvisorAssignmentQuery advisors, IUserNameQuery names, ILogger<NotificationComposer> logger)
{
    public async Task<IReadOnlyList<NotificationDraft>> ComposeAsync(DomainEvent domainEvent, CancellationToken ct = default)
    {
        var drafts = domainEvent switch
        {
            AssignmentCreated e => await CreatedAsync(e, ct),
            AssignmentSubmitted e => await SubmittedAsync(e, ct),
            AssignmentGraded e => await GradedAsync(e, ct),
            EnrolmentRequestCreated e => await RequestedAsync(e, ct),
            EnrolmentRequestDecided e => await DecidedAsync(e, ct),
            _ => [],
        };
        // Kişi kendi yaptığı işlemin bildirimini almaz; teslim onayının göndereni boştur, bu yüzden kalır.
        return drafts.Where(d => d.RecipientUserId > 0 && d.RecipientUserId != d.SenderUserId)
            .Select(d => d with { Title = Truncate(d.Title) }).ToArray();
    }

    private async Task<IEnumerable<NotificationDraft>> CreatedAsync(AssignmentCreated e, CancellationToken ct)
    {
        if (await courses.FindAsync(e.CourseId, ct) is not { Visible: true }
            || await assignments.FindAsync(e.AssignmentId, ct) is not { } assignment)
            return [];
        return (await learners.ListRequiredLearnerIdsAsync(e.CourseId, ct)).Select(id => new NotificationDraft(id, e.ActorUserId,
            NotificationTypes.AssignmentCreated, $"New assignment: {assignment.Title}", $"/assignments/{e.AssignmentId}", e.CourseId));
    }

    private async Task<IEnumerable<NotificationDraft>> SubmittedAsync(AssignmentSubmitted e, CancellationToken ct)
    {
        if (await FindAssignmentAsync(e.CourseId, e.AssignmentId, ct) is not { } assignment) return [];
        var learner = await NameAsync(e.LearnerId, ct);
        return (await teachers.ListActiveTeacherIdsAsync(e.CourseId, ct))
            .Select(id => new NotificationDraft(id, e.ActorUserId, NotificationTypes.SubmissionReceived,
                $"{learner} submitted {assignment.Title}", $"/assignments/{e.AssignmentId}/submissions/{e.SubmissionId}", e.CourseId))
            .Append(new NotificationDraft(e.LearnerId, null, NotificationTypes.SubmissionReceipt,
                $"Your submission for {assignment.Title} was received", $"/assignments/{e.AssignmentId}", e.CourseId));
    }

    private async Task<IEnumerable<NotificationDraft>> GradedAsync(AssignmentGraded e, CancellationToken ct)
    {
        if (await FindAssignmentAsync(e.CourseId, e.AssignmentId, ct) is not { } assignment) return [];
        var (type, text) = e.Change switch
        {
            GradeChange.FirstGrade => (NotificationTypes.AssignmentGraded, "Your assignment was graded"),
            GradeChange.GradeUpdated => (NotificationTypes.GradeUpdated, "Your grade was updated"),
            GradeChange.FeedbackOnly => (NotificationTypes.FeedbackAdded, "New feedback on your assignment"),
            _ => throw new InvalidOperationException($"Bilinmeyen not değişikliği: {(int)e.Change}."),
        };
        return [new(e.LearnerId, e.ActorUserId, type, $"{text}: {assignment.Title}", $"/courses/{e.CourseId}/my-grades", e.CourseId)];
    }

    private async Task<IEnumerable<NotificationDraft>> RequestedAsync(EnrolmentRequestCreated e, CancellationToken ct)
    {
        if (await courses.FindAsync(e.CourseId, ct) is not { } course) return [];
        if (await advisors.FindActiveAdvisorIdAsync(e.StudentUserId, ct) is not { } advisor)
        {
            logger.LogWarning("Kayıt talebi {RequestId} için etkin danışman yok; bildirim üretilmedi.", e.RequestId);
            return [];
        }
        return [new(advisor, e.ActorUserId, NotificationTypes.EnrolmentRequested,
            $"{await NameAsync(e.StudentUserId, ct)} requested enrolment in {course.FullName}", "/advising/requests", e.CourseId)];
    }

    private async Task<IEnumerable<NotificationDraft>> DecidedAsync(EnrolmentRequestDecided e, CancellationToken ct)
    {
        if (await courses.FindAsync(e.CourseId, ct) is not { } course) return [];
        var (type, result) = e.Approved
            ? (NotificationTypes.EnrolmentApproved, "approved") : (NotificationTypes.EnrolmentRejected, "rejected");
        return [new(e.StudentUserId, e.ActorUserId, type, $"Your enrolment request for {course.FullName} was {result}",
            $"/my-enrollment-requests/{e.RequestId}", e.CourseId)];
    }

    private async Task<AssignmentInfo?> FindAssignmentAsync(int courseId, int assignmentId, CancellationToken ct) =>
        await courses.FindAsync(courseId, ct) is null ? null : await assignments.FindAsync(assignmentId, ct);

    private async Task<string> NameAsync(int userId, CancellationToken ct) =>
        (await names.GetDisplayNamesAsync([userId], ct)).GetValueOrDefault(userId, "A student");

    private static string Truncate(string title) =>
        title.Length <= Notification.TitleMaxLength ? title : title[..(Notification.TitleMaxLength - 1)] + "…";
}
