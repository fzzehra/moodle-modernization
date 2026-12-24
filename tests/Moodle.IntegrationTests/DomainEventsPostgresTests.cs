using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moodle.Application.Errors;
using Moodle.Application.Events;
using Moodle.Infrastructure;
using Moodle.Infrastructure.Events;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Moodle.IntegrationTests;

public sealed class DomainEventsFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await EventsTestDatabase.MigrateAsync(ConnectionString);
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

/// <summary>YZ destekli (Claude Code): ortak olay altyapısı gerçek PostgreSQL 17'de (sözleşme §2, §3).</summary>
public sealed class DomainEventsPostgresTests(DomainEventsFixture fixture) : IClassFixture<DomainEventsFixture>, IAsyncLifetime
{
    private static readonly AssignmentGraded Sample = new(10, 20, 30, GradeChange.FirstGrade, 40);
    private readonly Clock _clock = new();

    public async Task InitializeAsync()
    {
        await using var db = Context();
        await db.Database.ExecuteSqlAsync($"TRUNCATE domain_events CASCADE");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Migration_matches_the_model()
    {
        await using var db = Context();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Event_is_visible_only_after_the_caller_commits()
    {
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await PublishAsync(Sample, transaction);

        var handler = new Recorder("a");
        Assert.Equal(0, await DispatchAsync(handler));
        await transaction.CommitAsync();
        Assert.Equal(1, await DispatchAsync(handler));

        var envelope = Assert.Single(handler.Received);
        Assert.Equal(Sample, envelope.Event);
        Assert.Equal(_clock.Now, envelope.OccurredAt);
    }

    [Fact]
    public async Task Rollback_removes_the_event_and_leaves_the_caller_connection_usable()
    {
        await using var connection = await OpenAsync();
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await PublishAsync(Sample, transaction);
            await transaction.RollbackAsync();
        }

        await using var command = new NpgsqlCommand("SELECT count(*) FROM domain_events", connection);
        Assert.Equal(0L, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task A_different_database_is_rejected_without_writing_or_leaking_the_connection_string()
    {
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var other = EventsTestDatabase.CreateContext("Host=secret-host.invalid;Database=other;Username=u;Password=p");

        var error = await Assert.ThrowsAsync<AppException>(
            () => new DomainEventPublisher(other, _clock).PublishAsync(Sample, transaction));

        Assert.Equal("event_transaction_unavailable", error.Code);
        Assert.Equal(503, error.StatusCode);
        Assert.DoesNotContain("secret-host", error.Message);
        await transaction.CommitAsync();
        Assert.Equal(0, await CountAsync());
    }

    [Fact]
    public async Task Each_handler_receives_an_event_once()
    {
        await PublishCommittedAsync(Sample);
        var (a, b) = (new Recorder("a"), new Recorder("b"));

        Assert.Equal(2, await DispatchAsync(a, b));
        Assert.Equal(0, await DispatchAsync(a, b));
        Assert.Single(a.Received);
        Assert.Single(b.Received);
    }

    [Fact]
    public async Task A_failing_event_does_not_hold_back_later_events_or_other_handlers_and_is_retried_after_the_delay()
    {
        await PublishCommittedAsync(Sample);
        await PublishCommittedAsync(new AssignmentCreated(1, 2, 3));
        var failing = new Recorder("a") { Fail = e => e is AssignmentGraded };
        var healthy = new Recorder("b");

        await DispatchAsync(failing, healthy);
        Assert.IsType<AssignmentCreated>(Assert.Single(failing.Received).Event);
        Assert.Equal(2, healthy.Received.Count);

        failing.Fail = _ => false;
        Assert.Equal(0, await DispatchAsync(failing, healthy));
        _clock.Now += TimeSpan.FromSeconds(5);
        Assert.Equal(1, await DispatchAsync(failing, healthy));
        Assert.Equal(2, failing.Received.Count);
        Assert.Equal(2, healthy.Received.Count);
    }

    [Fact]
    public async Task A_permanently_failing_event_is_given_up_after_the_last_attempt()
    {
        await PublishCommittedAsync(Sample);
        var failing = new Recorder("a") { Fail = _ => true };

        var attempts = 0;
        for (var i = 0; i < DomainEventDispatcher.MaxAttempts + 3; i++)
        {
            attempts += await DispatchAsync(failing);
            _clock.Now += TimeSpan.FromHours(1);
        }

        Assert.Equal(DomainEventDispatcher.MaxAttempts, attempts);
    }

    [Fact]
    public async Task An_unreadable_event_is_treated_as_a_failure_and_does_not_stop_others()
    {
        await using (var db = Context())
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO domain_events ("Kind", "Version", "ActorUserId", "OccurredAt", "Payload")
                VALUES ('x.unknown', 1, 1, now(), '[]')
                """);
        await PublishCommittedAsync(Sample);
        var handler = new Recorder("a");

        Assert.Equal(2, await DispatchAsync(handler));
        Assert.Equal(Sample, Assert.Single(handler.Received).Event);
    }

    [Fact]
    public async Task Concurrent_dispatchers_deliver_each_event_once()
    {
        for (var i = 1; i <= 20; i++) await PublishCommittedAsync(new AssignmentCreated(1, i, 3));
        var handler = new Recorder("a") { Delay = TimeSpan.FromMilliseconds(10) };

        var counts = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => DispatchAsync(handler)));

        Assert.Equal(20, counts.Sum());
        Assert.Equal(20, handler.Received.Select(e => e.Id).Distinct().Count());
        Assert.Equal(20, handler.Received.Count);
    }

    [Fact]
    public async Task Cancellation_does_not_consume_an_attempt()
    {
        await PublishCommittedAsync(Sample);
        using var stop = new CancellationTokenSource();
        var handler = new Recorder("a") { Fail = _ => { stop.Cancel(); throw new OperationCanceledException(stop.Token); } };

        await using (var db = Context())
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Dispatcher(db, handler).DispatchAsync(ct: stop.Token));

        handler.Fail = _ => false;
        Assert.Equal(1, await DispatchAsync(handler));
        Assert.Single(handler.Received);
    }

    [Fact]
    public async Task Cleanup_removes_only_old_events_that_every_handler_finished()
    {
        var (a, b) = (new Recorder("a"), new Recorder("b") { Fail = _ => true });
        await PublishCommittedAsync(Sample);
        await DispatchAsync(a);
        _clock.Now += DomainEventDispatcher.Retention + TimeSpan.FromMinutes(1);
        await PublishCommittedAsync(new AssignmentCreated(1, 2, 3));
        await DispatchAsync(a);

        await using var db = Context();
        Assert.Equal(0, await Dispatcher(db, a, b).CleanupAsync());   // b eski olayı henüz almadı
        Assert.Equal(1, await Dispatcher(db, a).CleanupAsync());
        Assert.Equal(1, await CountAsync());                          // yeni olay durur
    }

    [Fact]
    public async Task Registered_worker_delivers_published_events()
    {
        var handler = new Recorder("worker");
        var services = new ServiceCollection().AddLogging().AddInfrastructure().UseEventsDatabase(fixture.ConnectionString);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Events:Dispatch:IntervalMilliseconds"] = "20" }).Build());
        services.AddSingleton<IDomainEventHandler>(handler);
        // Yalnız olay görevi başlatılır; diğer modüllerin arka plan görevleri bu veritabanını kullanmaz.
        Assert.Single(services, d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(DomainEventDispatchWorker));
        await using var provider = services.BuildServiceProvider();
        using var worker = ActivatorUtilities.CreateInstance<DomainEventDispatchWorker>(provider);

        await worker.StartAsync(CancellationToken.None);
        await using (var scope = provider.CreateAsyncScope())
        await using (var connection = await OpenAsync())
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await scope.ServiceProvider.GetRequiredService<IDomainEventPublisher>().PublishAsync(Sample, transaction);
            await transaction.CommitAsync();
        }

        var envelope = await handler.First.Task.WaitAsync(TimeSpan.FromSeconds(15));
        await worker.StopAsync(CancellationToken.None);
        Assert.Equal(Sample, envelope.Event);
    }

    private EventsDbContext Context() => EventsTestDatabase.CreateContext(fixture.ConnectionString);

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    private async Task PublishAsync(DomainEvent domainEvent, NpgsqlTransaction transaction)
    {
        await using var db = Context();
        await new DomainEventPublisher(db, _clock).PublishAsync(domainEvent, transaction);
    }

    private async Task PublishCommittedAsync(DomainEvent domainEvent)
    {
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await PublishAsync(domainEvent, transaction);
        await transaction.CommitAsync();
    }

    private DomainEventDispatcher Dispatcher(EventsDbContext db, params IDomainEventHandler[] handlers) =>
        new(db, handlers, _clock, NullLogger<DomainEventDispatcher>.Instance);

    private async Task<int> DispatchAsync(params IDomainEventHandler[] handlers)
    {
        await using var db = Context();
        return await Dispatcher(db, handlers).DispatchAsync();
    }

    private async Task<long> CountAsync()
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM domain_events", connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Recorder(string id) : IDomainEventHandler
    {
        private readonly List<DomainEventEnvelope> _received = [];

        public string Id => id;
        public Func<DomainEvent, bool> Fail { get; set; } = _ => false;
        public TimeSpan Delay { get; init; }
        public TaskCompletionSource<DomainEventEnvelope> First { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IReadOnlyList<DomainEventEnvelope> Received { get { lock (_received) return [.. _received]; } }

        public async Task HandleAsync(DomainEventEnvelope envelope, CancellationToken ct = default)
        {
            if (Fail(envelope.Event)) throw new InvalidOperationException("test");
            if (Delay > TimeSpan.Zero) await Task.Delay(Delay, ct);
            lock (_received) _received.Add(envelope);
            First.TrySetResult(envelope);
        }
    }
}
