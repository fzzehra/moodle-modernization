using Microsoft.Extensions.Logging.Abstractions;
using Moodle.Application.Abstractions;
using Moodle.Application.Events;
using Moodle.Application.Notifications;
using Moodle.Domain.Notifications;

namespace Moodle.UnitTests;

/// <summary>YZ destekli (Claude Code): olaydan bildirim üretimi (docs/NTF-Ortak-Olay-Sozlesmesi.md §5).</summary>
public class NotificationComposerTests
{
    private const int Course = 7, Assignment = 20, Learner = 3, Teacher = 40, Advisor = 50;
    private readonly World _world = new();

    [Fact]
    public async Task New_assignment_goes_to_every_required_learner()
    {
        _world.Learners = [3, 4];
        Assert.Equal(
            [new(3, Teacher, NotificationTypes.AssignmentCreated, "New assignment: Essay", "/assignments/20", Course),
             new(4, Teacher, NotificationTypes.AssignmentCreated, "New assignment: Essay", "/assignments/20", Course)],
            await ComposeAsync(new AssignmentCreated(Course, Assignment, Teacher)));
    }

    [Fact]
    public async Task New_assignment_in_a_hidden_course_is_not_announced()
    {
        _world.CourseVisible = false;
        Assert.Empty(await ComposeAsync(new AssignmentCreated(Course, Assignment, Teacher)));
    }

    [Fact]
    public async Task Submission_notifies_teachers_and_confirms_to_the_learner_without_a_sender()
    {
        _world.Teachers = [40, 41];
        Assert.Equal(
            [new(40, Learner, NotificationTypes.SubmissionReceived, "Ada Yilmaz submitted Essay", "/assignments/20/submissions/9", Course),
             new(41, Learner, NotificationTypes.SubmissionReceived, "Ada Yilmaz submitted Essay", "/assignments/20/submissions/9", Course),
             new(Learner, null, NotificationTypes.SubmissionReceipt, "Your submission for Essay was received", "/assignments/20", Course)],
            await ComposeAsync(new AssignmentSubmitted(Course, Assignment, 9, Learner, Learner)));
    }

    [Theory]
    [InlineData(GradeChange.FirstGrade, NotificationTypes.AssignmentGraded, "Your assignment was graded: Essay")]
    [InlineData(GradeChange.GradeUpdated, NotificationTypes.GradeUpdated, "Your grade was updated: Essay")]
    [InlineData(GradeChange.FeedbackOnly, NotificationTypes.FeedbackAdded, "New feedback on your assignment: Essay")]
    public async Task Each_grade_change_has_its_own_text(GradeChange change, string type, string title) =>
        Assert.Equal([new(Learner, Teacher, type, title, "/courses/7/my-grades", Course)],
            await ComposeAsync(new AssignmentGraded(Course, Assignment, Learner, change, Teacher)));

    [Fact]
    public async Task Enrolment_request_goes_to_the_active_advisor()
    {
        Assert.Equal([new(Advisor, Learner, NotificationTypes.EnrolmentRequested, "Ada Yilmaz requested enrolment in Algorithms", "/advising/requests", Course)],
            await ComposeAsync(new EnrolmentRequestCreated(Course, 11, Learner, Learner)));
        _world.ActiveAdvisor = null;
        Assert.Empty(await ComposeAsync(new EnrolmentRequestCreated(Course, 11, Learner, Learner)));
    }

    [Theory]
    [InlineData(true, NotificationTypes.EnrolmentApproved, "Your enrolment request for Algorithms was approved")]
    [InlineData(false, NotificationTypes.EnrolmentRejected, "Your enrolment request for Algorithms was rejected")]
    public async Task Decision_goes_to_the_student(bool approved, string type, string title) =>
        Assert.Equal([new(Learner, Advisor, type, title, "/my-enrollment-requests/11", Course)],
            await ComposeAsync(new EnrolmentRequestDecided(Course, 11, Learner, approved, Advisor)));

    [Fact]
    public async Task Nobody_is_notified_about_their_own_action()
    {
        _world.Learners = [Teacher, 4];
        Assert.Equal([4], (await ComposeAsync(new AssignmentCreated(Course, Assignment, Teacher))).Select(d => d.RecipientUserId));
        Assert.Empty(await ComposeAsync(new AssignmentGraded(Course, Assignment, Learner, GradeChange.FirstGrade, Learner)));
    }

    [Fact]
    public async Task Deleted_course_or_assignment_produces_nothing()
    {
        DomainEvent[] assignmentEvents = [new AssignmentCreated(Course, Assignment, Teacher), new AssignmentSubmitted(Course, Assignment, 9, Learner, Learner),
            new AssignmentGraded(Course, Assignment, Learner, GradeChange.FirstGrade, Teacher)];
        DomainEvent[] requestEvents = [new EnrolmentRequestCreated(Course, 11, Learner, Learner), new EnrolmentRequestDecided(Course, 11, Learner, true, Advisor)];

        _world.AssignmentExists = false;
        foreach (var e in assignmentEvents) Assert.Empty(await ComposeAsync(e));
        (_world.AssignmentExists, _world.CourseExists) = (true, false);
        foreach (var e in assignmentEvents.Concat(requestEvents)) Assert.Empty(await ComposeAsync(e));
    }

    [Fact]
    public async Task Long_titles_fit_the_column_and_an_unknown_name_has_a_fallback()
    {
        _world.AssignmentTitle = new string('x', 600);
        _world.Names.Clear();
        var drafts = await ComposeAsync(new AssignmentSubmitted(Course, Assignment, 9, Learner, Learner));
        Assert.All(drafts, d => Assert.Equal(Notification.TitleMaxLength, d.Title.Length));
        Assert.StartsWith("A student submitted ", drafts[0].Title);
    }

    private Task<IReadOnlyList<NotificationDraft>> ComposeAsync(DomainEvent e) =>
        new NotificationComposer(_world, _world, _world, _world, _world, _world, NullLogger<NotificationComposer>.Instance).ComposeAsync(e);

    private sealed class World : ICourseDirectory, IAssignmentQuery, IAssignmentLearnerQuery, ICourseTeacherQuery, IAdvisorAssignmentQuery, IUserNameQuery
    {
        public bool CourseExists = true, CourseVisible = true, AssignmentExists = true;
        public string AssignmentTitle = "Essay";
        public int[] Learners = [Learner], Teachers = [Teacher];
        public int? ActiveAdvisor = Advisor;
        public Dictionary<int, string> Names = new() { [Learner] = "Ada Yilmaz" };

        Task<CourseInfo?> ICourseDirectory.FindAsync(int courseId, CancellationToken ct) =>
            Task.FromResult(CourseExists ? new CourseInfo(courseId, 1, "Algorithms", "ALG", CourseVisible, null, null) : null);
        Task<AssignmentInfo?> IAssignmentQuery.FindAsync(int assignmentId, CancellationToken ct) =>
            Task.FromResult(AssignmentExists ? new AssignmentInfo(assignmentId, Course, AssignmentTitle, null, null, null, false) : null);
        public Task<bool> HasSubmittedAsync(int assignmentId, int learnerId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<AssignmentInfo>> ListAsync(int afterId, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<int>> ListRequiredLearnerIdsAsync(int courseId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<int>>(Learners);
        public Task<IReadOnlyList<int>> ListActiveTeacherIdsAsync(int courseId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<int>>(Teachers);
        public Task<int?> FindActiveAdvisorIdAsync(int studentId, CancellationToken ct = default) => Task.FromResult(ActiveAdvisor);
        public Task<IReadOnlyList<int>> GetAdviseeIdsAsync(int advisorId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(IReadOnlyCollection<int> userIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<int, string>>(Names);
    }
}
