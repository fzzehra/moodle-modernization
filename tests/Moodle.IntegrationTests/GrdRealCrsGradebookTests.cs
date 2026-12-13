using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.Abstractions;
using Moodle.Application.Grading;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Auth;
using Moodle.Infrastructure.Courses;
using Moodle.Infrastructure.Grading;

namespace Moodle.IntegrationTests;

public sealed class GrdRealCrsGradebookTests(V2Fixture fixture) : IClassFixture<V2Fixture>
{
    [Fact]
    public async Task T_GRD_03_gradebook_pages_only_active_students_from_real_crs()
    {
        var assistant = await AuthPostgresFixture.SeedUserAsync(fixture, "grd-assistant", "test-pass");
        var suspendedStudent = await AuthPostgresFixture.SeedUserAsync(fixture, "grd-suspended", "test-pass");
        var futureStudent = await AuthPostgresFixture.SeedUserAsync(fixture, "grd-future", "test-pass");
        using (var scope = fixture.Services.CreateScope())
        {
            var crs = scope.ServiceProvider.GetRequiredService<CrsDbContext>();
            crs.Enrolments.AddRange(
                new CourseEnrolment { CourseId = fixture.CourseId, UserId = assistant.Id, Role = "Teacher" },
                new CourseEnrolment { CourseId = fixture.CourseId, UserId = suspendedStudent.Id, Role = "Student", Suspended = true },
                new CourseEnrolment { CourseId = fixture.CourseId, UserId = futureStudent.Id, Role = "Student", StartsAt = DateTimeOffset.UtcNow.AddDays(1) });
            await crs.SaveChangesAsync();
        }

        var expectedStudents = new[] { fixture.StudentId, fixture.OtherId }.Order().ToArray();
        using var teacher = await fixture.Login("v2-teacher");
        var path = $"/api/v1/courses/{fixture.CourseId}/gradebook?limit=1";

        var firstPage = Assert.IsType<GradebookView>(await teacher.GetFromJsonAsync<GradebookView>(path));
        Assert.Equal(expectedStudents[0], Assert.Single(firstPage.Learners).LearnerId);
        Assert.Equal(expectedStudents[0].ToString(), firstPage.NextCursor);

        var secondPage = Assert.IsType<GradebookView>(
            await teacher.GetFromJsonAsync<GradebookView>($"{path}&cursor={firstPage.NextCursor}"));
        Assert.Equal(expectedStudents[1], Assert.Single(secondPage.Learners).LearnerId);
        Assert.Null(secondPage.NextCursor);
    }

    [Fact]
    public async Task GRD_FR_03_names_come_from_identity_with_username_fallback_and_skip_deleted()
    {
        var named = await AuthPostgresFixture.SeedUserAsync(fixture, "grd-name-full", "test-pass");
        var unnamed = await AuthPostgresFixture.SeedUserAsync(fixture, "grd-name-empty", "test-pass");
        var deleted = await AuthPostgresFixture.SeedUserAsync(fixture, "grd-name-deleted", "test-pass", deleted: true);
        using var scope = fixture.Services.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var user = await auth.Users.SingleAsync(x => x.Id == named.Id);
        (user.FirstName, user.LastName) = ("Ada", "Yilmaz");
        await auth.SaveChangesAsync();
        var query = scope.ServiceProvider.GetRequiredService<IUserNameQuery>();

        var names = await query.GetDisplayNamesAsync([named.Id, unnamed.Id, deleted.Id, int.MaxValue]);

        Assert.IsType<GrdUserNameQuery>(query);
        Assert.Equal(2, names.Count);
        Assert.Equal("Ada Yilmaz", names[named.Id]);
        Assert.Equal("grd-name-empty", names[unnamed.Id]);
    }
}
