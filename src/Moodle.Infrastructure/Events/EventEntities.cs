namespace Moodle.Infrastructure.Events;

/// <summary>Yayınlanan olay; iş verisiyle aynı transaction'da yazılır.</summary>
internal sealed class StoredEvent
{
    public long Id { get; set; }
    public string Kind { get; set; } = "";
    public int Version { get; set; }
    public int ActorUserId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public string Payload { get; set; } = "";
}

/// <summary>Bir olayın bir dinleyiciye teslim durumu. İlk denemede oluşur.</summary>
internal sealed class EventDelivery
{
    public long EventId { get; set; }
    public string HandlerId { get; set; } = "";
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
}
