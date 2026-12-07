using Moodle.Api.Planning;
using Moodle.Application.Abstractions;
using Moodle.Application.Auth;
using Moodle.Application.Errors;

namespace Moodle.UnitTests;

/// <summary>
/// PLAN-NFR-01, PLAN-FR-05 (WBS-1 §5.5): bir plana yalnızca sahibi, atanmış danışmanı veya site yöneticisi
/// erişebilir. Saf yetki mantığı; gerçek AUTH/veritabanı olmadan sahte <see cref="ICurrentUser"/>/
/// <see cref="IAccessPolicy"/>/<see cref="IAdvisorAssignmentQuery"/> ile test edilir (GrdAuthorization'daki
/// gibi gerçek entegrasyon testi FileEndpointTests/AuthEndpointTests'te zaten var; burada yalnızca PLAN'a
/// özgü "sahip/danışman/yönetici" dallanması test edilir).
/// </summary>
public class PlanAuthorizationTests
{
    private const int Student = 6;
    private const int OtherStudent = 7;
    private const int Advisor = 5;
    private const int Stranger = 99;
    private const int SiteManager = 1;

    private static PlanAuthorization Auth(int callerId, bool isSiteManager = false) =>
        new(new StubUser(callerId), new StubPolicy(isSiteManager), new StubAdvisors());

    [Fact]
    public async Task Student_can_view_their_own_plan()
    {
        await Auth(Student).RequireCanViewAsync(Student, CancellationToken.None); // does not throw
    }

    [Fact]
    public async Task Assigned_advisor_can_view_their_students_plan()
    {
        await Auth(Advisor).RequireCanViewAsync(Student, CancellationToken.None); // ogrenci1/ogrenci2'nin danışmanı
    }

    [Fact]
    public async Task Site_manager_can_view_any_students_plan()
    {
        await Auth(SiteManager, isSiteManager: true).RequireCanViewAsync(OtherStudent, CancellationToken.None);
    }

    [Fact]
    public async Task Unrelated_user_is_rejected_with_403()
    {
        var ex = await Assert.ThrowsAsync<AppException>(
            () => Auth(Stranger).RequireCanViewAsync(Student, CancellationToken.None));
        Assert.Equal("forbidden", ex.Code);
        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task Advisor_of_a_different_student_is_rejected()
    {
        // Advisor (5) is assigned to Student (6)/OtherStudent (7) in StubAdvisors, but not to Stranger-as-student.
        var ex = await Assert.ThrowsAsync<AppException>(
            () => Auth(Advisor).RequireCanViewAsync(studentId: 42, CancellationToken.None));
        Assert.Equal("forbidden", ex.Code);
    }

    [Fact]
    public void RequireSessionUserId_returns_the_authenticated_caller()
    {
        Assert.Equal(Student, Auth(Student).RequireSessionUserId());
    }

    [Fact]
    public void Anonymous_caller_is_rejected_with_401()
    {
        var auth = new PlanAuthorization(new StubUser(null), new StubPolicy(false), new StubAdvisors());
        var ex = Assert.Throws<AppException>(() => auth.RequireSessionUserId());
        Assert.Equal("not_authenticated", ex.Code);
        Assert.Equal(401, ex.StatusCode);
    }

    private sealed class StubUser(int? userId) : ICurrentUser
    {
        public bool IsAuthenticated => userId is not null;
        public int? UserId => userId;
        public string? Username => userId is null ? null : $"user-{userId}";
    }

    private sealed class StubPolicy(bool isSiteManager) : IAccessPolicy
    {
        public Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default) =>
            Task.FromResult(isSiteManager && capability == CapabilityRules.PlanViewAll);
    }

    private sealed class StubAdvisors : IAdvisorAssignmentQuery
    {
        private static readonly IReadOnlyDictionary<int, int> Assignments = new Dictionary<int, int> { [Student] = Advisor, [OtherStudent] = Advisor };

        public Task<int?> FindActiveAdvisorIdAsync(int studentId, CancellationToken ct = default) =>
            Task.FromResult(Assignments.TryGetValue(studentId, out var advisorId) ? (int?)advisorId : null);

        public Task<IReadOnlyList<int>> GetAdviseeIdsAsync(int advisorId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<int>>(Assignments.Where(a => a.Value == advisorId).Select(a => a.Key).Order().ToList());
    }
}
