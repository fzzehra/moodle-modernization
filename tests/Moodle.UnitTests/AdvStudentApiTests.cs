using Moodle.Api.Advising;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Fakes;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): ADV 1 öğrenci kayıt talebi API'sinin saf parçaları. Uygunluk görünümü ADV kurallarını K4
/// <c>adv.request.create</c> sonucuyla birleştirir; <see cref="AdvAuthorization"/> oturumu ve yeteneği ayrı ayrı denetler.
/// Uçların kendisi gerçek PostgreSQL'de <c>Moodle.IntegrationTests.AdvStudentApiTests</c> ile sınanır.
/// </summary>
public sealed class AdvStudentApiTests
{
    private const int Course = 11;

    private static EnrolmentEligibility Eligibility(bool hardSatisfied = true, bool full = false, bool active = false,
        bool conflicting = false, bool pending = false) => new(
        Course,
        new PrerequisiteEvaluation(7, Course, PrerequisiteEvaluationStatus.Evaluated,
            hardSatisfied ? [] : [new PrerequisiteRuleInfo(1, Course, 3, PrerequisiteKind.Hard, null, 1)], []),
        new CourseCapacityInfo(Course, full ? 1 : null, full ? 1 : 0),
        RequiresAdvisorApproval: false, active, conflicting,
        pending ? new EnrolmentRequestInfo(1, Course, 7, EnrolmentRequestStatus.Pending, true, null, null, null, DateTimeOffset.UnixEpoch, 1) : null);

    private static AdvEligibilityView View(EnrolmentEligibility e, bool requestCreateAllowed)
    {
        var hard = new PrerequisiteDisclosure(e.Prerequisites.UnmetHard.Select(rule =>
            new VisiblePrerequisite(rule, new CourseInfo(rule.RequiredCourseId, 1, "Basics", "B", true, null, null))).ToArray(), false);
        return AdvEligibilityView.From(e, requestCreateAllowed, hard, new PrerequisiteDisclosure([], false));
    }

    [Fact]
    public void Eligibility_view_can_submit_only_when_adv_rules_and_k4_capability_both_allow()
    {
        var open = View(Eligibility(), requestCreateAllowed: true);
        Assert.True(open.CanSubmit);
        Assert.True(open.RequestCreateAllowed);

        var denied = View(Eligibility(), requestCreateAllowed: false);
        Assert.False(denied.CanSubmit);                    // ör. site yöneticisi ya da derste rolü olan kullanıcı
        Assert.False(denied.RequestCreateAllowed);
    }

    [Theory]
    [InlineData(false, false, false, false, false)]
    [InlineData(true, true, false, false, false)]
    [InlineData(true, false, true, false, false)]
    [InlineData(true, false, false, true, false)]
    [InlineData(true, false, false, false, true)]
    public void Eligibility_view_keeps_adv_reasons_and_never_allows_what_the_service_rejects(
        bool hardSatisfied, bool full, bool active, bool conflicting, bool pending)
    {
        var eligibility = Eligibility(hardSatisfied, full, active, conflicting, pending);
        var view = View(eligibility, requestCreateAllowed: true);

        Assert.False(eligibility.CanSubmit);
        Assert.False(view.CanSubmit);
        Assert.Equal((eligibility.CourseId, eligibility.Prerequisites.HardSatisfied, eligibility.Capacity, eligibility.AlreadyActiveStudent,
                eligibility.HasConflictingEnrolment, eligibility.PendingRequest),
            (view.CourseId, view.Prerequisites.HardSatisfied, view.Capacity, view.AlreadyActiveStudent, view.HasConflictingEnrolment, view.PendingRequest));
    }

    // ------------------------------------------------------------- AdvAuthorization

    private sealed class TestUser(int? id) : ICurrentUser
    {
        public bool IsAuthenticated => id is not null;
        public int? UserId => id;
        public string? Username => id?.ToString();
    }

    private sealed class RecordingPolicy(bool allow) : IAccessPolicy
    {
        public List<(int UserId, string Capability, ContextRef Context)> Asked { get; } = [];

        public Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default)
        {
            Asked.Add((userId, capability, context));
            return Task.FromResult(allow);
        }
    }

    [Fact]
    public async Task Authorization_requires_a_session_before_asking_any_capability()
    {
        var policy = new RecordingPolicy(allow: true);
        var auth = new AdvAuthorization(new TestUser(null), policy);

        Assert.Equal((401, "not_authenticated"), Code(Assert.Throws<AppException>(() => auth.RequireSession())));
        var error = await Assert.ThrowsAsync<AppException>(() =>
            auth.RequireAsync(CapabilityRules.AdvRequestCreate, ContextRef.ForCourse(Course), CancellationToken.None));
        Assert.Equal((401, "not_authenticated"), Code(error));
        Assert.Empty(policy.Asked);
    }

    [Fact]
    public async Task Authorization_asks_adv_request_create_in_the_course_context_and_maps_denial_to_403()
    {
        var policy = new RecordingPolicy(allow: false);
        var auth = new AdvAuthorization(new TestUser(7), policy);

        Assert.Equal(7, auth.RequireSession());
        var error = await Assert.ThrowsAsync<AppException>(() =>
            auth.RequireAsync(CapabilityRules.AdvRequestCreate, ContextRef.ForCourse(Course), CancellationToken.None));
        Assert.Equal((403, "forbidden"), Code(error));
        Assert.False(await auth.HasAsync(7, CapabilityRules.AdvRequestCreate, ContextRef.ForCourse(Course), CancellationToken.None));
        Assert.All(policy.Asked, x => Assert.Equal((7, CapabilityRules.AdvRequestCreate, ContextRef.ForCourse(Course)), x));
    }

    [Fact]
    public void Forbidden_is_the_single_403_shape_used_when_k4_denies_and_recovery_does_not_apply()
    {
        Assert.Equal((403, "forbidden"), Code(AdvAuthorization.Forbidden()));
    }

    [Fact]
    public void Course_deleted_code_is_shared_by_adv1_and_adv2()
    {
        Assert.Equal("adv_course_deleted", AdvErrorCodes.CourseDeleted);
        Assert.Equal(AdvErrorCodes.CourseDeleted, Moodle.Infrastructure.Advising.AdvAdvisorDecisionService.CourseDeleted);
    }

    [Fact]
    public void Authorization_refuses_auth_placeholders_with_503()
    {
        var withFakeUser = new AdvAuthorization(new FakeCurrentUser(), new RecordingPolicy(allow: true));
        Assert.Equal((503, "auth_not_ready"), Code(Assert.Throws<AppException>(() => withFakeUser.RequireSession())));
    }

    private static (int, string) Code(AppException e) => (e.StatusCode, e.Code);
}
