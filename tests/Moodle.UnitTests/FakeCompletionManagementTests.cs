using Moodle.Application.Abstractions;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Fakes;

namespace Moodle.UnitTests;

public sealed class FakeCompletionManagementTests
{
    [Fact]
    public async Task Fake_management_and_prerequisite_query_share_manual_and_imported_records()
    {
        var state = new FakeAdvisingState { KnownCourseIds = [1] };
        var at = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);
        state.Completions[(1, 7)] = new(7, 1, at, CompletionSource.MoodleImport);
        var service = new FakeCompletionManagementService(new User(), new Access(), state);
        var query = new FakePrerequisiteQuery(state);
        var manual = await service.PutAsync(1, 8, at);
        Assert.Equal(manual, Assert.Single(await query.ListCompletedCoursesAsync(8)));
        Assert.Equal("adv_completion_imported",
            (await Assert.ThrowsAsync<AppException>(() => service.PutAsync(1, 7, at.AddDays(1)))).Code);
        Assert.Equal("adv_completion_imported",
            (await Assert.ThrowsAsync<AppException>(() => service.DeleteAsync(1, 7))).Code);
        await service.DeleteAsync(1, 8);
        Assert.Empty(await query.ListCompletedCoursesAsync(8));
        Assert.Contains(await service.ListAsync(1), row => row.Source == CompletionSource.MoodleImport);
        Assert.Equal("not_found", (await Assert.ThrowsAsync<AppException>(() => service.PutAsync(1, 99, at))).Code);
    }

    [Fact]
    public async Task Development_fake_identity_can_manage_the_fake_store()
    {
        var service = new FakeCompletionManagementService(new FakeCurrentUser(), new FakeAccessPolicy(), new FakeAdvisingState());
        Assert.Contains(await service.ListAsync(1), row => row.StudentUserId == 6);
    }

    private sealed class User : ICurrentUser
    {
        public int? UserId => 2;
        public bool IsAuthenticated => true;
        public string? Username => "teacher";
    }

    private sealed class Access : IAccessPolicy
    {
        public Task<bool> HasCapabilityAsync(int userId, string capability, ContextRef context, CancellationToken ct = default) =>
            Task.FromResult(userId == 2 && capability == "adv.completion.manage" && context == ContextRef.ForCourse(1));
    }
}
