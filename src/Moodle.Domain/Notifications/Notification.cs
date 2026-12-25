namespace Moodle.Domain.Notifications;

/// <summary>
/// YZ destekli (Claude Code). Bir kullanıcının bildirimi (docs/NTF-Ortak-Olay-Sozlesmesi.md §6). Metin ve bağlantı teslim
/// anında yazılır; puan, geri bildirim ve ret gerekçesi yazılmaz.
/// </summary>
public sealed class Notification
{
    public const int TypeMaxLength = 50;
    public const int TitleMaxLength = 500;
    public const int UrlMaxLength = 200;

    public long Id { get; set; }
    public int RecipientUserId { get; set; }
    /// <summary>İşlemi yapan kullanıcı; sistem bildiriminde (<c>submission_receipt</c>) <c>null</c>.</summary>
    public int? SenderUserId { get; set; }
    public string Type { get; set; } = "";
    public string Title { get; set; } = "";
    /// <summary>Uygulama içi yol, <c>/</c> ile başlar.</summary>
    public string Url { get; set; } = "";
    public int CourseId { get; set; }
    public long SourceEventId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>Okunmadıysa <c>null</c>.</summary>
    public DateTimeOffset? ReadAt { get; set; }
}
