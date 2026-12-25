using Microsoft.EntityFrameworkCore;
using Moodle.Domain.Notifications;

namespace Moodle.Infrastructure.Notifications;

/// <summary>
/// YZ destekli (Claude Code). NTF'nin tek tablosu. Kullanıcı, ders ve olay başka modüllerindir; yabancı anahtar kurulmaz.
/// </summary>
public sealed class NtfDbContext(DbContextOptions<NtfDbContext> options) : DbContext(options)
{
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Notification>(e =>
    {
        e.ToTable("ntf_notifications");
        e.Property(x => x.Type).HasMaxLength(Notification.TypeMaxLength).IsRequired();
        e.Property(x => x.Title).HasMaxLength(Notification.TitleMaxLength).IsRequired();
        e.Property(x => x.Url).HasMaxLength(Notification.UrlMaxLength).IsRequired();
        // Olay en az bir kez teslim edilir; aynı bildirim ikinci kez oluşmaz.
        e.HasIndex(x => new { x.SourceEventId, x.RecipientUserId, x.Type }).IsUnique();
        e.HasIndex(x => new { x.RecipientUserId, x.Id }).IsDescending(false, true);
        e.HasIndex(x => x.RecipientUserId).HasFilter("\"ReadAt\" IS NULL").HasDatabaseName("IX_ntf_notifications_unread");
        e.HasIndex(x => x.CourseId);
        e.HasIndex(x => x.CreatedAt);
    });
}
