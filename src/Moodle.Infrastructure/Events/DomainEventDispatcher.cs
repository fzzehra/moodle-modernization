using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moodle.Application.Events;

namespace Moodle.Infrastructure.Events;

/// <summary>
/// YZ destekli (Claude Code). Commit edilmiş olayları dinleyicilere iletir. Her (olay, dinleyici) çifti ayrı transaction'dadır;
/// olay satırı <c>FOR UPDATE SKIP LOCKED</c> ile alınır, böylece eşzamanlı dağıtıcılar aynı çifti birlikte işlemez.
/// Hata yalnız o çifti erteler: artan aralıkla en çok <see cref="MaxAttempts"/> kez denenir, sonra bırakılır.
/// </summary>
public sealed class DomainEventDispatcher
{
    public const int MaxAttempts = 10;
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);
    private static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(10);

    private readonly EventsDbContext _db;
    private readonly IReadOnlyList<IDomainEventHandler> _handlers;
    private readonly TimeProvider _clock;
    private readonly ILogger<DomainEventDispatcher> _logger;

    public DomainEventDispatcher(EventsDbContext db, IEnumerable<IDomainEventHandler> handlers, TimeProvider clock,
        ILogger<DomainEventDispatcher> logger)
    {
        (_db, _clock, _logger) = (db, clock, logger);
        _handlers = handlers.OrderBy(h => h.Id, StringComparer.Ordinal).ToArray();
        if (_handlers.Any(h => string.IsNullOrWhiteSpace(h.Id) || h.Id.Length > EventsDbContext.HandlerIdMaxLength)
            || _handlers.Select(h => h.Id).Distinct(StringComparer.Ordinal).Count() != _handlers.Count)
            throw new ArgumentException("Olay dinleyicisi kimlikleri benzersiz, dolu ve en çok 100 karakter olmalıdır.", nameof(handlers));
    }

    public bool HasHandlers => _handlers.Count > 0;

    /// <summary>n. başarısız denemeden sonraki bekleme: 5 sn, 10 sn, 20 sn… en çok 10 dk.</summary>
    internal static TimeSpan RetryDelay(int attempts) =>
        TimeSpan.FromSeconds(Math.Min(5 * Math.Pow(2, Math.Max(attempts, 1) - 1), MaxDelay.TotalSeconds));

    /// <returns>Denenen teslim sayısı (başarılı ve başarısız); 0 ise şu an bekleyen iş yoktur.</returns>
    public async Task<int> DispatchAsync(int limit = 100, CancellationToken ct = default)
    {
        if (limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(limit));
        var attempted = 0;
        foreach (var handler in _handlers)
        {
            var now = _clock.GetUtcNow();
            var ids = await _db.Events.AsNoTracking()
                .Where(e => !_db.Deliveries.Any(d => d.EventId == e.Id && d.HandlerId == handler.Id
                    && (d.DeliveredAt != null || d.Attempts >= MaxAttempts || d.NextAttemptAt > now)))
                .OrderBy(e => e.Id).Select(e => e.Id).Take(limit).ToListAsync(ct);
            foreach (var id in ids)
                if (await DeliverAsync(id, handler, ct))
                    attempted++;
        }
        return attempted;
    }

    private async Task<bool> DeliverAsync(long id, IDomainEventHandler handler, CancellationToken ct)
    {
        _db.ChangeTracker.Clear();
        await using var transaction = await _db.Database.BeginTransactionAsync(ct);
        // SKIP LOCKED ham SQL ister; satır başka bir dağıtıcıdaysa ya da silindiyse atlanır.
        var stored = (await _db.Events
            .FromSql($"""SELECT * FROM domain_events WHERE "Id" = {id} FOR UPDATE SKIP LOCKED""")
            .AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        if (stored is null) return false;

        // Aday listesi kilitten önce okundu; durum kilit altında yeniden denetlenir.
        var delivery = await _db.Deliveries.SingleOrDefaultAsync(d => d.EventId == id && d.HandlerId == handler.Id, ct);
        if (delivery is not null && (delivery.DeliveredAt is not null || delivery.Attempts >= MaxAttempts
            || delivery.NextAttemptAt > _clock.GetUtcNow()))
            return false;
        if (delivery is null)
            _db.Deliveries.Add(delivery = new EventDelivery { EventId = id, HandlerId = handler.Id });

        delivery.Attempts++;
        try
        {
            await handler.HandleAsync(new DomainEventEnvelope(stored.Id, stored.OccurredAt,
                DomainEventTypes.Deserialize(stored.Kind, stored.Version, stored.Payload)), ct);
            delivery.NextAttemptAt = _clock.GetUtcNow();
            delivery.DeliveredAt = delivery.NextAttemptAt;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;   // Kapanış deneme sayılmaz; transaction geri alınır.
        }
        catch (Exception ex)
        {
            delivery.NextAttemptAt = _clock.GetUtcNow() + RetryDelay(delivery.Attempts);
            if (delivery.Attempts >= MaxAttempts)
                _logger.LogError(ex, "Olay {EventId} ({Kind}) {HandlerId} dinleyicisine {Attempts} denemede iletilemedi; bırakıldı.",
                    id, stored.Kind, handler.Id, delivery.Attempts);
            else
                _logger.LogWarning(ex, "Olay {EventId} ({Kind}) {HandlerId} dinleyicisine iletilemedi (deneme {Attempts}); yeniden denenecek.",
                    id, stored.Kind, handler.Id, delivery.Attempts);
        }

        // Dinleyici işini yaptıysa kapanış isteği alındıyı yarıda bırakmasın.
        await _db.SaveChangesAsync(CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        return true;
    }

    /// <summary>30 günden eski ve hiçbir dinleyicide bekleyen teslimi kalmamış olayları siler.</summary>
    public async Task<int> CleanupAsync(CancellationToken ct = default)
    {
        var before = _clock.GetUtcNow() - Retention;
        var ids = _handlers.Select(h => h.Id).ToArray();
        return await _db.Events
            .Where(e => e.OccurredAt < before && _db.Deliveries.Count(d => d.EventId == e.Id && ids.Contains(d.HandlerId)
                && (d.DeliveredAt != null || d.Attempts >= MaxAttempts)) == ids.Length)
            .ExecuteDeleteAsync(ct);
    }
}
