using Microsoft.EntityFrameworkCore;
using Moodle.Application.Advising;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code). ADV 1 (Sinem): <see cref="ICourseAdvisingSettingsService"/> gerçeklemesi.
/// Yazım, otomatik onay ve danışman onayıyla aynı ders başına ADV kontenjan kilidini alır (K1, sözleşme §6): kapı
/// altında okunan sınır, komut dönene kadar bayatlamaz. CRS'de kilit alınmaz; dersin varlığı düz okumayla doğrulanır.
/// Bu yüzden CRS ders kilidini tutan bir silme bu yazımı bekletmez, bu yazım da CRS'yi bekletmez.
/// </summary>
public sealed class AdvCourseAdvisingSettingsService(AdvDbContext adv, CrsDbContext crs) : ICourseAdvisingSettingsService
{
    public async Task<CourseAdvisingSettings> GetAsync(int courseId, CancellationToken ct = default)
    {
        await RequireCourseAsync(courseId, ct);
        var row = await adv.CourseCapacities.AsNoTracking().SingleOrDefaultAsync(x => x.CourseId == courseId, ct);
        return ToSettings(courseId, row);
    }

    public async Task<CourseAdvisingSettings> UpdateAsync(int courseId, CourseAdvisingSettingsUpdate update, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (update.MaxActiveStudents is < 1)
            throw AppException.Validation("invalid_capacity", "Kontenjan boş (sınırsız) ya da en az 1 olmalıdır.");
        if (update.Version < 0)
            throw AppException.Validation("validation_failed", "Sürüm negatif olamaz.");

        await using var transaction = await adv.Database.BeginTransactionAsync(ct);
        await AdvCourseCapacityLock.AcquireAsync(adv, courseId, ct);
        // Kilit beklenirken ders silinmiş ya da silme işine alınmış olabilir: varlık kilit altında yeniden doğrulanır.
        await RequireCourseAsync(courseId, ct);

        var row = await adv.CourseCapacities.SingleOrDefaultAsync(x => x.CourseId == courseId, ct);
        if ((row?.Version ?? 0) != update.Version)
            throw AppException.Conflict("version_conflict", "Ders ayarları başka bir istekle değişti; sayfayı yenileyip yeniden deneyin.");
        if (row is null)
        {
            row = new CourseCapacity { CourseId = courseId, Version = 0 };
            adv.CourseCapacities.Add(row);
        }
        row.MaxActiveStudents = update.MaxActiveStudents;
        row.RequiresAdvisorApproval = update.RequiresAdvisorApproval;
        row.Version++;
        await adv.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ToSettings(courseId, row);
    }

    /// <summary>CRS komutuyla aynı ölçüt: ders satırı yoksa ya da bekleyen/süren silme işi varsa 404.</summary>
    private async Task RequireCourseAsync(int courseId, CancellationToken ct)
    {
        var exists = courseId > 0 && await crs.Courses.AnyAsync(c => c.Id == courseId, ct);
        if (!exists || await crs.Database.SqlQuery<int>($"""
                SELECT 1 AS "Value" FROM crs_course_deletion_jobs
                WHERE "CourseId" = {courseId} AND "State" IN (1, 2)
                """).AnyAsync(ct))
            throw AppException.NotFound("Ders bulunamadı.");
    }

    private static CourseAdvisingSettings ToSettings(int courseId, CourseCapacity? row) =>
        row is null
            ? new CourseAdvisingSettings(courseId, null, false, 0)
            : new CourseAdvisingSettings(courseId, row.MaxActiveStudents, row.RequiresAdvisorApproval, row.Version);
}
