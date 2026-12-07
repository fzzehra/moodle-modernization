using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure;
using Moodle.Infrastructure.Fakes;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): ADV iskeleti (docs/ADV-Ortak-Sozlesmeler-v3.md §3). Sözleşme türlerinin hesaplanan
/// alanları, bellek içi sahtelerin sözleşmedeki kontrol sırası ve sonuçları, DI'de sahtelerin yalnızca geliştirme
/// bayrağıyla çözülmesi. Örnek kimlikler FakePrerequisiteQuery ve FakeAdvisorAssignmentQuery ile aynıdır:
/// SENG101=1, SENG201=2 (SENG101 ister), danışman 5, öğrenciler 6 (SENG101'i tamamladı) ve 7.
/// </summary>
public sealed class AdvSkeletonTests
{
    private const int Seng101 = 1, Seng201 = 2, Advisor = 5, Student6 = 6, Student7 = 7, Outsider = 9, Manager = 2;

    private sealed class TestUser(int? id) : ICurrentUser
    {
        public bool IsAuthenticated => id is not null;
        public int? UserId => id;
        public string? Username => id?.ToString();
    }

    private sealed class FixedCapacity(int? max) : ICapacityQuery
    {
        public Task<CourseCapacityInfo?> GetAsync(int courseId, CancellationToken ct = default) =>
            Task.FromResult<CourseCapacityInfo?>(new CourseCapacityInfo(courseId, max, 0));

        public Task<IReadOnlyList<CourseCapacityInfo>> GetAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CourseCapacityInfo>>(courseIds.Select(id => new CourseCapacityInfo(id, max, 0)).ToList());
    }

    /// <summary>Zorunlu kurallar sağlanmış, verilen dersler yumuşak uyarı olarak sağlanmamış.</summary>
    private sealed class SoftOnly(params int[] unmetSoft) : IPrerequisiteQuery
    {
        private readonly FakePrerequisiteQuery _inner = new();
        public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(int courseId, CancellationToken ct = default) => _inner.ListRulesAsync(courseId, ct);
        public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default) => _inner.ListRulesAsync(courseIds, ct);
        public Task<IReadOnlyList<CompletedCourseInfo>> ListCompletedCoursesAsync(int studentUserId, CancellationToken ct = default) => _inner.ListCompletedCoursesAsync(studentUserId, ct);
        public Task<PrerequisiteEvaluation> EvaluateAsync(int studentUserId, int courseId, CancellationToken ct = default) =>
            Task.FromResult(new PrerequisiteEvaluation(studentUserId, courseId, PrerequisiteEvaluationStatus.Evaluated, [],
                unmetSoft.Select(r => new PrerequisiteRuleInfo(r, courseId, r, PrerequisiteKind.Soft, null, 1)).ToList()));
        public Task<IReadOnlyList<PrerequisiteEvaluation>> EvaluateAsync(int studentUserId, IReadOnlyCollection<int> courseIds, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private static FakeEnrolmentRequestService Requests(FakeAdvisingState state, int? user, int? max = null,
        IPrerequisiteQuery? prerequisites = null) =>
        new(new TestUser(user), prerequisites ?? new FakePrerequisiteQuery(), new FixedCapacity(max),
            new FakeCourseEnrolmentCommand(state), new FakeAdvisorAssignmentQuery(), state);

    private static FakeAdvisorDecisionService Decisions(FakeAdvisingState state, int? user, int? max = null,
        IPrerequisiteQuery? prerequisites = null) =>
        new(new TestUser(user), new FakeAdvisorAssignmentQuery(), prerequisites ?? new FakePrerequisiteQuery(),
            new FixedCapacity(max), new FakeCourseEnrolmentCommand(state), state);

    /// <summary>Verilen ders için zorunlu ön şart sağlanmamış (K7: talepten sonra tamamlama kaydı geri alınmış gibi).</summary>
    private sealed class HardUnmet(int requiredCourseId) : IPrerequisiteQuery
    {
        private readonly FakePrerequisiteQuery _inner = new();
        public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(int courseId, CancellationToken ct = default) => _inner.ListRulesAsync(courseId, ct);
        public Task<IReadOnlyList<PrerequisiteRuleInfo>> ListRulesAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default) => _inner.ListRulesAsync(courseIds, ct);
        public Task<IReadOnlyList<CompletedCourseInfo>> ListCompletedCoursesAsync(int studentUserId, CancellationToken ct = default) => _inner.ListCompletedCoursesAsync(studentUserId, ct);
        public Task<PrerequisiteEvaluation> EvaluateAsync(int studentUserId, int courseId, CancellationToken ct = default) =>
            Task.FromResult(new PrerequisiteEvaluation(studentUserId, courseId, PrerequisiteEvaluationStatus.Evaluated,
                [new PrerequisiteRuleInfo(1, courseId, requiredCourseId, PrerequisiteKind.Hard, null, 1)], []));
        public Task<IReadOnlyList<PrerequisiteEvaluation>> EvaluateAsync(int studentUserId, IReadOnlyCollection<int> courseIds, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private sealed class ListLogger<T> : Microsoft.Extensions.Logging.ILogger<T>
    {
        public List<(Microsoft.Extensions.Logging.LogLevel Level, string Message)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId,
            TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, formatter(state, exception)));
    }

    private static async Task<AppException> Fails(Func<Task> action, int status, string code)
    {
        var error = await Assert.ThrowsAsync<AppException>(action);
        Assert.Equal((status, code), (error.StatusCode, error.Code));
        return error;
    }

    // ------------------------------------------------------------- sözleşme türleri

    [Fact]
    public void Eligibility_can_submit_only_without_any_blocker()
    {
        var met = new PrerequisiteEvaluation(6, 2, PrerequisiteEvaluationStatus.Evaluated, [], []);
        var open = new CourseCapacityInfo(2, 10, 3);
        var ok = new EnrolmentEligibility(2, met, open, false, false, false, null);
        Assert.True(ok.CanSubmit);

        var hard = new PrerequisiteRuleInfo(1, 2, 1, PrerequisiteKind.Hard, null, 1);
        Assert.False((ok with { Prerequisites = met with { UnmetHard = [hard] } }).CanSubmit);
        Assert.False((ok with { Prerequisites = met with { Status = PrerequisiteEvaluationStatus.CourseNotFound } }).CanSubmit);
        Assert.False((ok with { Capacity = new CourseCapacityInfo(2, 3, 3) }).CanSubmit);
        Assert.False((ok with { AlreadyActiveStudent = true }).CanSubmit);
        Assert.False((ok with { HasConflictingEnrolment = true }).CanSubmit);
        var pending = new EnrolmentRequestInfo(1, 2, 6, EnrolmentRequestStatus.Pending, true, null, null, null, DateTimeOffset.UnixEpoch, 1);
        Assert.False((ok with { PendingRequest = pending }).CanSubmit);
        // Yumuşak kısıt göndermeyi engellemez (ADV-FR-03).
        var soft = hard with { Kind = PrerequisiteKind.Soft };
        Assert.True((ok with { Prerequisites = met with { UnmetSoft = [soft] } }).CanSubmit);
    }

    [Fact]
    public async Task Prerequisite_fake_rejects_invalid_student_as_contract_requires()
    {
        var query = new FakePrerequisiteQuery();
        await Fails(() => query.EvaluateAsync(0, Seng201), 422, "invalid_user");
        await Fails(() => query.EvaluateAsync(-1, [Seng201]), 422, "invalid_user");
        await Fails(() => query.ListCompletedCoursesAsync(0), 422, "invalid_user");
        Assert.True((await query.EvaluateAsync(Student6, Seng201)).HardSatisfied);
    }

    // ------------------------------------------------------------- ICourseEnrolmentCommand

    [Fact]
    public async Task Command_enrols_writes_audit_and_retries_idempotently_even_when_full()
    {
        var state = new FakeAdvisingState();
        var command = new FakeCourseEnrolmentCommand(state);

        var first = await command.EnrolStudentAsync(new StudentEnrolmentCommand(Seng201, Student6, Advisor, MaxActiveStudents: 1));
        Assert.Equal(StudentEnrolmentOutcome.Enrolled, first.Outcome);
        Assert.Equal(1, first.ActiveStudents);
        Assert.NotNull(first.EnrolledAt);
        Assert.Equal(Advisor, state.GetEnrolmentAudit(Seng201, Student6)!.Value.EnrolledBy);

        // Mevcut kayıt kontenjandan önce kontrol edilir: ders dolu olsa da tekrar deneme onay sayılır.
        var retry = await command.EnrolStudentAsync(new StudentEnrolmentCommand(Seng201, Student6, Student6, MaxActiveStudents: 1));
        Assert.Equal(StudentEnrolmentOutcome.AlreadyActiveStudent, retry.Outcome);
        Assert.Equal(first.EnrolmentId, retry.EnrolmentId);
        Assert.Equal(Advisor, state.GetEnrolmentAudit(Seng201, Student6)!.Value.EnrolledBy);

        var full = await command.EnrolStudentAsync(new StudentEnrolmentCommand(Seng201, Student7, Advisor, MaxActiveStudents: 1));
        Assert.Equal(StudentEnrolmentOutcome.CapacityReached, full.Outcome);
        Assert.Null(state.FindEnrolment(Seng201, Student7));
    }

    public static TheoryData<string, bool, int?, int?> ConflictingEnrolments => new()
    {
        { "Student", true, null, null },   // askıda
        { "Teacher", false, null, null },  // başka rol
        { "Student", false, -10, -1 },     // süresi geçmiş
        { "Student", false, 1, 10 },       // henüz başlamamış
    };

    [Theory]
    [MemberData(nameof(ConflictingEnrolments))]
    public async Task Command_reports_conflicting_enrolment_and_changes_nothing(string role, bool suspended, int? startDays, int? endDays)
    {
        var state = new FakeAdvisingState();
        var now = DateTimeOffset.UtcNow;
        var id = state.AddEnrolment(Seng201, Student6, role, suspended,
            startDays is { } s ? now.AddDays(s) : null, endDays is { } e ? now.AddDays(e) : null);

        var result = await new FakeCourseEnrolmentCommand(state)
            .EnrolStudentAsync(new StudentEnrolmentCommand(Seng201, Student6, Advisor, null));

        Assert.Equal(StudentEnrolmentOutcome.ConflictingEnrolment, result.Outcome);
        Assert.Null(result.EnrolmentId);
        Assert.Equal((id, role, suspended), (result.Existing!.EnrolmentId, result.Existing.Role, result.Existing.Suspended));
        Assert.Null(state.GetEnrolmentAudit(Seng201, Student6)!.Value.EnrolledBy);
    }

    [Fact]
    public async Task K3_Authorized_manual_enrolment_may_exceed_capacity_and_is_logged()
    {
        var state = new FakeAdvisingState();
        state.AddEnrolment(Seng201, Outsider);
        state.AddEnrolment(Seng201, 30, role: "Teacher");         // K2: başka rol sayılmaz
        state.AddEnrolment(Seng201, 31, suspended: true);          // K2: askıdaki sayılmaz
        state.AddEnrolment(Seng201, 32, endsAt: DateTimeOffset.UtcNow.AddDays(-1)); // K2: süresi geçmiş sayılmaz
        var logger = new ListLogger<FakeCourseEnrolmentCommand>();
        var command = new FakeCourseEnrolmentCommand(state, logger);

        var normal = await command.EnrolStudentAsync(new StudentEnrolmentCommand(Seng201, Student6, Advisor, MaxActiveStudents: 1));
        Assert.Equal((StudentEnrolmentOutcome.CapacityReached, 1), (normal.Outcome, normal.ActiveStudents));
        Assert.Empty(logger.Entries);

        var manual = await command.EnrolStudentAsync(
            new StudentEnrolmentCommand(Seng201, Student6, Manager, MaxActiveStudents: 1, AllowOverCapacity: true));
        Assert.Equal((StudentEnrolmentOutcome.Enrolled, 2), (manual.Outcome, manual.ActiveStudents));
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Warning, Assert.Single(logger.Entries).Level);

        // Sınırın altında kalan manuel kayıt aşım logu üretmez.
        await command.EnrolStudentAsync(new StudentEnrolmentCommand(Seng101, Student7, Manager, MaxActiveStudents: 5, AllowOverCapacity: true));
        Assert.Single(logger.Entries);
    }

    [Fact]
    public async Task Command_validates_input_and_unknown_course()
    {
        var state = new FakeAdvisingState { KnownCourseIds = [Seng101] };
        var command = new FakeCourseEnrolmentCommand(state);
        await Fails(() => command.EnrolStudentAsync(new(0, Student6, Advisor, null)), 422, "invalid_course");
        await Fails(() => command.EnrolStudentAsync(new(Seng101, 0, Advisor, null)), 422, "invalid_user");
        await Fails(() => command.EnrolStudentAsync(new(Seng101, Student6, Advisor, 0)), 422, "invalid_capacity");
        await Fails(() => command.EnrolStudentAsync(new(Seng201, Student6, Advisor, null)), 404, "not_found");
    }

    // ------------------------------------------------------------- IEnrolmentRequestService

    [Fact]
    public async Task Submit_requires_session()
    {
        var service = Requests(new FakeAdvisingState(), user: null);
        await Fails(() => service.SubmitAsync(Seng201), 401, "not_authenticated");
        await Fails(() => service.ListMineAsync(), 401, "not_authenticated");
    }

    [Fact]
    public async Task Submit_rejects_unmet_hard_prerequisite_without_creating_request()
    {
        var state = new FakeAdvisingState();
        var service = Requests(state, Student7);

        await Fails(() => service.SubmitAsync(Seng201), 422, AdvErrorCodes.PrerequisiteNotMet);

        Assert.Empty(await service.ListMineAsync());
        Assert.False((await service.GetEligibilityAsync(Seng201)).CanSubmit);
    }

    [Fact]
    public async Task Submit_auto_approves_with_soft_warnings_and_enrols_as_student()
    {
        var state = new FakeAdvisingState();
        var service = Requests(state, Student6, prerequisites: new SoftOnly(Seng101));

        var result = await service.SubmitAsync(Seng201);

        Assert.Equal(EnrolmentRequestStatus.AutoApproved, result.Request.Status);
        Assert.Null(result.Request.DecidedByUserId);
        Assert.NotNull(result.Request.DecidedAt);
        Assert.Equal(Seng101, Assert.Single(result.SoftWarnings).RequiredCourseId);
        Assert.Equal(Student6, state.GetEnrolmentAudit(Seng201, Student6)!.Value.EnrolledBy);
        await Fails(() => service.SubmitAsync(Seng201), 409, AdvErrorCodes.AlreadyEnrolled);
        Assert.True((await service.GetEligibilityAsync(Seng201)).AlreadyActiveStudent);
    }

    [Fact]
    public async Task Submit_creates_pending_request_when_approval_is_required_and_blocks_duplicates()
    {
        var state = new FakeAdvisingState();
        state.CoursesRequiringApproval.Add(Seng201);
        var service = Requests(state, Student6);

        var result = await service.SubmitAsync(Seng201);

        Assert.Equal((EnrolmentRequestStatus.Pending, true, 1L),
            (result.Request.Status, result.Request.RequiresAdvisorApproval, result.Request.Version));
        Assert.Null(state.FindEnrolment(Seng201, Student6));
        await Fails(() => service.SubmitAsync(Seng201), 409, AdvErrorCodes.RequestPending);
        Assert.Equal(result.Request.Id, (await service.GetEligibilityAsync(Seng201)).PendingRequest!.Id);
    }

    [Fact]
    public async Task Submit_reports_conflicting_enrolment_and_full_course()
    {
        var state = new FakeAdvisingState();
        state.AddEnrolment(Seng201, Student6, suspended: true);
        await Fails(() => Requests(state, Student6).SubmitAsync(Seng201), 409, AdvErrorCodes.EnrolmentConflict);

        var fullState = new FakeAdvisingState();
        fullState.AddEnrolment(Seng101, Outsider);
        await Fails(() => Requests(fullState, Student6, max: 1).SubmitAsync(Seng101), 409, AdvErrorCodes.CourseFull);
        Assert.Empty(await Requests(fullState, Student6, max: 1).ListMineAsync());
    }

    [Fact]
    public async Task Submit_completes_half_finished_auto_approval()
    {
        var state = new FakeAdvisingState();
        var pending = state.AddRequest(Seng201, Student6, requiresApproval: false, DateTimeOffset.UtcNow);
        state.AddEnrolment(Seng201, Student6);

        var result = await Requests(state, Student6).SubmitAsync(Seng201);

        Assert.Equal((pending.Id, EnrolmentRequestStatus.AutoApproved), (result.Request.Id, result.Request.Status));
    }

    [Fact]
    public async Task Submit_marks_new_requests_created_and_a_completed_half_finished_request_not_created()
    {
        var state = new FakeAdvisingState();
        Assert.True((await Requests(state, Student6).SubmitAsync(Seng201)).Created);    // HTTP 201

        state.AddRequest(Seng101, Student7, requiresApproval: false, DateTimeOffset.UtcNow);
        state.AddEnrolment(Seng101, Student7);
        Assert.False((await Requests(state, Student7).SubmitAsync(Seng101)).Created);   // HTTP 200
    }

    [Fact]
    public async Task Recovery_completes_only_the_callers_own_no_approval_pending_request_while_active_student()
    {
        var state = new FakeAdvisingState();
        var pending = state.AddRequest(Seng201, Student6, requiresApproval: false, DateTimeOffset.UtcNow);
        state.AddEnrolment(Seng201, Student6);

        // Başka kullanıcı (bu derste talebi yok) başkasının talebini tamamlayamaz.
        Assert.Null(await Requests(state, Student7).CompleteOwnHalfFinishedAsync(Seng201));
        Assert.Equal(EnrolmentRequestStatus.Pending, pending.Status);

        var result = await Requests(state, Student6).CompleteOwnHalfFinishedAsync(Seng201);
        Assert.NotNull(result);
        Assert.False(result.Created);
        Assert.Equal((pending.Id, EnrolmentRequestStatus.AutoApproved, 2L), (result.Request.Id, result.Request.Status, result.Request.Version));
        Assert.Single(await Requests(state, Student6).ListMineAsync());                      // yeni talep yok

        Assert.Null(await Requests(state, Student6).CompleteOwnHalfFinishedAsync(Seng201)); // tamamlanacak talep kalmadı
        await Fails(() => Requests(state, null).CompleteOwnHalfFinishedAsync(Seng201), 401, "not_authenticated");
    }

    [Theory]
    [InlineData("manager")]
    [InlineData("approval")]
    [InlineData("suspended")]
    [InlineData("teacher")]
    [InlineData("expired")]
    [InlineData("no-enrolment")]
    public async Task Recovery_is_refused_and_writes_nothing_when_conditions_are_not_met(string scenario)
    {
        var state = new FakeAdvisingState();
        var user = scenario == "manager" ? Manager : Student6;
        var pending = state.AddRequest(Seng201, user, requiresApproval: scenario == "approval", DateTimeOffset.UtcNow);
        if (scenario != "no-enrolment")
            state.AddEnrolment(Seng201, user, role: scenario == "teacher" ? "Teacher" : "Student", suspended: scenario == "suspended",
                endsAt: scenario == "expired" ? DateTimeOffset.UtcNow.AddDays(-1) : null);

        Assert.Null(await Requests(state, user).CompleteOwnHalfFinishedAsync(Seng201));
        Assert.Equal((EnrolmentRequestStatus.Pending, 1L), (pending.Status, pending.Version));
        Assert.Single(await Requests(state, user).ListMineAsync());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Recovery_reconciles_despite_capacity_or_prerequisite_violations_and_records_them(bool overCapacity, bool unmetHard)
    {
        // SENG201, SENG101'i zorunlu ister: öğrenci 6 tamamladı, 7 tamamlamadı.
        var student = unmetHard ? Student7 : Student6;
        var state = new FakeAdvisingState();
        var pending = state.AddRequest(Seng201, student, requiresApproval: false, DateTimeOffset.UtcNow);
        state.AddEnrolment(Seng201, student);
        if (overCapacity)
            state.AddEnrolment(Seng201, Outsider);   // sınır 1, öğrenciyle birlikte 2 sayılır (öğrenci bir kez)

        var result = await Requests(state, student, max: overCapacity ? 1 : null).CompleteOwnHalfFinishedAsync(Seng201);

        Assert.NotNull(result);
        Assert.Equal((EnrolmentRequestStatus.AutoApproved, (int?)null, false),
            (result.Request.Status, result.Request.DecidedByUserId, result.Created));
        Assert.Equal(overCapacity, result.Request.Reason?.Contains("kontenjan aşımı (sayılan 2/1)") == true);
        Assert.Equal(unmetHard, result.Request.Reason?.Contains($"zorunlu ön koşul sağlanmıyor (ders {Seng101})") == true);
        Assert.Equal(overCapacity || unmetHard, result.Request.Reason is not null);
        Assert.Equal(result.Request.Reason, (await Requests(state, Manager).GetAsync(pending.Id)).Reason);   // yönetici görür
    }

    [Fact]
    public async Task Normal_submission_still_enforces_capacity_and_hard_prerequisites()
    {
        var state = new FakeAdvisingState();
        await Fails(() => Requests(state, Student7).SubmitAsync(Seng201), 422, AdvErrorCodes.PrerequisiteNotMet);
        state.AddEnrolment(Seng101, Outsider);
        await Fails(() => Requests(state, Student6, max: 1).SubmitAsync(Seng101), 409, AdvErrorCodes.CourseFull);
        Assert.Empty(await Requests(state, Student6).ListMineAsync());
        Assert.Empty(await Requests(state, Student7).ListMineAsync());
    }

    [Fact]
    public async Task Half_finished_completion_and_recovery_on_a_deleted_course_return_409_and_keep_the_request()
    {
        var state = new FakeAdvisingState { KnownCourseIds = [Seng101] };   // SENG201 silinmiş
        var pending = state.AddRequest(Seng201, Student6, requiresApproval: false, DateTimeOffset.UtcNow);
        state.AddEnrolment(Seng201, Student6);

        await Fails(() => Requests(state, Student6).CompleteOwnHalfFinishedAsync(Seng201), 409, AdvErrorCodes.CourseDeleted);
        await Fails(() => Requests(state, Student6).SubmitAsync(Seng201), 409, AdvErrorCodes.CourseDeleted);
        Assert.Equal((EnrolmentRequestStatus.Pending, 1L), (pending.Status, pending.Version));
    }

    [Fact]
    public async Task Request_is_visible_to_owner_advisor_and_manager_only()
    {
        var state = new FakeAdvisingState();
        state.CoursesRequiringApproval.Add(Seng201);
        var id = (await Requests(state, Student6).SubmitAsync(Seng201)).Request.Id;

        foreach (var reader in new[] { Student6, Advisor, Manager })
            Assert.Equal(id, (await Requests(state, reader).GetAsync(id)).Id);
        await Fails(() => Requests(state, Outsider).GetAsync(id), 404, "not_found");
        await Fails(() => Requests(state, Student6).GetAsync(id + 100), 404, "not_found");
    }

    // ------------------------------------------------------------- IAdvisorDecisionService

    private static async Task<(FakeAdvisingState State, EnrolmentRequestInfo Request)> PendingAsync()
    {
        var state = new FakeAdvisingState();
        state.CoursesRequiringApproval.Add(Seng201);
        return (state, (await Requests(state, Student6).SubmitAsync(Seng201)).Request);
    }

    [Fact]
    public async Task Approve_by_assigned_advisor_enrols_and_records_decision()
    {
        var (state, request) = await PendingAsync();

        var decided = await Decisions(state, Advisor).DecideAsync(request.Id, new AdvisorDecisionRequest(AdvisorDecision.Approve, null, request.Version));

        Assert.Equal((EnrolmentRequestStatus.Approved, Advisor, 2L),
            (decided.Status, decided.DecidedByUserId, decided.Version));
        Assert.NotNull(decided.DecidedAt);
        Assert.Equal(Advisor, state.GetEnrolmentAudit(Seng201, Student6)!.Value.EnrolledBy);
        await Fails(() => Decisions(state, Advisor).DecideAsync(request.Id, new(AdvisorDecision.Approve, null, decided.Version)),
            409, AdvErrorCodes.RequestNotPending);
    }

    [Fact]
    public async Task Decision_checks_follow_contract_order()
    {
        var (state, request) = await PendingAsync();
        var approve = new AdvisorDecisionRequest(AdvisorDecision.Approve, null, request.Version);

        await Fails(() => Decisions(state, null).DecideAsync(request.Id, approve), 401, "not_authenticated");
        await Fails(() => Decisions(state, Advisor).DecideAsync(request.Id + 100, approve), 404, "not_found");
        await Fails(() => Decisions(state, Outsider).DecideAsync(request.Id, approve), 403, "forbidden");
        await Fails(() => Decisions(state, Advisor).DecideAsync(request.Id, approve with { Version = 99 }), 409, "version_conflict");
        await Fails(() => Decisions(state, Advisor).DecideAsync(request.Id, new(AdvisorDecision.Reject, "  ", request.Version)),
            422, AdvErrorCodes.ReasonRequired);

        var rejected = await Decisions(state, Manager).DecideAsync(request.Id, new(AdvisorDecision.Reject, " Ön koşul yetersiz ", request.Version));
        Assert.Equal((EnrolmentRequestStatus.Rejected, Manager, "Ön koşul yetersiz"),
            (rejected.Status, rejected.DecidedByUserId, rejected.Reason));
        Assert.Null(state.FindEnrolment(Seng201, Student6));
    }

    [Fact]
    public async Task Approve_on_full_course_or_conflict_keeps_request_pending()
    {
        var (state, request) = await PendingAsync();
        state.AddEnrolment(Seng201, Outsider);

        await Fails(() => Decisions(state, Advisor, max: 1).DecideAsync(request.Id, new(AdvisorDecision.Approve, null, request.Version)),
            409, AdvErrorCodes.CourseFull);
        var stillPending = await Requests(state, Student6).GetAsync(request.Id);
        Assert.Equal((EnrolmentRequestStatus.Pending, request.Version), (stillPending.Status, stillPending.Version));

        state.AddEnrolment(Seng201, Student6, role: "Teacher");
        await Fails(() => Decisions(state, Advisor).DecideAsync(request.Id, new(AdvisorDecision.Approve, null, request.Version)),
            409, AdvErrorCodes.EnrolmentConflict);
    }

    [Fact]
    public async Task K7_Approve_rechecks_hard_prerequisite_and_keeps_request_pending()
    {
        var (state, request) = await PendingAsync();

        await Fails(() => Decisions(state, Advisor, prerequisites: new HardUnmet(Seng101))
                .DecideAsync(request.Id, new(AdvisorDecision.Approve, null, request.Version)),
            409, AdvErrorCodes.PrerequisiteNoLongerMet);

        var stillPending = await Requests(state, Student6).GetAsync(request.Id);
        Assert.Equal((EnrolmentRequestStatus.Pending, request.Version), (stillPending.Status, stillPending.Version));
        Assert.Null(state.FindEnrolment(Seng201, Student6));
        // Ret ön şarttan etkilenmez.
        var rejected = await Decisions(state, Advisor, prerequisites: new HardUnmet(Seng101))
            .DecideAsync(request.Id, new(AdvisorDecision.Reject, "Ön şart yok", request.Version));
        Assert.Equal(EnrolmentRequestStatus.Rejected, rejected.Status);
    }

    [Fact]
    public async Task Reject_is_refused_when_student_is_already_enrolled()
    {
        var (state, request) = await PendingAsync();
        state.AddEnrolment(Seng201, Student6);

        await Fails(() => Decisions(state, Advisor).DecideAsync(request.Id, new(AdvisorDecision.Reject, "Gerekçe", request.Version)),
            409, AdvErrorCodes.AlreadyEnrolled);
    }

    [Fact]
    public async Task List_pending_returns_own_students_and_restricts_other_advisors_to_manager()
    {
        var (state, request) = await PendingAsync();

        Assert.Equal(request.Id, Assert.Single(await Decisions(state, Advisor).ListPendingAsync()).Id);
        Assert.Empty(await Decisions(state, Outsider).ListPendingAsync());
        await Fails(() => Decisions(state, Outsider).ListPendingAsync(Advisor), 403, "forbidden");
        Assert.Single(await Decisions(state, Manager).ListPendingAsync(Advisor));
    }

    [Fact]
    public async Task List_pending_without_parameter_returns_every_pending_approval_to_the_manager_only()
    {
        const int Unassigned = 8;
        var (state, own) = await PendingAsync();
        var unassigned = state.AddRequest(Seng201, Unassigned, requiresApproval: true, DateTimeOffset.UtcNow);
        state.AddRequest(Seng101, Student7, requiresApproval: false, DateTimeOffset.UtcNow);   // yarım kalan otomatik onay

        Assert.Equal([own.Id, unassigned.Id], (await Decisions(state, Manager).ListPendingAsync()).Select(r => r.Id));
        Assert.Empty(await Decisions(state, Manager).ListPendingAsync(Manager));   // kendi öğrencileri: yok
        Assert.Equal([own.Id], (await Decisions(state, Advisor).ListPendingAsync()).Select(r => r.Id));
        Assert.Empty(await Decisions(state, Outsider).ListPendingAsync());
    }

    [Fact]
    public async Task Decision_on_a_request_without_advisor_approval_is_409_and_changes_nothing()
    {
        var state = new FakeAdvisingState();
        var request = state.AddRequest(Seng201, Student6, requiresApproval: false, DateTimeOffset.UtcNow);

        await Fails(() => Decisions(state, Advisor).DecideAsync(request.Id, new(AdvisorDecision.Approve, null, request.Version)),
            409, AdvErrorCodes.RequestNotPending);
        await Fails(() => Decisions(state, Manager).DecideAsync(request.Id, new(AdvisorDecision.Reject, "Gerekçe", request.Version)),
            409, AdvErrorCodes.RequestNotPending);
        Assert.Equal((EnrolmentRequestStatus.Pending, 1L), (request.Status, request.Version));
        Assert.Null(state.FindEnrolment(Seng201, Student6));
    }

    // ------------------------------------------------------------- DI

    [Fact]
    public void Adv_fakes_resolve_only_with_development_fakes()
    {
        // Program.cs MoodleDbContext'i ayrıca kaydeder; gerçek AUTH kimliği (talep servisinin bağımlılığı) ona dayanır. Bağlantı açılmaz.
        using (var production = new ServiceCollection().AddInfrastructure()
                   .AddDbContext<Moodle.Infrastructure.Persistence.MoodleDbContext>(o => o.UseNpgsql("Host=unused;Database=unused"))
                   .BuildServiceProvider())
        using (var scope = production.CreateScope())
        {
            Assert.IsType<Moodle.Infrastructure.Courses.CrsCourseEnrolmentCommand>(scope.ServiceProvider.GetRequiredService<ICourseEnrolmentCommand>());
            Assert.IsType<Moodle.Infrastructure.Advising.AdvEnrolmentRequestService>(scope.ServiceProvider.GetRequiredService<IEnrolmentRequestService>());
            Assert.IsType<Moodle.Infrastructure.Advising.AdvAdvisorDecisionService>(scope.ServiceProvider.GetRequiredService<IAdvisorDecisionService>());
        }

        using var development = new ServiceCollection().AddInfrastructure(useDevelopmentFakes: true).BuildServiceProvider();
        using var devScope = development.CreateScope();
        Assert.IsType<FakeCourseEnrolmentCommand>(devScope.ServiceProvider.GetRequiredService<ICourseEnrolmentCommand>());
        Assert.IsType<FakeEnrolmentRequestService>(devScope.ServiceProvider.GetRequiredService<IEnrolmentRequestService>());
        Assert.IsType<FakeAdvisorDecisionService>(devScope.ServiceProvider.GetRequiredService<IAdvisorDecisionService>());
    }
}
