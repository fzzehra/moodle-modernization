using Microsoft.EntityFrameworkCore;
using Moodle.Application.Courses;

namespace Moodle.Infrastructure.Notifications;

/// <summary>YZ destekli (Claude Code). CRS <c>course.deleted</c> olayında dersin bildirimlerini siler; tekrar çağrılabilir.</summary>
public sealed class NtfCourseDeletedExtension(NtfDbContext db) : ICrsEventExtension
{
    public string Id => "ntf.course-deleted";
    public int Order => 100;

    public async Task HandleAsync(CrsChangeEvent notification, CancellationToken ct = default)
    {
        if (notification.Kind == "course.deleted")
            await db.Notifications.Where(n => n.CourseId == notification.CourseId).ExecuteDeleteAsync(ct);
    }
}
