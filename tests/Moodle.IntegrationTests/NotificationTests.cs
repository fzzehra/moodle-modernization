using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Moodle.Api.Notifications;
using Moodle.Application.Abstractions;
using Moodle.Application.Courses;
using Moodle.Application.Events;
using Moodle.Application.Notifications;
using Moodle.Domain.Notifications;
using Moodle.Infrastructure.Notifications;
using Testcontainers.PostgreSql;

namespace Moodle.IntegrationTests;

public sealed class NotificationFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();
    private readonly WebApplicationFactory<Program> _root = new();

    public string ConnectionString => _container.GetConnectionString();

    public NtfDbContext CreateContext() => new(new DbContextOptionsBuilder<NtfDbContext>().UseNpgsql(ConnectionString).Options);

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await EventsTestDatabase.MigrateAsync(ConnectionString);
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public HttpClient CreateClient(int? userId) =>
        _root.WithWebHostBuilder(builder => builder.UseEnvironment("Production").ConfigureTestServices(services =>
        {
            services.UseEventsDatabase(ConnectionString);
            services.RemoveAll<NtfDbContext>();
            services.RemoveAll<DbContextOptions<NtfDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<NtfDbContext>>();
            services.AddDbContext<NtfDbContext>(options => options.UseNpgsql(ConnectionString));
            services.RemoveAll<ICurrentUser>();
            services.AddSingleton<ICurrentUser>(new TestUser(userId));
        })).CreateClient();

    public Task DisposeAsync() => Task.WhenAll(_root.DisposeAsync().AsTask(), _container.DisposeAsync().AsTask());

    private sealed class TestUser(int? userId) : ICurrentUser
    {
        public bool IsAuthenticated => userId is not null;
        public int? UserId => userId;
        public string? Username => userId is null ? null : "ntf-test";
    }
}

/// <summary>YZ destekli (Claude Code): NTF modülü gerçek PostgreSQL 17'de (docs/NTF-Ortak-Olay-Sozlesmesi.md §6, §8).</summary>
public sealed class NotificationTests(NotificationFixture fixture) : IClassFixture<NotificationFixture>, IAsyncLifetime
{
    private const int Ada = 3, Bob = 4;
    private readonly Clock _clock = new();
    private readonly Signal _signal = new();

    public async Task InitializeAsync()
    {
        await using var db = fixture.CreateContext();
        await db.Notifications.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Migration_matches_the_model()
    {
        await using var db = fixture.CreateContext();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Redelivered_event_creates_one_notification_per_recipient_and_signals_once()
    {
        var envelope = new DomainEventEnvelope(900, _clock.Now, new AssignmentCreated(7, 20, 40));
        await HandleAsync(envelope);
        await HandleAsync(envelope);

        await using var db = fixture.CreateContext();
        var stored = await db.Notifications.OrderBy(n => n.RecipientUserId).ToListAsync();
        Assert.Equal([Ada, Bob], stored.Select(n => n.RecipientUserId));
        Assert.All(stored, n =>
        {
            Assert.Equal((40, NotificationTypes.AssignmentCreated, "New assignment: Essay", "/assignments/20", 7, 900L),
                (n.SenderUserId, n.Type, n.Title, n.Url, n.CourseId, n.SourceEventId));
            Assert.Equal(_clock.Now, n.CreatedAt);
            Assert.Null(n.ReadAt);
        });
        Assert.Equal([Ada, Bob], Assert.Single(_signal.Sent).Order());
    }

    [Fact]
    public async Task A_missing_sender_is_stored_as_null()
    {
        await HandleAsync(new DomainEventEnvelope(901, _clock.Now, new AssignmentSubmitted(7, 20, 9, Ada, Ada)));
        await using var db = fixture.CreateContext();
        Assert.Null((await db.Notifications.SingleAsync(n => n.Type == NotificationTypes.SubmissionReceipt)).SenderUserId);
    }

    [Fact]
    public async Task A_failed_signal_does_not_fail_the_event()
    {
        _signal.Fail = true;
        await HandleAsync(new DomainEventEnvelope(902, _clock.Now, new AssignmentCreated(7, 20, 40)));
        await using var db = fixture.CreateContext();
        Assert.Equal(2, await db.Notifications.CountAsync());
    }

    [Fact]
    public async Task List_is_newest_first_paged_and_limited_to_the_session_user()
    {
        var ids = await AddAsync(Ada, 3);
        await AddAsync(Bob, 1);
        using var client = fixture.CreateClient(Ada);

        var first = await client.GetFromJsonAsync<NotificationPage>("/api/v1/notifications?limit=2");
        Assert.Equal([ids[2], ids[1]], first!.Items.Select(n => n.Id));
        var second = await client.GetFromJsonAsync<NotificationPage>($"/api/v1/notifications?limit=2&cursor={first.NextCursor}");
        Assert.Equal([ids[0]], second!.Items.Select(n => n.Id));
        Assert.Null(second.NextCursor);
        Assert.Equal(3, await UnreadAsync(client));   // Listelemek okundu yapmaz.
    }

    [Theory]
    [InlineData("limit=0", "invalid_limit")]
    [InlineData("limit=101", "invalid_limit")]
    [InlineData("cursor=0", "invalid_cursor")]
    public async Task Invalid_paging_is_rejected(string query, string code)
    {
        using var client = fixture.CreateClient(Ada);
        await CrsApiTestSupport.AssertErrorAsync(await client.GetAsync("/api/v1/notifications?" + query), HttpStatusCode.UnprocessableEntity, code);
    }

    [Fact]
    public async Task Reading_one_keeps_the_others_unread_and_the_first_read_time()
    {
        var ids = await AddAsync(Ada, 2);
        using var client = fixture.CreateClient(Ada);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/api/v1/notifications/{ids[0]}/read", null)).StatusCode);
        var readAt = await ReadAtAsync(ids[0]);
        Assert.NotNull(readAt);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/api/v1/notifications/{ids[0]}/read", null)).StatusCode);
        Assert.Equal(readAt, await ReadAtAsync(ids[0]));
        Assert.Equal(1, await UnreadAsync(client));
    }

    [Fact]
    public async Task Another_users_notification_looks_missing_and_stays_unread()
    {
        var id = (await AddAsync(Bob, 1))[0];
        using var client = fixture.CreateClient(Ada);
        await CrsApiTestSupport.AssertErrorAsync(await client.PostAsync($"/api/v1/notifications/{id}/read", null), HttpStatusCode.NotFound, "not_found");
        Assert.Null(await ReadAtAsync(id));
    }

    [Fact]
    public async Task Read_all_affects_only_the_session_user()
    {
        await AddAsync(Ada, 3);
        await AddAsync(Bob, 1);
        using var ada = fixture.CreateClient(Ada);
        using var bob = fixture.CreateClient(Bob);
        Assert.Equal(HttpStatusCode.NoContent, (await ada.PostAsync("/api/v1/notifications/read-all", null)).StatusCode);
        Assert.Equal(0, await UnreadAsync(ada));
        Assert.Equal(1, await UnreadAsync(bob));
    }

    [Fact]
    public async Task Anonymous_requests_and_hub_connections_are_rejected()
    {
        using var client = fixture.CreateClient(null);
        foreach (var (method, path) in new[] { ("GET", ""), ("GET", "/unread-count"), ("POST", "/1/read"), ("POST", "/read-all") })
            await CrsApiTestSupport.AssertErrorAsync(await CrsApiTestSupport.SendAsync(client, method, "/notifications" + path, null),
                HttpStatusCode.Unauthorized, "not_authenticated");
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsync(NotificationHub.Path + "/negotiate?negotiateVersion=1", null)).StatusCode);
    }

    [Fact]
    public async Task Cleanup_removes_read_after_7_days_and_everything_after_30()
    {
        var ids = await AddAsync(Ada, 4);
        await using var db = fixture.CreateContext();
        await SetAsync(ids[0], created: -6, read: -6);
        await SetAsync(ids[1], created: -8, read: -7.1);
        await SetAsync(ids[2], created: -29, read: null);
        await SetAsync(ids[3], created: -30.1, read: null);

        Assert.Equal(2, await NotificationCleanupWorker.CleanupAsync(db, _clock.Now));
        Assert.Equal([ids[0], ids[2]], await db.Notifications.OrderBy(n => n.Id).Select(n => n.Id).ToListAsync());

        Task SetAsync(long id, double created, double? read) => db.Notifications.Where(n => n.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(n => n.CreatedAt, _clock.Now.AddDays(created))
            .SetProperty(n => n.ReadAt, read == null ? null : (DateTimeOffset?)_clock.Now.AddDays(read.Value)));
    }

    [Fact]
    public async Task Deleted_course_takes_its_notifications_with_it()
    {
        await AddAsync(Ada, 1, courseId: 7);
        var kept = await AddAsync(Ada, 1, courseId: 8);
        await using var db = fixture.CreateContext();
        var extension = new NtfCourseDeletedExtension(db);
        await extension.HandleAsync(Change("course.updated"));
        Assert.Equal(2, await db.Notifications.CountAsync());
        await extension.HandleAsync(Change("course.deleted"));
        Assert.Equal(kept, await db.Notifications.Select(n => n.Id).ToListAsync());
    }

    private static CrsChangeEvent Change(string kind) => new(1, kind, 7, null, null, DateTimeOffset.UnixEpoch, 1, []);

    private async Task HandleAsync(DomainEventEnvelope envelope)
    {
        await using var db = fixture.CreateContext();
        var world = new World();
        var composer = new NotificationComposer(world, world, world, world, world, world, NullLogger<NotificationComposer>.Instance);
        await new NotificationEventHandler(db, composer, _signal, _clock, NullLogger<NotificationEventHandler>.Instance).HandleAsync(envelope);
    }

    private async Task<long[]> AddAsync(int userId, int count, int courseId = 7)
    {
        await using var db = fixture.CreateContext();
        var rows = Enumerable.Range(1, count).Select(i => new Notification
        {
            RecipientUserId = userId, Type = NotificationTypes.AssignmentCreated, Title = $"n{i}", Url = "/", CourseId = courseId,
            SourceEventId = courseId * 1000 + i, CreatedAt = _clock.Now,
        }).ToArray();
        foreach (var row in rows)
        {
            db.Add(row);
            await db.SaveChangesAsync();
        }
        return rows.Select(n => n.Id).ToArray();
    }

    private async Task<DateTimeOffset?> ReadAtAsync(long id)
    {
        await using var db = fixture.CreateContext();
        return (await db.Notifications.SingleAsync(n => n.Id == id)).ReadAt;
    }

    private static async Task<int> UnreadAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<NotificationEndpoints.UnreadCount>("/api/v1/notifications/unread-count"))!.Count;

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; } = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Signal : INotificationSignal
    {
        public List<IReadOnlyCollection<int>> Sent { get; } = [];
        public bool Fail { get; set; }
        public Task ChangedAsync(IReadOnlyCollection<int> userIds, CancellationToken ct = default)
        {
            if (Fail) throw new InvalidOperationException("hub down");
            Sent.Add(userIds);
            return Task.CompletedTask;
        }
    }

    private sealed class World : ICourseDirectory, IAssignmentQuery, IAssignmentLearnerQuery, ICourseTeacherQuery, IAdvisorAssignmentQuery, IUserNameQuery
    {
        Task<CourseInfo?> ICourseDirectory.FindAsync(int courseId, CancellationToken ct) =>
            Task.FromResult<CourseInfo?>(new(courseId, 1, "Algorithms", "ALG", true, null, null));
        Task<AssignmentInfo?> IAssignmentQuery.FindAsync(int assignmentId, CancellationToken ct) =>
            Task.FromResult<AssignmentInfo?>(new(assignmentId, 7, "Essay", null, null, null, false));
        public Task<bool> HasSubmittedAsync(int assignmentId, int learnerId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<AssignmentInfo>> ListAsync(int afterId, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<int>> ListRequiredLearnerIdsAsync(int courseId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<int>>([Ada, Bob]);
        public Task<IReadOnlyList<int>> ListActiveTeacherIdsAsync(int courseId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<int>>([40]);
        public Task<int?> FindActiveAdvisorIdAsync(int studentId, CancellationToken ct = default) => Task.FromResult<int?>(50);
        public Task<IReadOnlyList<int>> GetAdviseeIdsAsync(int advisorId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(IReadOnlyCollection<int> userIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<int, string>>(new Dictionary<int, string> { [Ada] = "Ada Yilmaz" });
    }
}
