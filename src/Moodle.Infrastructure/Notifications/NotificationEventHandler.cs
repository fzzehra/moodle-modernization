using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moodle.Application.Events;
using Moodle.Application.Notifications;

namespace Moodle.Infrastructure.Notifications;

/// <summary>
/// YZ destekli (Claude Code). Ortak olayları bildirime çevirir; NTF'nin diğer modüllerle tek bağlantısıdır.
/// Aynı olay yeniden gelirse benzersiz indeks ikinci bildirimi önler ve sinyal gönderilmez.
/// </summary>
public sealed class NotificationEventHandler(
    NtfDbContext db, NotificationComposer composer, INotificationSignal signal, TimeProvider clock,
    ILogger<NotificationEventHandler> logger) : IDomainEventHandler
{
    public const string HandlerId = "ntf.notifications";

    public string Id => HandlerId;

    public async Task HandleAsync(DomainEventEnvelope envelope, CancellationToken ct = default)
    {
        var drafts = await composer.ComposeAsync(envelope.Event, ct);
        if (drafts.Count == 0) return;

        var recipients = drafts.Select(d => d.RecipientUserId).ToArray();
        var senders = drafts.Select(d => d.SenderUserId).ToArray();
        var types = drafts.Select(d => d.Type).ToArray();
        var titles = drafts.Select(d => d.Title).ToArray();
        var urls = drafts.Select(d => d.Url).ToArray();
        var courses = drafts.Select(d => d.CourseId).ToArray();
        // ON CONFLICT ham SQL ister. Tek ifade: alıcıların ya hepsi yazılır ya hiçbiri.
        var added = await db.Database.SqlQuery<int>($"""
            INSERT INTO ntf_notifications
                ("RecipientUserId", "SenderUserId", "Type", "Title", "Url", "CourseId", "SourceEventId", "CreatedAt")
            SELECT d.recipient, d.sender, d.type, d.title, d.url, d.course, {envelope.Id}, {clock.GetUtcNow()}
            FROM unnest({recipients}, {senders}, {types}, {titles}, {urls}, {courses})
                AS d(recipient, sender, type, title, url, course)
            ON CONFLICT ("SourceEventId", "RecipientUserId", "Type") DO NOTHING
            RETURNING "RecipientUserId" AS "Value"
            """).ToListAsync(ct);
        if (added.Count == 0) return;

        try
        {
            await signal.ChangedAsync(added.Distinct().ToArray(), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Olay {EventId} bildirimleri kaydedildi ama anlık sinyal gönderilemedi.", envelope.Id);
        }
    }
}
