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
            throw AppException.Validation("validation_failed", "Invalid prerequisite course.");
        if (requiredCourseId == courseId)
            throw AppException.Validation(AdvErrorCodes.PrerequisiteSelf, "A course cannot be its own prerequisite.");
        if (kind is not (PrerequisiteKind.Hard or PrerequisiteKind.Soft))
            throw AppException.Validation("validation_failed", "Prerequisite type must be required (1) or recommended (2).");
        RequireVersion(version);
        var normalized = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (normalized?.Length > NoteMaxLength)
            throw AppException.Validation("validation_failed", $"The note can be at most {NoteMaxLength} characters.");
        return normalized;
    }

    public static void RequireVersion(long? version)
    {
        if (version < 0)
            throw AppException.Validation("validation_failed", "Version cannot be negative.");
    }

    public static AppException CourseNotFound() => AppException.NotFound("Course not found.");

    public static AppException RuleNotFound() => AppException.NotFound("Prerequisite not found.");

    /// <summary>
    /// K9 (ADV-Ortak-Sozlesmeler-v3 §8): bulunamayan ve çağıranın göremediği gerekli ders aynı yanıtı alır,
    /// <c>404 course_not_found</c>; ileti de aynıdır, böylece gizli bir dersin var olduğu öğrenilemez.
    /// </summary>
    public static AppException RequiredCourseNotFound() =>
        new(AdvErrorCodes.CourseNotFound, "Prerequisite course not found.", 404);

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
        AppException.Conflict("version_conflict", "The prerequisite was changed by another request; refresh the page and try again.");

    public static AppException Duplicate() =>
        AppException.Conflict(AdvErrorCodes.PrerequisiteDuplicate, "This course is already defined as a prerequisite.");

    public static AppException Cycle() =>
        AppException.Conflict(AdvErrorCodes.PrerequisiteCycle, "This prerequisite would create a direct or indirect cycle.");
}
