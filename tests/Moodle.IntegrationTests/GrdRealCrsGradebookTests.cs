using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.Grading;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Courses;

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
}
