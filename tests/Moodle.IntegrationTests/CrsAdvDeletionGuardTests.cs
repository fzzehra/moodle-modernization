using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moodle.Application.Courses;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.Courses;

namespace Moodle.IntegrationTests;

public sealed class CrsAdvDeletionGuardTests(CrsApiFixture fixture) : IClassFixture<CrsApiFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Delete_returns_409_for_a_required_course_without_enqueuing(bool background)
    {
        var (required, dependent) = await CreateCoursesAsync();
        await using var adv = fixture.Database.CreateAdvContext();
        await AddRuleAsync(adv, dependent, required);

        var settings = new Dictionary<string, string?>
        {
            ["Crs:BackgroundDeletion:Enabled"] = background.ToString(),
            ["Crs:BackgroundDeletion:PollIntervalMilliseconds"] = "3600000"
        };
        await using var factory = fixture.CreateFactory(settings: settings);
        using var client = factory.CreateClient();
        using var response = await client.DeleteAsync($"/api/v1/courses/{required}");
        await CrsApiTestSupport.AssertErrorAsync(response, HttpStatusCode.Conflict,
            ICourseDeletionGuard.PrerequisiteConflict);

        await using var crs = fixture.Database.CreateContext();
        Assert.True(await crs.Courses.AnyAsync(course => course.Id == required));
        Assert.DoesNotContain("course.deleted", await CrsBackgroundDeletionPostgresTests.EventsAsync(crs, required));
        Assert.Equal(0, await crs.Database.SqlQuery<int>($"""
            SELECT count(*)::integer AS "Value" FROM crs_course_deletion_jobs WHERE "CourseId" = {required}
            """).SingleAsync());
    }

    [Fact]
    public async Task Missing_course_remains_404_even_if_an_old_rule_references_it()
    {
        var (_, dependent) = await CreateCoursesAsync();
        await using var adv = fixture.Database.CreateAdvContext();
        await AddRuleAsync(adv, dependent, int.MaxValue);
        await using var factory = fixture.CreateFactory();
        using var client = factory.CreateClient();
        using var response = await client.DeleteAsync($"/api/v1/courses/{int.MaxValue}");
        await CrsApiTestSupport.AssertErrorAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Worker_rechecks_rules_after_enqueuing_and_does_not_retry_a_conflict()
    {
        var (required, dependent) = await CreateCoursesAsync();
        await using var crs = fixture.Database.CreateContext();
        await using var adv = fixture.Database.CreateAdvContext();
        var guard = new AdvCourseDeletionGuard(adv, crs);
        var jobs = new CrsCourseDeletionJobs(crs, guard);
        var job = await jobs.EnqueueAsync(required, 42);
        // Simulates a rule that was added after enqueue by a writer outside the future U-8 protocol.
        await AddRuleAsync(adv, dependent, required);

        var processor = new CrsCourseDeletionProcessor(crs, new CrsService(crs, deletionGuard: guard),
            new(true, TimeSpan.FromMilliseconds(50), 3), NullLogger<CrsCourseDeletionProcessor>.Instance);
        Assert.True(await processor.ProcessNextAsync());
        var failed = Assert.IsType<CrsCourseDeletionJob>(await jobs.FindAsync(job.Id));
        Assert.Equal("Failed", failed.State);
        Assert.Equal(1, failed.Attempts);
        Assert.Equal(ICourseDeletionGuard.PrerequisiteConflict, failed.ErrorCode);
        Assert.True(await crs.Courses.AnyAsync(course => course.Id == required));
        Assert.DoesNotContain("course.deleted", await CrsBackgroundDeletionPostgresTests.EventsAsync(crs, required));
        Assert.False(await processor.ProcessNextAsync());
    }

    [Fact]
    public async Task Deletion_waits_for_rule_writer_before_checking_prerequisites()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        var ct = timeout.Token;
        var (required, dependent) = await CreateCoursesAsync();
        await using var writer = fixture.Database.CreateAdvContext();
        await using var writerLookup = fixture.Database.CreateContext();
        await using var writerTx = await writer.Database.BeginTransactionAsync(ct);
        await AdvCourseLifecycleLock.AcquireForWriteAsync(writer, writerLookup, [dependent, required], ct);
        await AddRuleAsync(writer, dependent, required);

        await using var crs = fixture.Database.CreateContext();
        await using var adv = fixture.Database.CreateAdvContext();
        await using var observer = fixture.Database.CreateContext();
        var service = new CrsService(crs, deletionGuard: new AdvCourseDeletionGuard(adv, crs));
        var deletion = service.DeleteCourseAsync(required, ct);
        while (!await observer.Database.SqlQuery<int>($"""
            SELECT 1 AS "Value" FROM pg_locks
            WHERE locktype = 'advisory' AND NOT granted AND objsubid = 2
                AND classid::bigint = {(long)AdvCourseCapacityLock.Namespace} AND objid::bigint = {(long)required}
            """).AnyAsync(ct))
            await Task.Delay(TimeSpan.FromMilliseconds(25), ct);

        Assert.False(deletion.IsCompleted);
        await writerTx.CommitAsync(ct);
        var conflict = await Assert.ThrowsAsync<CrsConflictException>(() => deletion);
        Assert.Equal(ICourseDeletionGuard.PrerequisiteConflict, conflict.Code);
        Assert.True(await observer.Courses.AnyAsync(course => course.Id == required, ct));
    }

    [Fact]
    public async Task Failed_guarded_operation_rolls_back_course_and_event_and_releases_the_fence()
    {
        var (required, _) = await CreateCoursesAsync();
        await using var crs = fixture.Database.CreateContext();
        await using var adv = fixture.Database.CreateAdvContext();
        var guard = new AdvCourseDeletionGuard(adv, crs);
        var failure = new InvalidOperationException("Test failure after delete.");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => guard.RunAsync<bool>(required, async () =>
        {
            await crs.Courses.Where(course => course.Id == required).ExecuteDeleteAsync();
            throw failure;
        }, default));
        Assert.Same(failure, error);

        await using var observer = fixture.Database.CreateContext();
        Assert.True(await observer.Courses.AnyAsync(course => course.Id == required));
        Assert.DoesNotContain("course.deleted", await CrsBackgroundDeletionPostgresTests.EventsAsync(observer, required));

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await new CrsService(crs, deletionGuard: guard).DeleteCourseAsync(required, timeout.Token);
        Assert.False(await observer.Courses.AnyAsync(course => course.Id == required));
        Assert.Single(await CrsBackgroundDeletionPostgresTests.EventsAsync(observer, required),
            kind => kind == "course.deleted");
    }

    private async Task<(int Required, int Dependent)> CreateCoursesAsync()
    {
        await using var crs = fixture.Database.CreateContext();
        var service = new CrsService(crs);
        var category = await service.SaveCategoryAsync(new() { Name = "U-8 " + Guid.NewGuid().ToString("N") });
        async Task<int> CreateAsync(string name) =>
            (await service.SaveCourseAsync(new()
            {
                CategoryId = category.Id, FullName = name, ShortName = Guid.NewGuid().ToString("N")
            })).Id;
        return (await CreateAsync("Required"), await CreateAsync("Dependent"));
    }

    private static Task AddRuleAsync(AdvDbContext adv, int dependent, int required)
    {
        adv.PrerequisiteRules.Add(new()
        {
            CourseId = dependent, RequiredCourseId = required, Kind = PrerequisiteKind.Hard, Version = 1
        });
        return adv.SaveChangesAsync();
    }
}
