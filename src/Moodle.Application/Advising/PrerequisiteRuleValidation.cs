using Moodle.Application.Abstractions;
using Moodle.Application.Errors;
using Moodle.Domain.Advising;

namespace Moodle.Application.Advising;

/// <summary>
/// YZ destekli (Claude Code): ön koşul yönetiminin veritabanından bağımsız girdi kuralları. Gerçek ve sahte
/// <see cref="IPrerequisiteManagementService"/> aynı kuralları ve hata kodlarını kullanır.
/// </summary>
public static class PrerequisiteRuleValidation
{
    /// <summary><c>adv_prerequisite_rules.Note</c> sütun uzunluğu (AdvDbContext.NoteMaxLength ile aynı).</summary>
    public const int NoteMaxLength = 1000;

    /// <summary>Girdiyi doğrular ve notu normalleştirir (kırpılır; boşsa null). Kendine ön koşul 422 <see cref="AdvErrorCodes.PrerequisiteSelf"/>.</summary>
    public static string? Validate(int courseId, int requiredCourseId, PrerequisiteKind kind, string? note, long? version = null)
    {
        if (requiredCourseId <= 0)
            throw AppException.Validation("validation_failed", "Ön koşul dersi geçersiz.");
        if (requiredCourseId == courseId)
            throw AppException.Validation(AdvErrorCodes.PrerequisiteSelf, "Ders kendisine ön koşul olarak eklenemez.");
        if (kind is not (PrerequisiteKind.Hard or PrerequisiteKind.Soft))
            throw AppException.Validation("validation_failed", "Ön koşul türü zorunlu (1) ya da önerilen (2) olmalıdır.");
        RequireVersion(version);
        var normalized = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (normalized?.Length > NoteMaxLength)
            throw AppException.Validation("validation_failed", $"Not en fazla {NoteMaxLength} karakter olabilir.");
        return normalized;
    }

    public static void RequireVersion(long? version)
    {
        if (version < 0)
            throw AppException.Validation("validation_failed", "Sürüm negatif olamaz.");
    }

    public static AppException CourseNotFound() => AppException.NotFound("Ders bulunamadı.");

    public static AppException RuleNotFound() => AppException.NotFound("Ön koşul bulunamadı.");

    /// <summary>
    /// K9 (ADV-Ortak-Sozlesmeler-v3 §8): bulunamayan ve çağıranın göremediği gerekli ders aynı yanıtı alır,
    /// <c>404 course_not_found</c>; ileti de aynıdır, böylece gizli bir dersin var olduğu öğrenilemez.
    /// </summary>
    public static AppException RequiredCourseNotFound() =>
        new(AdvErrorCodes.CourseNotFound, "Ön koşul dersi bulunamadı.", 404);

    /// <summary>
    /// Gerekli dersi çağıran görebilir mi: CRS <c>GET /courses/{id}</c> kuralı (<c>course.view</c> herkese açık; gizli
    /// derste o dersin bağlamında <c>course.viewhidden</c>). Oturumsuz çağıran gizli dersi göremez.
    /// </summary>
    public static async Task<bool> CanSeeRequiredCourseAsync(ICurrentUser user, IAccessPolicy policy, int requiredCourseId,
        bool visible, CancellationToken ct)
    {
        if (visible)
            return true;
        return user is { IsAuthenticated: true, UserId: > 0 }
            && await policy.HasCapabilityAsync(user.UserId.Value, "course.viewhidden", ContextRef.ForCourse(requiredCourseId), ct);
    }

    public static AppException VersionConflict() =>
        AppException.Conflict("version_conflict", "Ön koşul başka bir istekle değişti; sayfayı yenileyip yeniden deneyin.");

    public static AppException Duplicate() =>
        AppException.Conflict(AdvErrorCodes.PrerequisiteDuplicate, "Bu ders zaten ön koşul olarak tanımlı.");

    public static AppException Cycle() =>
        AppException.Conflict(AdvErrorCodes.PrerequisiteCycle, "Bu ön koşul doğrudan ya da dolaylı bir döngü oluşturur.");
}
