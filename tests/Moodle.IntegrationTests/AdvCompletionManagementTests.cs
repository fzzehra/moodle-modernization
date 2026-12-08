using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.Auth;
using static Moodle.IntegrationTests.CrsApiTestSupport;

namespace Moodle.IntegrationTests;

public sealed class AdvCompletionManagementTests(CrsApiFixture fixture) : IClassFixture<CrsApiFixture>, IAsyncLifetime
{
    private const int Student = 71_021;
    private const int DeletedStudent = 71_022;
    private static readonly DateTimeOffset CompletedAt = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset OperationAt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private static string Route(int courseId) => $"/api/v1/courses/{courseId}/completions";
    private static string Target(int courseId, int studentId = Student) => $"{Route(courseId)}/{studentId}";
    private static object Body(DateTimeOffset value) => new { completedAt = value };

    public async Task InitializeAsync()
    {
        await using var crs = fixture.Database.CreateContext();
        await using var auth = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>()
            .UseNpgsql(crs.Database.GetConnectionString()).Options);
        await auth.Database.MigrateAsync();
        if (!await auth.Users.AnyAsync(u => u.Id == Student))
        {
            auth.Users.AddRange(
                new AppUser { Id = Student, UserName = "completion-target" },
                new AppUser { Id = DeletedStudent, UserName = "deleted-completion-target", Deleted = true });
            await auth.SaveChangesAsync();
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Factory(
        bool authenticated = true, Func<string, ContextRef, bool>? permission = null)
    {
        using var crs = fixture.Database.CreateContext();
        var connectionString = crs.Database.GetConnectionString();
        var root = fixture.CreateFactory(authenticated, permission);
        return root.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<AuthDbContext>();
            services.RemoveAll<DbContextOptions<AuthDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AuthDbContext>>();
            services.AddDbContext<AuthDbContext>(options => options.UseNpgsql(connectionString));
        }));
    }

    [Fact]
    public async Task Endpoints_require_the_completion_capability_in_the_course_context()
    {
        var courseId = await CreateCourseAsync();
        using var anonymous = Factory(authenticated: false);
        using var anonymousClient = anonymous.CreateClient();
        await AssertErrorAsync(await anonymousClient.GetAsync(Route(courseId)), HttpStatusCode.Unauthorized, "not_authenticated");

        var calls = new ConcurrentBag<(string Capability, ContextRef Context)>();
        using var denied = Factory(permission: (capability, context) => { calls.Add((capability, context)); return false; });
        using var client = denied.CreateClient();
        await AssertErrorAsync(await client.GetAsync(Route(courseId)), HttpStatusCode.Forbidden, "forbidden");
        await AssertErrorAsync(await client.PutAsJsonAsync(Target(courseId), Body(CompletedAt)), HttpStatusCode.Forbidden, "forbidden");
        await AssertErrorAsync(await client.DeleteAsync(Target(courseId)), HttpStatusCode.Forbidden, "forbidden");
        Assert.Equal(3, calls.Count);
        Assert.All(calls, call => Assert.Equal((CapabilityRules.AdvCompletionManage, ContextRef.ForCourse(courseId)), call));
    }

    [Fact]
    public async Task Import_is_visible_but_cannot_be_changed_deleted_or_converted()
    {
        var courseId = await CreateCourseAsync();
        await using (var adv = fixture.Database.CreateAdvContext())
        {
            adv.CompletedCourses.Add(new CompletedCourse
            {
                CourseId = courseId, StudentUserId = Student, CompletedAt = CompletedAt, Source = CompletionSource.MoodleImport
            });
            await adv.SaveChangesAsync();
        }

        using var factory = Factory();
        using var client = factory.CreateClient();
        var original = Assert.Single((await client.GetFromJsonAsync<CompletedCourseInfo[]>(Route(courseId)))!);
        Assert.Equal(CompletionSource.MoodleImport, original.Source);
        await AssertErrorAsync(await client.PutAsJsonAsync(Target(courseId), Body(CompletedAt.AddDays(1))),
            HttpStatusCode.Conflict, "adv_completion_imported");
        await AssertErrorAsync(await client.DeleteAsync(Target(courseId)), HttpStatusCode.Conflict, "adv_completion_imported");
        Assert.Equal(original, Assert.Single((await client.GetFromJsonAsync<CompletedCourseInfo[]>(Route(courseId)))!));
    }

    [Fact]
    public async Task Manual_management_validates_the_target_and_logs_committed_actions_without_requiring_enrolment()
    {
        var courseId = await CreateCourseAsync();
        using var root = Factory();
        var logger = new AuditLogger();
        using var factory = root.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddSingleton<ILogger<AdvCompletionManagementService>>(logger);
            services.AddSingleton<TimeProvider>(new FixedTime());
        }));
        using var client = factory.CreateClient();
        await AssertErrorAsync(await client.PutAsJsonAsync(Target(courseId, int.MaxValue), Body(CompletedAt)),
            HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await client.PutAsJsonAsync(Target(courseId, DeletedStudent), Body(CompletedAt)),
            HttpStatusCode.NotFound, "not_found");
        Assert.Empty(logger.Events);
        using var created = await client.PutAsJsonAsync(Target(courseId), Body(CompletedAt.ToOffset(TimeSpan.FromHours(3)).AddTicks(9)));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(new CompletedCourseInfo(Student, courseId, CompletedAt, CompletionSource.Manual),
            await created.Content.ReadFromJsonAsync<CompletedCourseInfo>());
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(Target(courseId), Body(CompletedAt.AddDays(1)))).StatusCode);
        Assert.Equal(CompletedAt.AddDays(1), Assert.Single((await client.GetFromJsonAsync<CompletedCourseInfo[]>(Route(courseId)))!).CompletedAt);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(Target(courseId))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(Target(courseId))).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<CompletedCourseInfo[]>(Route(courseId)))!);
        Assert.Equal(new[] { "created", "updated", "deleted" }, logger.Events.Select(entry => (string)entry["Operation"]!));
        Assert.All(logger.Events, entry =>
        {
            Assert.Equal(42, entry["ActorUserId"]);
            Assert.Equal(OperationAt, entry["OccurredAt"]);
            Assert.Equal(courseId, entry["CourseId"]);
            Assert.Equal(Student, entry["StudentUserId"]);
        });
    }

    [Fact]
    public async Task Concurrent_puts_wait_for_course_lock_and_both_succeed_without_a_duplicate()
    {
        var courseId = await CreateCourseAsync();
        await using var adv = fixture.Database.CreateAdvContext();
        await using var crs = fixture.Database.CreateContext();
        await using var transaction = await adv.Database.BeginTransactionAsync();
        await AdvCourseLifecycleLock.AcquireForWriteAsync(adv, crs, [courseId]);
        using var factory = Factory();
        await using var firstScope = factory.Services.CreateAsyncScope();
        await using var secondScope = factory.Services.CreateAsyncScope();
        var first = firstScope.ServiceProvider.GetRequiredService<ICompletionManagementService>();
        var second = secondScope.ServiceProvider.GetRequiredService<ICompletionManagementService>();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var firstWrite = first.PutAsync(courseId, Student, CompletedAt, deadline.Token);
        var secondWrite = second.PutAsync(courseId, Student, CompletedAt.AddDays(1), deadline.Token);
        var both = Task.WhenAll(firstWrite, secondWrite);
        await Task.Delay(500, deadline.Token);
        Assert.False(firstWrite.IsCompleted);
        Assert.False(secondWrite.IsCompleted);
        await transaction.CommitAsync();
        var snapshots = await both;
        Assert.Contains(Assert.Single(await first.ListAsync(courseId)), snapshots);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Write_waits_for_deletion_and_rechecks_after_commit_or_rollback(bool commit)
    {
        var courseId = await CreateCourseAsync();
        await using var adv = fixture.Database.CreateAdvContext();
        await using var crs = fixture.Database.CreateContext();
        await using var advTransaction = await adv.Database.BeginTransactionAsync();
        await using var crsTransaction = await crs.Database.BeginTransactionAsync();
        await AdvCourseLifecycleLock.AcquireForDeletionAsync(adv, crs, courseId);
        await crs.Courses.Where(course => course.Id == courseId).ExecuteDeleteAsync();

        using var factory = Factory();
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICompletionManagementService>();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var write = service.PutAsync(courseId, Student, CompletedAt, deadline.Token);
        await Task.Delay(500, deadline.Token);
        Assert.False(write.IsCompleted);

        if (commit)
            await crsTransaction.CommitAsync();
        else
            await crsTransaction.RollbackAsync();
        await advTransaction.RollbackAsync();

        if (commit)
            Assert.Equal("not_found", (await Assert.ThrowsAsync<AppException>(() => write)).Code);
        else
            Assert.Equal(CompletedAt, (await write).CompletedAt);

        await using var check = fixture.Database.CreateAdvContext();
        Assert.Equal(!commit, await check.CompletedCourses.AnyAsync(row => row.CourseId == courseId));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Pending_or_running_deletion_hides_the_course_and_blocks_writes(int state)
    {
        var courseId = await CreateCourseAsync();
        await using (var crs = fixture.Database.CreateContext())
            await crs.Database.ExecuteSqlAsync($"""
                INSERT INTO crs_course_deletion_jobs ("Id", "CourseId", "State") VALUES ({Guid.NewGuid()}, {courseId}, {state})
                """);

        using var factory = Factory();
        using var client = factory.CreateClient();
        await AssertErrorAsync(await client.GetAsync(Route(courseId)), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await client.PutAsJsonAsync(Target(courseId), Body(CompletedAt)), HttpStatusCode.NotFound, "not_found");
        await AssertErrorAsync(await client.DeleteAsync(Target(courseId)), HttpStatusCode.NotFound, "not_found");
        await using var adv = fixture.Database.CreateAdvContext();
        Assert.False(await adv.CompletedCourses.AnyAsync(row => row.CourseId == courseId));
    }

    private async Task<int> CreateCourseAsync()
    {
        await using var crs = fixture.Database.CreateContext();
        var category = new CourseCategory { Name = "Completion " + Guid.NewGuid() };
        crs.Categories.Add(category);
        await crs.SaveChangesAsync();
        var course = new Course
        {
            CategoryId = category.Id, FullName = "Completion management", ShortName = Guid.NewGuid().ToString("N")
        };
        crs.Courses.Add(course);
        await crs.SaveChangesAsync();
        return course.Id;
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => OperationAt;
    }

    private sealed class AuditLogger : ILogger<AdvCompletionManagementService>
    {
        public List<Dictionary<string, object?>> Events { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (state is IEnumerable<KeyValuePair<string, object?>> fields)
                Events.Add(fields.ToDictionary());
        }
    }
}
