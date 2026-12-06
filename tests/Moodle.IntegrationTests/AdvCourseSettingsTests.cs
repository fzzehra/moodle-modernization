using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Application.Advising;
using Moodle.Application.Auth;
using Moodle.Application.Errors;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Advising;
using static Moodle.IntegrationTests.CrsApiTestSupport;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): ADV 1 kontenjan ve danışman onayı yönetimi (K5, sözleşme §6) — API, yetki, sürüm ve
/// gerçek PostgreSQL'de K1 kilidiyle eşzamanlılık.
/// </summary>
public sealed class AdvCourseSettingsTests(CrsApiFixture fixture) : IClassFixture<CrsApiFixture>
{
    private static readonly TimeSpan NoDeadlock = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan Blocked = TimeSpan.FromMilliseconds(700);

    private static string Route(int courseId) => $"/api/v1/courses/{courseId}/advising-settings";

    private async Task<int> CourseAsync()
    {
        await using var db = fixture.Database.CreateContext();
        var category = new CourseCategory { Name = "ADV ayar " + Guid.NewGuid() };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var course = new Course { CategoryId = category.Id, FullName = "ADV ayar dersi", ShortName = "AS-" + Guid.NewGuid().ToString("N")[..12] };
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        return course.Id;
    }

    private (AdvDbContext Adv, Moodle.Infrastructure.Courses.CrsDbContext Crs, AdvCourseAdvisingSettingsService Service) Open()
    {
        var adv = fixture.Database.CreateAdvContext();
        var crs = fixture.Database.CreateContext();
        return (adv, crs, new AdvCourseAdvisingSettingsService(adv, crs));
    }

    private static async Task<AppException> FailsAsync(Func<Task> action, int status, string code)
    {
        var error = await Assert.ThrowsAsync<AppException>(action);
        Assert.Equal((status, code), (error.StatusCode, error.Code));
        return error;
    }

    // ------------------------------------------------------------- API ve yetki

    [Fact]
    public async Task Endpoints_require_a_session_and_adv_capacity_manage_in_the_course_context()
    {
        var course = await CourseAsync();
        const string body = """{"maxActiveStudents":5,"requiresAdvisorApproval":false,"version":0}""";

        using (var anonymous = fixture.CreateFactory(authenticated: false))
        using (var client = anonymous.CreateClient())
        {
            await AssertErrorAsync(await client.GetAsync(Route(course)), HttpStatusCode.Unauthorized, "not_authenticated");
            await AssertErrorAsync(await SendAsync(client, "PUT", $"/courses/{course}/advising-settings", body),
                HttpStatusCode.Unauthorized, "not_authenticated");
        }

        var asked = new ConcurrentBag<(string Capability, ContextRef Context)>();
        using (var denied = fixture.CreateFactory(permission: (capability, context) => { asked.Add((capability, context)); return false; }))
        using (var client = denied.CreateClient())
        {
            await AssertErrorAsync(await client.GetAsync(Route(course)), HttpStatusCode.Forbidden, "forbidden");
            await AssertErrorAsync(await SendAsync(client, "PUT", $"/courses/{course}/advising-settings", body),
                HttpStatusCode.Forbidden, "forbidden");
        }
        Assert.Equal(2, asked.Count);
        Assert.All(asked, x => Assert.Equal((CapabilityRules.AdvCapacityManage, ContextRef.ForCourse(course)), x));

        await using var adv = fixture.Database.CreateAdvContext();
        Assert.False(await adv.CourseCapacities.AnyAsync(x => x.CourseId == course)); // reddedilen yazım iz bırakmaz
    }

    [Fact]
    public async Task Settings_are_versioned_validated_and_unknown_courses_are_404()
    {
        var course = await CourseAsync();
        using var factory = fixture.CreateFactory();
        using var client = factory.CreateClient();

        Assert.Equal(new CourseAdvisingSettings(course, null, false, 0),
            await client.GetFromJsonAsync<CourseAdvisingSettings>(Route(course)));   // satır yok: varsayılanlar (K5)

        var created = await client.PutAsJsonAsync(Route(course), new { maxActiveStudents = 2, requiresAdvisorApproval = true, version = 0 });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(new CourseAdvisingSettings(course, 2, true, 1), await created.Content.ReadFromJsonAsync<CourseAdvisingSettings>());

        await AssertErrorAsync(await client.PutAsJsonAsync(Route(course), new { maxActiveStudents = 3, requiresAdvisorApproval = true, version = 0 }),
            HttpStatusCode.Conflict, "version_conflict");
        await AssertErrorAsync(await client.PutAsJsonAsync(Route(course), new { maxActiveStudents = 0, requiresAdvisorApproval = true, version = 1 }),
            HttpStatusCode.UnprocessableEntity, "invalid_capacity");
        await AssertErrorAsync(await client.PutAsJsonAsync(Route(course), new { maxActiveStudents = 3, requiresAdvisorApproval = true, version = -1 }),
            HttpStatusCode.UnprocessableEntity, "validation_failed");
        // Eksik alan "sınırsız" sayılmaz; bilinmeyen alan reddedilir.
        await AssertErrorAsync(await client.PutAsJsonAsync(Route(course), new { requiresAdvisorApproval = true, version = 1 }),
            HttpStatusCode.BadRequest);
        await AssertErrorAsync(await client.PutAsJsonAsync(Route(course), new { maxActiveStudents = 3, requiresAdvisorApproval = true, version = 1, courseId = 9 }),
            HttpStatusCode.BadRequest);

        var unlimited = await client.PutAsJsonAsync(Route(course), new { maxActiveStudents = (int?)null, requiresAdvisorApproval = false, version = 1 });
        Assert.Equal(new CourseAdvisingSettings(course, null, false, 2), await unlimited.Content.ReadFromJsonAsync<CourseAdvisingSettings>());

        await AssertErrorAsync(await client.GetAsync(Route(int.MaxValue)), HttpStatusCode.NotFound);
        await AssertErrorAsync(await client.PutAsJsonAsync(Route(int.MaxValue), new { maxActiveStudents = 1, requiresAdvisorApproval = false, version = 0 }),
            HttpStatusCode.NotFound);
        await using var adv = fixture.Database.CreateAdvContext();
        Assert.False(await adv.CourseCapacities.AnyAsync(x => x.CourseId == int.MaxValue));
    }

    [Fact]
    public async Task Lowering_the_limit_below_active_students_keeps_existing_enrolments_and_blocks_new_ones()
    {
        var course = await CourseAsync();
        await using (var crs = fixture.Database.CreateContext())
        {
            crs.Enrolments.AddRange(
                new CourseEnrolment { CourseId = course, UserId = 81_001, Role = "Student" },
                new CourseEnrolment { CourseId = course, UserId = 81_002, Role = "Student" });
            await crs.SaveChangesAsync();
        }
        var (adv, crsContext, service) = Open();
        await using (adv)
        await using (crsContext)
            Assert.Equal(1, (await service.UpdateAsync(course, new(1, false, 0))).MaxActiveStudents);

        await using var check = fixture.Database.CreateContext();
        Assert.Equal(2, await check.Enrolments.CountAsync(x => x.CourseId == course));          // K2: kimse çıkarılmaz
        await using var advCheck = fixture.Database.CreateAdvContext();
        var snapshot = await new AdvCapacityQuery(advCheck, check).GetAsync(course);
        Assert.True(snapshot!.IsFull);
    }

    // ------------------------------------------------------------- K1 eşzamanlılık

    [Fact]
    public async Task Concurrent_updates_with_the_same_version_have_exactly_one_winner()
    {
        var course = await CourseAsync();
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = Enumerable.Range(1, 6).Select(async i =>
        {
            await start.Task;
            var (adv, crs, service) = Open();
            await using (adv)
            await using (crs)
            {
                try { return (Settings: await service.UpdateAsync(course, new(i, false, 0)), Error: (AppException?)null); }
                catch (AppException ex) { return (Settings: (CourseAdvisingSettings?)null, Error: ex); }
            }
        }).ToArray();
        start.SetResult();
        var results = await Task.WhenAll(attempts).WaitAsync(NoDeadlock);

        var winner = Assert.Single(results, r => r.Settings is not null).Settings!;
        Assert.Equal(1, winner.Version);
        Assert.All(results.Where(r => r.Error is not null), r => Assert.Equal("version_conflict", r.Error!.Code));
        await using var check = fixture.Database.CreateAdvContext();
        var row = await check.CourseCapacities.AsNoTracking().SingleAsync(x => x.CourseId == course);
        Assert.Equal((winner.MaxActiveStudents, 1L), (row.MaxActiveStudents, row.Version));
    }

    [Fact]
    public async Task Update_waits_for_a_running_capacity_gate_and_the_next_gate_reads_the_new_limit()
    {
        var course = await CourseAsync();
        var (setupAdv, setupCrs, setup) = Open();
        await using (setupAdv)
        await using (setupCrs)
            await setup.UpdateAsync(course, new(5, false, 0));

        var entered = new TaskCompletionSource<int?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var gateAdv = fixture.Database.CreateAdvContext();
        await using var gateCrs = fixture.Database.CreateContext();
        var running = new AdvStudentCapacityGate(gateAdv, gateCrs).RunAsync(course, async max =>
        {
            entered.SetResult(max);
            await release.Task;   // otomatik onay ya da danışman onayı komutu bu sınırla çalışıyor
            return 0;
        });
        Assert.Equal(5, await entered.Task.WaitAsync(NoDeadlock));

        var (adv, crs, service) = Open();
        await using (adv)
        await using (crs)
        {
            var update = service.UpdateAsync(course, new(1, true, 1));
            Assert.NotSame(update, await Task.WhenAny(update, Task.Delay(Blocked)));   // kapı bitene kadar bekler
            release.SetResult();
            await running.WaitAsync(NoDeadlock);
            Assert.Equal(new CourseAdvisingSettings(course, 1, true, 2), await update.WaitAsync(NoDeadlock));
        }

        await using var nextAdv = fixture.Database.CreateAdvContext();
        await using var nextCrs = fixture.Database.CreateContext();
        Assert.Equal(1, await new AdvStudentCapacityGate(nextAdv, nextCrs).RunAsync(course, max => Task.FromResult(max)));
    }

    [Fact]
    public async Task Course_deleted_while_waiting_for_the_lock_is_rechecked_and_nothing_is_written()
    {
        var course = await CourseAsync();
        await using var holder = fixture.Database.CreateAdvContext();
        await using (var tx = await holder.Database.BeginTransactionAsync())
        {
            await AdvCourseCapacityLock.AcquireAsync(holder, course, default);

            var (adv, crs, service) = Open();
            await using (adv)
            await using (crs)
            {
                var update = service.UpdateAsync(course, new(3, false, 0));
                Assert.NotSame(update, await Task.WhenAny(update, Task.Delay(Blocked)));
                await using (var deleter = fixture.Database.CreateContext())
                    await deleter.Courses.Where(x => x.Id == course).ExecuteDeleteAsync();
                await tx.CommitAsync();
                await FailsAsync(() => update.WaitAsync(NoDeadlock), 404, "not_found");
            }
        }

        await using var check = fixture.Database.CreateAdvContext();
        Assert.False(await check.CourseCapacities.AnyAsync(x => x.CourseId == course));
    }

    [Fact]
    public async Task Course_with_a_pending_deletion_job_is_treated_as_missing()
    {
        var course = await CourseAsync();
        await using (var crs = fixture.Database.CreateContext())
            await crs.Database.ExecuteSqlAsync($"""
                INSERT INTO crs_course_deletion_jobs ("Id", "CourseId", "State") VALUES ({Guid.NewGuid()}, {course}, 2)
                """);
        var (adv, crsContext, service) = Open();
        await using (adv)
        await using (crsContext)
        {
            await FailsAsync(() => service.GetAsync(course), 404, "not_found");
            await FailsAsync(() => service.UpdateAsync(course, new(3, false, 0)), 404, "not_found");
        }
    }
}
