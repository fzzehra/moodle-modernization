using Microsoft.EntityFrameworkCore;

namespace Moodle.Infrastructure.Events;

/// <summary>
/// YZ destekli (Claude Code). Ortak olay tabloları (docs/NTF-Ortak-Olay-Sozlesmesi.md §3); hiçbir modüle ait değildir.
/// Kullanıcı kimliği AUTH'a aittir, yabancı anahtar kurulmaz.
/// </summary>
public sealed class EventsDbContext(DbContextOptions<EventsDbContext> options) : DbContext(options)
{
    public const int KindMaxLength = 100;
    public const int HandlerIdMaxLength = 100;

    internal DbSet<StoredEvent> Events => Set<StoredEvent>();
    internal DbSet<EventDelivery> Deliveries => Set<EventDelivery>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<StoredEvent>(e =>
        {
            e.ToTable("domain_events");
            e.Property(x => x.Kind).HasMaxLength(KindMaxLength).IsRequired();
            e.Property(x => x.Payload).HasColumnType("jsonb").IsRequired();
            e.HasIndex(x => x.OccurredAt);
        });
        model.Entity<EventDelivery>(e =>
        {
            e.ToTable("domain_event_deliveries");
            e.HasKey(x => new { x.EventId, x.HandlerId });
            e.Property(x => x.HandlerId).HasMaxLength(HandlerIdMaxLength);
            e.HasOne<StoredEvent>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
