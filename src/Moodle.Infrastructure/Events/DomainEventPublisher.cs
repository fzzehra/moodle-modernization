using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Moodle.Application.Errors;
using Moodle.Application.Events;
using Npgsql;

namespace Moodle.Infrastructure.Events;

/// <summary>
/// YZ destekli (Claude Code). Olayı çağıranın bağlantısı ve transaction'ı üzerinde yazar (GrdItemProvisioner deseni);
/// kendi bağlantısını açmaz.
/// </summary>
public sealed class DomainEventPublisher(EventsDbContext configured, TimeProvider clock) : IDomainEventPublisher
{
    public async Task PublishAsync(DomainEvent domainEvent, DbTransaction transaction, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentNullException.ThrowIfNull(transaction);
        var connection = transaction.Connection
            ?? throw new InvalidOperationException("Transaction tamamlanmış; olay yazılamaz.");
        var payload = DomainEventTypes.Serialize(domainEvent);
        RequireSameDatabase(connection);

        await using var db = new EventsDbContext(new DbContextOptionsBuilder<EventsDbContext>().UseNpgsql(connection).Options);
        await db.Database.UseTransactionAsync(transaction, ct);
        db.Events.Add(new StoredEvent
        {
            Kind = domainEvent.Kind,
            Version = domainEvent.Version,
            ActorUserId = domainEvent.ActorUserId,
            OccurredAt = clock.GetUtcNow(),
            Payload = payload,
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Hata iletisi bağlantı dizesini, sunucu adını ya da parolayı içermez.</summary>
    private void RequireSameDatabase(DbConnection connection)
    {
        var events = new NpgsqlConnectionStringBuilder(configured.Database.GetConnectionString());
        var caller = new NpgsqlConnectionStringBuilder(connection.ConnectionString);
        if (!string.Equals(events.Host, caller.Host, StringComparison.OrdinalIgnoreCase) || events.Port != caller.Port
            || events.Database != caller.Database || events.Username != caller.Username)
            throw new AppException("event_transaction_unavailable",
                "The event cannot be recorded in the same transaction: the module and the event store do not use the same database.", 503);
    }
}
