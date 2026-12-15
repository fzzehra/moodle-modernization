namespace Moodle.Web.Auth;

/// <summary>
/// YZ destekli (Claude Code): sayfaların düğme ve bağlantıları yalnız yetkili kullanıcıya göstermesi için çağıranın ders
/// bağlamındaki yetkilerini mevcut <c>GET /api/v1/auth/permissions</c> ucundan toplar. Yetki yalnız arayüzü süzer;
/// asıl denetim her zaman sunucudadır. Bir ders için yanıt alınamazsa o ders "yetki yok" sayılır (güvenli taraf).
/// </summary>
public static class CoursePermissions
{
    public const string CourseCreate = "course.create";
    public const string CourseUpdate = "course.update";
    public const string CourseDelete = "course.delete";
    public const string EnrolmentView = "enrolment.view";
    public const string GradeView = "grade.view";
    public const string GradeViewAll = "grade.viewall";
    public const string ManageFiles = "course.managefiles";
    public const string Submit = "mod/assign:submit";
    public const string AdvRequestCreate = "adv.request.create";

    /// <summary>Site düzeyi yetkiler (ör. <see cref="CourseCreate"/>) ders bağlamından bağımsızdır; bağlam kimliği 0 gönderilir.</summary>
    public const int SiteContext = 0;

    public static async Task<IReadOnlySet<string>> ForCourseAsync(AuthApiClient auth, int courseId,
        IReadOnlyCollection<string> capabilities, CancellationToken ct)
    {
        try
        {
            var result = await auth.PermissionsAsync(courseId, capabilities, ct);
            return result.CourseId == courseId && result.Permissions is { } granted
                ? granted.Where(capabilities.Contains).ToHashSet(StringComparer.Ordinal)
                : new HashSet<string>();
        }
        catch (Exception ex) when (ex is AuthApiException or HttpRequestException or System.Text.Json.JsonException)
        {
            return new HashSet<string>();
        }
    }

    public static async Task<IReadOnlyDictionary<int, IReadOnlySet<string>>> ForCoursesAsync(AuthApiClient auth,
        IEnumerable<int> courseIds, IReadOnlyCollection<string> capabilities, CancellationToken ct)
    {
        var ids = courseIds.Distinct().ToList();
        var sets = await Task.WhenAll(ids.Select(id => ForCourseAsync(auth, id, capabilities, ct)));
        return ids.Zip(sets).ToDictionary(x => x.First, x => x.Second);
    }
}
