namespace Moodle.Application.Events;

public sealed record DomainEventEnvelope(long Id, DateTimeOffset OccurredAt, DomainEvent Event);

/// <summary>
/// YZ destekli (Claude Code). Commit edilmiş olayları dinler. Teslim en az bir kezdir: aynı zarf yeniden gelebilir,
/// bu yüzden <see cref="HandleAsync"/> <see cref="DomainEventEnvelope.Id"/> ile tekrarı ayırt etmelidir.
/// Hata fırlatılırsa olay bu dinleyici için sonra yeniden denenir. İlgilenilmeyen türler sessizce geçilir.
/// </summary>
public interface IDomainEventHandler
{
    /// <summary>Dağıtımlar arasında sabit, benzersiz, en çok 100 karakter.</summary>
    string Id { get; }

    Task HandleAsync(DomainEventEnvelope envelope, CancellationToken ct = default);
}
