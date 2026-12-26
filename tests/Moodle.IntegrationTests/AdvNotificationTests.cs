using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Events;
using Moodle.Domain.Advising;
using Moodle.Domain.Courses;
using Moodle.Domain.Notifications;
using Moodle.Infrastructure.Events;
using Moodle.Infrastructure.Notifications;

namespace Moodle.IntegrationTests;

public sealed class AdvNotificationTests(CrsApiFixture fixture) : IClassFixture<CrsApiFixture>
{
    private const int Advisor = 501;

    private sealed class Names : IUserNameQuery
    {
        public Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(
            IReadOnlyCollection<int> userIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<int, string>>(userIds.ToDictionary(id => id, id => $"Student {id}"));
    }

    private WebApplicationFactory<Program> AsUser(int user, bool rollback = false) =>
        fixture.CreateFactory(userId: user, permission: (_, _) => false)
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IUserNameQuery>(new Names());
                if (rollback)
                    services.AddScoped<IDomainEventPublisher>(_ => new AdvTestEvents(fixture.Database, failAfterWrite: true));
            }));

    private async Task<int> CreateCourseAsync(bool requiresApproval)
    {
        await using var db = fixture.Database.CreateContext();
        var category = new CourseCategory { Name = Guid.NewGuid().ToString() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var course = new Course { CategoryId = category.Id, FullName = "ADV notifications",
            ShortName = Guid.NewGuid().ToString("N")[..12], Visible = true };
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        await using var adv = fixture.Database.CreateAdvContext();
        adv.CourseCapacities.Add(new() { CourseId = course.Id, RequiresAdvisorApproval = requiresApproval, Version = 1 });
        adv.AdvisorAssignments.Add(new() { AdvisorUserId = Advisor, StudentUserId = Student(course.Id),
            Active = true, AssignedAt = DateTimeOffset.UtcNow });
        await adv.SaveChangesAsync();
        return course.Id;
    }

    private static int Student(int course) => 1000 + course;

    private async Task<EnrolmentRequestInfo> SubmitAsync(int course, bool rollback = false)
    {
        await using var host = AsUser(Student(course), rollback);
        await using var scope = host.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<IEnrolmentRequestService>().SubmitAsync(course)).Request;
    }

    private async Task DecideAsync(EnrolmentRequestInfo request, AdvisorDecision decision, bool rollback = false)
    {
        await using var host = AsUser(Advisor, rollback);
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAdvisorDecisionService>()
            .DecideAsync(request.Id, new(decision, "Advisor decision", request.Version));
    }

    // CrsApiFixture disables background delivery. Dispatch committed events in a fresh scope.
    private async Task<Notification[]> DispatchAsync(int course)
    {
        await using var host = AsUser(Advisor);
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var events = services.GetRequiredService<EventsDbContext>();
        await using var ntf = new NtfDbContext(new DbContextOptionsBuilder<NtfDbContext>()
            .UseNpgsql(events.Database.GetConnectionString()).Options);
        await ntf.Database.MigrateAsync();
        var handler = ActivatorUtilities.CreateInstance<NotificationEventHandler>(services, ntf);
        var dispatcher = new DomainEventDispatcher(events, [handler], services.GetRequiredService<TimeProvider>(),
            services.GetRequiredService<ILogger<DomainEventDispatcher>>());
        await dispatcher.DispatchAsync();
        return await ntf.Notifications.Where(n => n.CourseId == course).OrderBy(n => n.SourceEventId).ToArrayAsync();
    }

    [Theory]
    [InlineData(AdvisorDecision.Approve, NotificationTypes.EnrolmentApproved)]
    [InlineData(AdvisorDecision.Reject, NotificationTypes.EnrolmentRejected)]
    public async Task Request_and_decision_notify_only_the_assigned_advisor_then_student(
        AdvisorDecision decision, string type)
    {
        var course = await CreateCourseAsync(true);
        var request = await SubmitAsync(course);
        var created = Assert.Single(await DispatchAsync(course));
        Assert.Equal((Advisor, NotificationTypes.EnrolmentRequested, "/advising/requests"),
            (created.RecipientUserId, created.Type, created.Url));

        await DecideAsync(request, decision);
        var notifications = await DispatchAsync(course);
        Assert.Collection(notifications,
            first => Assert.Equal(created.Id, first.Id),
            second => Assert.Equal((Student(course), type, $"/my-enrollment-requests/{request.Id}"),
                (second.RecipientUserId, second.Type, second.Url)));
    }

    [Fact]
    public async Task Automatic_approval_does_not_notify_either_party()
    {
        var course = await CreateCourseAsync(false);
        Assert.Equal(EnrolmentRequestStatus.AutoApproved, (await SubmitAsync(course)).Status);
        Assert.Empty(await DispatchAsync(course));
    }

    [Fact]
    public async Task Rolled_back_submission_does_not_notify_the_advisor()
    {
        var course = await CreateCourseAsync(true);
        await Assert.ThrowsAsync<AdvTestEvents.WriteFailure>(() => SubmitAsync(course, rollback: true));
        Assert.Empty(await DispatchAsync(course));
    }

    [Fact]
    public async Task Rolled_back_decision_keeps_only_the_request_notification()
    {
        var course = await CreateCourseAsync(true);
        var request = await SubmitAsync(course);
        await Assert.ThrowsAsync<AdvTestEvents.WriteFailure>(() => DecideAsync(request, AdvisorDecision.Reject, rollback: true));
        var notification = Assert.Single(await DispatchAsync(course));
        Assert.Equal((Advisor, NotificationTypes.EnrolmentRequested), (notification.RecipientUserId, notification.Type));
    }
}
