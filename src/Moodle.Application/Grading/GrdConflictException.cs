namespace Moodle.Application.Grading;

/// <summary>
/// Not yazma isteği mevcut durumla çakışıyor (API'de 409): kilitli veya elle değiştirilmiş not,
/// ya da istemcinin bildirdiği sürüm güncel değil.
/// </summary>
public sealed class GrdConflictException(string code, string message) : InvalidOperationException(message)
{
    public const string GradeLocked = "grade_locked";
    public const string GradeOverridden = "grade_overridden";
    public const string VersionConflict = "version_conflict";

    public string Code { get; } = code;

    public static GrdConflictException Locked() =>
        new(GradeLocked, "The grade in the gradebook is locked and cannot be changed.");

    public static GrdConflictException Overridden() =>
        new(GradeOverridden, "The grade in the gradebook is overridden; the grade cannot be transferred.");

    public static GrdConflictException Version() =>
        new(VersionConflict, "The assessment was changed by another request; refresh the page and try again.");
}
