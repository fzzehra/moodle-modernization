using Moodle.Web.Assignments;

namespace Moodle.Web.Home;

public sealed record DashboardCourse(int Id, string FullName, string ShortName, bool IsStudent, bool IsTeacher);
public sealed record DashboardDeadline(int AssignmentId, string Title, int CourseId, string CourseShortName, DateTimeOffset DueAt, bool Teaching);
public sealed record DashboardGrade(int CourseId, string CourseShortName, string Name, decimal Score, decimal MaxScore);
public sealed record DashboardRequests(int Pending, int Approved, int Rejected);
public sealed record DashboardSuggestion(int CourseId, string ShortName, string FullName);
public sealed record DashboardCourseAverage(int CourseId, string ShortName, string FullName, int Percent);

public sealed record DashboardData(
    IReadOnlyList<DashboardCourse> Courses,
    IReadOnlyList<DashboardDeadline> Deadlines,
    IReadOnlyList<DashboardGrade> Grades,
    DashboardRequests? Requests,
    IReadOnlyList<DashboardSuggestion> Suggestions,
    bool CoursesUnavailable)
{
    /// <summary>Liste sınırından önceki bütün yaklaşan teslimler.</summary>
    public int DeadlineCount { get; init; }
    public int DueThisWeek { get; init; }
    /// <summary>Notlu kalemlerin ağırlıksız yüzde ortalaması; not yoksa null.</summary>
    public int? AveragePercent { get; init; }
    public IReadOnlyList<DashboardCourseAverage> CourseAverages { get; init; } = [];
}

/// <summary>
/// YZ destekli (Claude Code): ana sayfa panosu. Yeni API ucu eklemez; mevcut uçları sunucu tarafında, oturum çereziyle
/// (<see cref="AsgClient"/>, aynı köken denetimi) çağırır: CRS <c>GET /courses</c>, AUTH <c>GET /auth/permissions</c>,
/// ASG <c>GET /courses/{id}/assignments</c>, GRD <c>GET /courses/{id}/my-grades</c>, ADV <c>GET /enrollment-requests/mine</c>,
/// PLAN <c>GET /students/me/plan</c>. Her bölüm ayrı yüklenir; biri hata verirse yalnız o bölüm boş kalır.
/// "Derslerim", oturum sahibinin ödev gönderebildiği (öğrenci) veya not verebildiği (öğretmen) derslerdir.
/// </summary>
public sealed class DashboardLoader(AsgClient api, TimeProvider clock)
{
    private const string Submit = "mod/assign:submit";
    private const string Grade = "mod/assign:grade";
    public const int MaxDeadlines = 6;
    public const int MaxGrades = 5;
    public const int MaxSuggestions = 3;

    public async Task<DashboardData> LoadAsync()
    {
        var requests = TryAsync(LoadRequestsAsync);
        var suggestions = TryAsync(LoadSuggestionsAsync);

        var visible = await TryAsync(() => Get<List<CourseDto>>("/api/v1/courses"));
        var courses = new List<DashboardCourse>();
        if (visible is not null)
        {
            var roles = await Task.WhenAll(visible.Select(async c =>
            {
                var granted = await TryAsync(() => Get<PermissionsDto>(
                    $"/api/v1/auth/permissions?courseId={c.Id}&capabilities={Uri.EscapeDataString(Submit + "," + Grade)}"));
                var list = granted is { } p && p.CourseId == c.Id ? p.Permissions ?? [] : [];
                return new DashboardCourse(c.Id, c.FullName, c.ShortName, list.Contains(Submit), list.Contains(Grade));
            }));
            courses.AddRange(roles.Where(c => c.IsStudent || c.IsTeacher).OrderBy(c => c.FullName, StringComparer.CurrentCulture));
        }

        var now = clock.GetUtcNow();
        var perCourse = await Task.WhenAll(courses.Select(async course =>
        {
            var assignments = await TryAsync(() => Get<List<AssignmentData>>($"/api/v1/courses/{course.Id}/assignments")) ?? [];
            var deadlines = assignments
                .Where(a => a.DueAt is { } due && due >= now)
                .Select(a => new DashboardDeadline(a.Id, a.Title, course.Id, course.ShortName, a.DueAt!.Value, !course.IsStudent));
            var grades = course.IsStudent
                ? (await TryAsync(() => Get<MyGradesDto>($"/api/v1/courses/{course.Id}/my-grades")))?.Items
                    .Where(i => i.Score is not null)
                    .Select(i => new DashboardGrade(course.Id, course.ShortName, i.Name, i.Score!.Value, i.MaxScore)) ?? []
                : [];
            return (Deadlines: deadlines.ToList(), Grades: grades.ToList());
        }));

        // Sayılar ve ortalamalar liste sınırlarından önce hesaplanır.
        var allDeadlines = perCourse.SelectMany(x => x.Deadlines).OrderBy(d => d.DueAt).ToList();
        var allGrades = perCourse.SelectMany(x => x.Grades).ToList();
        var averages = courses
            .Select(c => (Course: c, Percent: DashboardFormat.Average(allGrades.Where(g => g.CourseId == c.Id))))
            .Where(x => x.Percent is not null)
            .Select(x => new DashboardCourseAverage(x.Course.Id, x.Course.ShortName, x.Course.FullName, x.Percent!.Value))
            .ToList();

        return new DashboardData(
            courses,
            allDeadlines.Take(MaxDeadlines).ToList(),
            allGrades.Take(MaxGrades).ToList(),
            await requests,
            await suggestions ?? [],
            visible is null)
        {
            DeadlineCount = allDeadlines.Count,
            DueThisWeek = allDeadlines.Count(d => d.DueAt - now <= TimeSpan.FromDays(7)),
            AveragePercent = DashboardFormat.Average(allGrades),
            CourseAverages = averages,
        };
    }

    private async Task<DashboardRequests> LoadRequestsAsync()
    {
        var mine = await Get<List<RequestDto>>("/api/v1/enrollment-requests/mine");
        // ADV EnrolmentRequestStatus: 1 Pending, 2 Approved, 3 Rejected, 4 AutoApproved, 5 CourseDeleted.
        return new DashboardRequests(mine.Count(r => r.Status == 1), mine.Count(r => r.Status is 2 or 4), mine.Count(r => r.Status == 3));
    }

    private async Task<IReadOnlyList<DashboardSuggestion>> LoadSuggestionsAsync()
    {
        var plan = await Get<PlanDto>("/api/v1/students/me/plan");
        return (plan.Recommended ?? []).Take(MaxSuggestions).Select(c => new DashboardSuggestion(c.CourseId, c.ShortName, c.FullName)).ToList();
    }

    private Task<T> Get<T>(string path) => api.SendAsync<T>(HttpMethod.Get, path);

    private static async Task<T?> TryAsync<T>(Func<Task<T>> load) where T : class
    {
        try { return await load(); }
        catch (Exception ex) when (ex is AsgClientException or HttpRequestException or System.Text.Json.JsonException or NotSupportedException)
        {
            return null;
        }
    }

    private sealed record CourseDto(int Id, string FullName, string ShortName, bool Visible);
    private sealed record PermissionsDto(int CourseId, List<string>? Permissions);
    private sealed record MyGradesDto(int CourseId, List<MyGradeDto> Items);
    private sealed record MyGradeDto(string Name, decimal MaxScore, decimal? Score);
    private sealed record RequestDto(int Status);
    private sealed record PlanDto(List<PlanCourseDto>? Recommended);
    private sealed record PlanCourseDto(int CourseId, string ShortName, string FullName);
}
