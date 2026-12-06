using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code): gerçek <see cref="ICapacityQuery"/> (sözleşme §5.2). Kilit almadan okunan anlık görüntü;
/// bağlayıcı değildir (bağlayıcı kontrol K1 kapısı altında <see cref="ICourseEnrolmentCommand"/>'dadır).
/// Sınır ADV'den (satır yoksa sınırsız), etkin Student sayısı CRS'den okunur (K2: rol Student, askıda değil, tarih aralığında).
/// </summary>
public sealed class AdvCapacityQuery(AdvDbContext adv, CrsDbContext crs) : ICapacityQuery
{
    public async Task<CourseCapacityInfo?> GetAsync(int courseId, CancellationToken ct = default) =>
        (await GetAsync([courseId], ct)).SingleOrDefault();

    public async Task<IReadOnlyList<CourseCapacityInfo>> GetAsync(IReadOnlyCollection<int> courseIds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(courseIds);
        var ids = courseIds.Distinct().ToArray();
        var existing = await crs.Courses.AsNoTracking().Where(c => ids.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct);
        var limits = await adv.CourseCapacities.AsNoTracking().Where(c => existing.Contains(c.CourseId))
            .ToDictionaryAsync(c => c.CourseId, c => c.MaxActiveStudents, ct);
        var now = DateTimeOffset.UtcNow;
        var counts = await crs.Enrolments.AsNoTracking()
            .Where(x => existing.Contains(x.CourseId) && x.Role == CrsCourseEnrolmentCommand.StudentRole && !x.Suspended
                && (!x.StartsAt.HasValue || x.StartsAt <= now) && (!x.EndsAt.HasValue || x.EndsAt > now))
            .GroupBy(x => x.CourseId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var known = existing.ToHashSet();
        return ids.Where(known.Contains)
            .Select(id => new CourseCapacityInfo(id, limits.GetValueOrDefault(id), counts.GetValueOrDefault(id))).ToList();
    }
}
