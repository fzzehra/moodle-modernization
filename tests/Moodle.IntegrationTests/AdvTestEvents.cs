using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Moodle.Application.Events;
using Moodle.Infrastructure.Events;

namespace Moodle.IntegrationTests;

internal sealed class AdvTestEvents(CrsPostgresFixture fixture, bool failAfterWrite = false) : IDomainEventPublisher
{
    public async Task PublishAsync(DomainEvent domainEvent, DbTransaction transaction, CancellationToken ct = default)
    {
        await using var crs = fixture.CreateContext();
        await using var db = EventsTestDatabase.CreateContext(crs.Database.GetConnectionString()!);
        await new DomainEventPublisher(db, TimeProvider.System).PublishAsync(domainEvent, transaction, ct);
        if (failAfterWrite)
            throw new WriteFailure();
    }

    public sealed class WriteFailure : Exception { }

    public static async Task<DomainEvent[]> ForCourseAsync(CrsPostgresFixture fixture, int course)
    {
        await using var crs = fixture.CreateContext();
        var rows = await crs.Database.SqlQuery<EventRow>($"""
            SELECT "Kind", "Version", "Payload"::text AS "Payload" FROM domain_events
            WHERE "Kind" LIKE 'adv.%' AND "Payload"->>'CourseId' = {course.ToString()}
            """).ToListAsync();
        return rows.Select(e => DomainEventTypes.Deserialize(e.Kind, e.Version, e.Payload)).ToArray();
    }

    private sealed record EventRow(string Kind, int Version, string Payload);
}
