using Moodle.Application.Abstractions;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Courses;

namespace Moodle.IntegrationTests;

public sealed class CrsCourseTeacherQueryTests(CrsPostgresFixture fixture) : IClassFixture<CrsPostgresFixture>
{
    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task Only_active_teachers_in_this_course_are_sorted_at_the_injected_time()
    {
        await using var db = fixture.CreateContext();
        var now = new DateTimeOffset(2040, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var service = new CrsService(db, clock: new Clock(now));
        var category = await service.SaveCategoryAsync(new() { Name = "Teachers" });
        var course = await service.SaveCourseAsync(new() { CategoryId = category.Id, FullName = "Course", ShortName = "T1" });
        var other = await service.SaveCourseAsync(new() { CategoryId = category.Id, FullName = "Other", ShortName = "T2" });
        db.Enrolments.AddRange(
            new CourseEnrolment { CourseId = course.Id, UserId = 90, Role = "Teacher" },
            new() { CourseId = course.Id, UserId = 40, Role = "EditingTeacher", StartsAt = now, EndsAt = now.AddHours(1) },
            new() { CourseId = course.Id, UserId = 30, Role = "Teacher", Suspended = true },
            new() { CourseId = course.Id, UserId = 31, Role = "EditingTeacher", StartsAt = now.AddSeconds(1) },
            new() { CourseId = course.Id, UserId = 32, Role = "Teacher", EndsAt = now },
            new() { CourseId = course.Id, UserId = 33, Role = "EditingTeacher", EndsAt = now.AddHours(-1) },
            new() { CourseId = course.Id, UserId = 34, Role = "Student" },
            new() { CourseId = other.Id, UserId = 35, Role = "Teacher" });
        await db.SaveChangesAsync();

        ICourseTeacherQuery query = service;
        Assert.Equal(new[] { 40, 90 }, await query.ListActiveTeacherIdsAsync(course.Id));
    }

    [Fact]
    public async Task Unknown_course_returns_empty_list()
    {
        await using var db = fixture.CreateContext();
        Assert.Empty(await new CrsService(db).ListActiveTeacherIdsAsync(int.MaxValue));
    }
}
