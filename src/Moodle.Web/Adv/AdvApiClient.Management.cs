using System.Globalization;
using System.Net;

namespace Moodle.Web.Adv;

public sealed partial class AdvApiClient
{
    public Task<List<AdvCompletion>> CompletionsAsync(int courseId, CancellationToken ct = default) =>
        SendAsync<List<AdvCompletion>>(HttpMethod.Get, $"courses/{courseId}/completions", null, ct);

    public Task<AdvCompletion> SaveCompletionAsync(int courseId, int studentId, DateTimeOffset completedAt,
        CancellationToken ct = default) =>
        SendAsync<AdvCompletion>(HttpMethod.Put, $"courses/{courseId}/completions/{studentId}",
            new { CompletedAt = completedAt.ToUniversalTime() }, ct);

    public Task DeleteCompletionAsync(int courseId, int studentId, CancellationToken ct = default) =>
        SendAsync<object?>(HttpMethod.Delete, $"courses/{courseId}/completions/{studentId}", null, ct);

    public Task<AdvCourseSettings> SettingsAsync(int courseId, CancellationToken ct = default) =>
        SendAsync<AdvCourseSettings>(HttpMethod.Get, $"courses/{courseId}/advising-settings", null, ct);

    public Task<AdvCourseSettings> SaveSettingsAsync(int courseId, AdvSettingsUpdate update,
        CancellationToken ct = default) =>
        SendAsync<AdvCourseSettings>(HttpMethod.Put, $"courses/{courseId}/advising-settings", update, ct);

    private static string ManagementMessage(HttpStatusCode status, string? code, string? message) => (status, code) switch
    {
        (HttpStatusCode.Unauthorized, _) => "Log in to use this page.",
        (HttpStatusCode.Forbidden, _) => "You do not have permission to manage this course.",
        (HttpStatusCode.NotFound, _) => message ?? "The course or target user was not found.",
        (HttpStatusCode.ServiceUnavailable, "auth_not_ready") => "The authentication and authorization system is not ready yet.",
        (HttpStatusCode.Conflict, "adv_completion_imported") => "Records imported from Moodle cannot be changed or deleted.",
        (HttpStatusCode.Conflict, "version_conflict") => "The settings were changed by another action. Your draft is kept. Load the current settings and compare.",
        (HttpStatusCode.UnprocessableEntity, _) => message ?? "Check the entered values.",
        (HttpStatusCode.BadRequest, _) => "Invalid request. Check the entered values.",
        _ => "The action could not be completed. Please try again."
    };
}

public sealed record AdvCompletion(int StudentUserId, int CourseId, DateTimeOffset CompletedAt, int Source)
{
    public bool IsManual => Source == 1;
}

public sealed record AdvCourseSettings(int CourseId, int? MaxActiveStudents, bool RequiresAdvisorApproval, long Version);
public sealed record AdvSettingsUpdate(int? MaxActiveStudents, bool RequiresAdvisorApproval, long Version);

internal static class AdvCompletionUtc
{
    private const string InputFormat = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF";

    public static string Format(DateTimeOffset time) =>
        time.UtcDateTime.ToString(InputFormat, CultureInfo.InvariantCulture);

    public static bool TryParse(string? value, out DateTimeOffset time) =>
        DateTimeOffset.TryParseExact(value, ["yyyy-MM-dd'T'HH:mm", InputFormat], CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out time);
}
