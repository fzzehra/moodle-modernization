using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moodle.Application.Events;
using Moodle.Infrastructure.Events;

namespace Moodle.UnitTests;

/// <summary>YZ destekli (Claude Code): ortak olay sözleşmesi (docs/NTF-Ortak-Olay-Sozlesmesi.md §2, §3).</summary>
public class DomainEventTests
{
    public static TheoryData<DomainEvent, string> Samples() => new()
    {
        { new AssignmentCreated(1, 2, 3), "asg.assignment.created" },
        { new AssignmentSubmitted(1, 2, 3, 4, 4), "asg.assignment.submitted" },
        { new AssignmentGraded(1, 2, 3, GradeChange.FirstGrade, 4), "grd.assignment.graded" },
        { new AssignmentGraded(1, 2, 3, GradeChange.FeedbackOnly, 4), "grd.assignment.graded" },
        { new EnrolmentRequestCreated(1, 2, 3, 3), "adv.enrolment_request.created" },
        { new EnrolmentRequestDecided(1, 2, 3, false, 4), "adv.enrolment_request.decided" },
    };

    [Theory]
    [MemberData(nameof(Samples))]
    public void Event_keeps_its_persisted_kind_and_survives_a_round_trip(DomainEvent domainEvent, string kind)
    {
        Assert.Equal(kind, domainEvent.Kind);
        Assert.Equal(domainEvent,
            DomainEventTypes.Deserialize(domainEvent.Kind, domainEvent.Version, DomainEventTypes.Serialize(domainEvent)));
    }

    [Fact]
    public void Every_event_type_is_registered()
    {
        var declared = typeof(DomainEvent).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(DomainEvent)) && !t.IsAbstract);
        Assert.Equal(declared.OrderBy(t => t.Name), DomainEventTypes.All.OrderBy(t => t.Name));
    }

    [Fact]
    public void Events_carry_only_identifiers_and_flags()
    {
        // §2 kural 3: puan (decimal), gerekçe veya ad (string) olay gövdesine giremez.
        var fields = DomainEventTypes.All.SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Where(p => p.Name is not (nameof(DomainEvent.Kind) or nameof(DomainEvent.Version)));
        Assert.All(fields, p => Assert.True(p.PropertyType == typeof(int) || p.PropertyType == typeof(bool) || p.PropertyType.IsEnum, $"{p.DeclaringType!.Name}.{p.Name}"));
    }

    [Fact]
    public void Unknown_kind_or_version_is_rejected()
    {
        Assert.Throws<InvalidOperationException>(() => DomainEventTypes.Deserialize("x.unknown", 1, "{}"));
        Assert.Throws<InvalidOperationException>(() => DomainEventTypes.Deserialize("grd.assignment.graded", 2, "{}"));
        Assert.Throws<InvalidOperationException>(() => DomainEventTypes.Serialize(new Unregistered(1)));
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    [InlineData(7, 320)]
    [InlineData(8, 600)]
    [InlineData(10, 600)]
    public void Retry_delay_grows_and_is_capped(int attempts, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), DomainEventDispatcher.RetryDelay(attempts));

    [Theory]
    [InlineData("a", "a")]
    [InlineData("a", " ")]
    public void Handler_ids_must_be_unique_and_nonblank(string first, string second) =>
        Assert.Throws<ArgumentException>(() => Dispatcher(new Handler(first), new Handler(second)));

    [Fact]
    public async Task Without_handlers_nothing_touches_the_database()
    {
        var dispatcher = Dispatcher();
        Assert.False(dispatcher.HasHandlers);
        Assert.Equal(0, await dispatcher.DispatchAsync());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => dispatcher.DispatchAsync(0));
    }

    [Theory]
    [InlineData("Host=events", "Host=shared", "Host=events")]
    [InlineData(" ", "Host=shared", "Host=shared")]
    public void Connection_string_priority(string? module, string? shared, string expected) =>
        Assert.Equal(expected, EventsDatabaseConfiguration.Resolve(Env(module, shared)));

    [Fact]
    public async Task Missing_configuration_fails_only_when_a_connection_opens_and_names_only_the_variables()
    {
        var options = new DbContextOptionsBuilder<EventsDbContext>();
        EventsDatabaseConfiguration.Configure(options, Env(null, ""));
        await using var db = new EventsDbContext(options.Options);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.Database.OpenConnectionAsync());
        Assert.Equal(EventsDatabaseConfiguration.MissingMessage, error.Message);
        Assert.Throws<InvalidOperationException>(() => EventsDatabaseConfiguration.Resolve(Env(null, "")));
    }

    private static Func<string, string?> Env(string? module, string? shared) => name => name switch
    {
        EventsDatabaseConfiguration.ModuleVariable => module,
        EventsDatabaseConfiguration.SharedVariable => shared,
        _ => null,
    };

    private static DomainEventDispatcher Dispatcher(params IDomainEventHandler[] handlers) => new(
        new EventsDbContext(new DbContextOptionsBuilder<EventsDbContext>().UseNpgsql("Host=unused.invalid").Options),
        handlers, TimeProvider.System, NullLogger<DomainEventDispatcher>.Instance);

    private sealed class Handler(string id) : IDomainEventHandler
    {
        public string Id => id;
        public Task HandleAsync(DomainEventEnvelope envelope, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed record Unregistered(int ActorUserId) : DomainEvent(ActorUserId)
    {
        public override string Kind => "x.unregistered";
    }
}
