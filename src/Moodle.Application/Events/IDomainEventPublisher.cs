using System.Data.Common;

namespace Moodle.Application.Events;

/// <summary>YZ destekli (Claude Code). Modüllerin ortak olay yayınlama arayüzü.</summary>
public interface IDomainEventPublisher
{
    /// <summary>
    /// Olayı çağıranın açık transaction'ında yazar; commit ve rollback çağıranındır. İşlem geri alınırsa olay da kalmaz.
    /// Olay tablosu çağıranla aynı veritabanında değilse hiçbir şey yazmadan 503 <c>event_transaction_unavailable</c> verir.
    /// EF Core'da transaction: <c>db.Database.CurrentTransaction!.GetDbTransaction()</c>.
    /// </summary>
    Task PublishAsync(DomainEvent domainEvent, DbTransaction transaction, CancellationToken ct = default);
}
