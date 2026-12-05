using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Courses;
using static Moodle.IntegrationTests.CrsApiTestSupport;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): AUTH-BR-14. Ders içeriği (bölümler) yalnızca oturuma değil, etkin ders kaydına
/// bağlıdır (Moodle <c>require_login($course)</c>). Gerçek AUTH oturumu ve gerçek CRS kayıtlarıyla çalışır.
/// İstisnalar: site yöneticisi kayıtsız da görebilir; gizli derste öğrenci reddedilir (<c>course.viewhidden</c>).
/// </summary>
public sealed class CrsSectionAccessTests(AuthPostgresFixture auth, CrsPostgresFixture crs)
    : IClassFixture<AuthPostgresFixture>, IClassFixture<CrsPostgresFixture>
{
    private const string Password = "parola1234";
    private const string SectionName = "AUTH-BR-14 korunan bölüm";

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    private WebApplicationFactory<Program> Factory()
    {
        using var db = crs.CreateContext();
        var crsConnection = db.Database.GetConnectionString();
        return auth.CreateFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<CrsDbContext>();
            services.RemoveAll<DbContextOptions<CrsDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<CrsDbContext>>();
            services.AddDbContext<CrsDbContext>(options => options.UseNpgsql(crsConnection));
        }));
    }

    private static async Task<HttpClient> LoginAsync(WebApplicationFactory<Program> factory, string username)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return client;
    }

    private async Task<(WebApplicationFactory<Program> Factory, HttpClient Manager, Course Course)> CourseWithSectionAsync(bool visible)
    {
        var factory = Factory();
        var manager = Unique("yonetici");
        await AuthPostgresFixture.SeedUserAsync(factory, manager, Password, systemRoles: ["Manager"]);
        var managerClient = await LoginAsync(factory, manager);
        var category = await CreateCategoryAsync(managerClient);
        var course = await CreateCourseAsync(managerClient, category.Id, visible);
        await using var db = crs.CreateContext();
        db.Sections.Add(new CourseSection { CourseId = course.Id, Name = SectionName });
        await db.SaveChangesAsync();
        return (factory, managerClient, course);
    }

    private async Task<HttpClient> UserAsync(WebApplicationFactory<Program> factory, int? courseId = null,
        string role = "Student", bool suspended = false)
    {
        var name = Unique("kullanici");
        var user = await AuthPostgresFixture.SeedUserAsync(factory, name, Password);
        if (courseId is int id)
        {
            await using var db = crs.CreateContext();
            db.Enrolments.Add(new CourseEnrolment { CourseId = id, UserId = user.Id, Role = role, Suspended = suspended });
            await db.SaveChangesAsync();
        }
        return await LoginAsync(factory, name);
    }

    private static async Task AssertDeniedWithoutSectionsAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(SectionName, body);
        await AssertErrorAsync(response, status, code);
    }

    [Fact]
    public async Task AUTH_BR_14_signed_in_user_without_enrolment_cannot_read_course_sections()
    {
        var (factory, manager, course) = await CourseWithSectionAsync(visible: true);
        using var _ = manager;
        var path = $"/api/v1/courses/{course.Id}/sections";

        // Kayıtsız, başka derse kayıtlı ve askıya alınmış kullanıcılar ders içeriğini alamaz.
        using var outsider = await UserAsync(factory);
        await AssertDeniedWithoutSectionsAsync(await outsider.GetAsync(path), HttpStatusCode.Forbidden, "forbidden");

        var otherCourse = await CreateCourseAsync(manager, course.CategoryId);
        using var otherCourseStudent = await UserAsync(factory, otherCourse.Id);
        await AssertDeniedWithoutSectionsAsync(await otherCourseStudent.GetAsync(path), HttpStatusCode.Forbidden, "forbidden");

        using var suspended = await UserAsync(factory, course.Id, suspended: true);
        await AssertDeniedWithoutSectionsAsync(await suspended.GetAsync(path), HttpStatusCode.Forbidden, "forbidden");

        using var anonymous = factory.CreateClient();
        await AssertDeniedWithoutSectionsAsync(await anonymous.GetAsync(path), HttpStatusCode.Unauthorized, "not_authenticated");

        // Ders kataloğu bilgisi (course.view) bu düzeltmeden etkilenmez.
        Assert.Equal(HttpStatusCode.OK, (await outsider.GetAsync($"/api/v1/courses/{course.Id}")).StatusCode);
    }

    [Theory]
    [InlineData("Student")]
    [InlineData("Teacher")]
    [InlineData("EditingTeacher")]
    public async Task AUTH_BR_14_enrolled_user_and_unenrolled_site_manager_read_course_sections(string role)
    {
        var (factory, manager, course) = await CourseWithSectionAsync(visible: true);
        using var _ = manager;
        var path = $"/api/v1/courses/{course.Id}/sections";

        using var enrolled = await UserAsync(factory, course.Id, role);
        var sections = await enrolled.GetFromJsonAsync<List<CourseSection>>(path);
        Assert.Contains(sections!, s => s.Name == SectionName);

        var managerSections = await manager.GetFromJsonAsync<List<CourseSection>>(path);
        Assert.Contains(managerSections!, s => s.Name == SectionName);
    }

    [Fact]
    public async Task AUTH_BR_14_hidden_course_sections_follow_viewhidden()
    {
        var (factory, manager, course) = await CourseWithSectionAsync(visible: false);
        using var _ = manager;
        var path = $"/api/v1/courses/{course.Id}/sections";

        using var student = await UserAsync(factory, course.Id);
        await AssertDeniedWithoutSectionsAsync(await student.GetAsync(path), HttpStatusCode.Forbidden, "forbidden");

        using var teacher = await UserAsync(factory, course.Id, "Teacher");
        Assert.Equal(HttpStatusCode.OK, (await teacher.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync(path)).StatusCode);
    }
}
