
namespace Moodle.Application.Courses;

public static class CourseValidation
{
    public static void Validate(
        string fullName,
        string shortName,
        string? idNumber,
        DateTimeOffset? start,
        DateTimeOffset? end)
    {
        if (string.IsNullOrWhiteSpace(fullName) ||
            string.IsNullOrWhiteSpace(shortName))
            throw new ArgumentException(
                "Course name and short name are required.");

        if (new[] { fullName, shortName, idNumber ?? "" }
            .Any(s => s.Any(char.IsControl)))
            throw new ArgumentException(
                "Course fields cannot contain TAB or control characters.");

        if (fullName.Length > 255 || shortName.Length > 100 || idNumber?.Length > 100)
            throw new ArgumentException("Course fields exceed the allowed length.");

        if (start.HasValue && end.HasValue &&
            end.Value < start.Value)
            throw new ArgumentException(
                "End date cannot be before the start date.");
    }

    // CRS-FR-07 / CRS-BR-08: kayıt oluşturma ve güncelleme aynı tarih kuralını kullanır.
    public static void ValidateEnrolmentDates(DateTimeOffset? startsAt, DateTimeOffset? endsAt)
    {
        if (startsAt.HasValue && endsAt.HasValue && endsAt <= startsAt)
            throw new ArgumentException("Invalid enrolment dates.");
    }

    public static void ValidateRole(string role)
    {
        if (string.IsNullOrWhiteSpace(role) || role.Length > 50 || role.Any(char.IsControl))
            throw new ArgumentException("Invalid role.");
    }
}
