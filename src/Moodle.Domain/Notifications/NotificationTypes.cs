namespace Moodle.Domain.Notifications;

/// <summary>Kalıcı bildirim türü adları (sözleşme §5); değiştirilmez.</summary>
public static class NotificationTypes
{
    public const string AssignmentCreated = "assignment_created";
    public const string SubmissionReceived = "submission_received";
    public const string SubmissionReceipt = "submission_receipt";
    public const string AssignmentGraded = "assignment_graded";
    public const string GradeUpdated = "grade_updated";
    public const string FeedbackAdded = "feedback_added";
    public const string EnrolmentRequested = "enrolment_requested";
    public const string EnrolmentApproved = "enrolment_approved";
    public const string EnrolmentRejected = "enrolment_rejected";
}
