using Microsoft.EntityFrameworkCore;
using Moodle.Application.Advising;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// YZ destekli (Claude Code). ADV 1 (Sinem): <see cref="ICourseAdvisingSettingsService"/> gerçeklemesi.
/// Yazım, otomatik onay ve danışman onayıyla aynı ders başına ADV kontenjan kilidini alır (K1, sözleşme §6): kapı
/// altında okunan sınır, komut dönene kadar bayatlamaz. K1'den sonra U-8 ders yaşam döngüsü kilidi ADV bağlantısında
/// alınır; süren bir ders silmesi bitene kadar beklenir. CRS'de satır kilidi alınmaz; dersin varlığı kilit altında düz
/// okumayla doğrulanır.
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
            throw AppException.Validation("invalid_capacity", "Capacity must be empty (unlimited) or at least 1.");
        if (update.Version < 0)
            throw AppException.Validation("validation_failed", "Version cannot be negative.");

        await using var transaction = await adv.Database.BeginTransactionAsync(ct);
        // K1 → U-8 yaşam döngüsü kilidi. Kilit beklenirken ders silinmiş ya da silme işine alınmış olabilir: varlık
        // kilit altında yeniden doğrulanır. Silme ADV bağlantısını kaybetse bile yaşam döngüsü kilidi CRS'de tutulur.
        await AdvCourseLifecycleLock.AcquireForWriteAsync(adv, crs, [courseId], ct);
        await RequireCourseAsync(courseId, ct);

        var row = await adv.CourseCapacities.SingleOrDefaultAsync(x => x.CourseId == courseId, ct);
        if ((row?.Version ?? 0) != update.Version)
            throw AppException.Conflict("version_conflict", "The course settings were changed by another request; refresh the page and try again.");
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
        if (!await AdvCourseLifecycleLock.IsCourseAvailableAsync(crs, courseId, ct))
            throw AppException.NotFound("Course not found.");
    }

    private static CourseAdvisingSettings ToSettings(int courseId, CourseCapacity? row) =>
        row is null
            ? new CourseAdvisingSettings(courseId, null, false, 0)
            : new CourseAdvisingSettings(courseId, row.MaxActiveStudents, row.RequiresAdvisorApproval, row.Version);
}
