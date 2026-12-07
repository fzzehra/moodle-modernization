using Microsoft.EntityFrameworkCore;
using Moodle.Application.Abstractions;
using Moodle.Application.Errors;
using Moodle.Domain.Grading;
using Moodle.Infrastructure.Grading;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code). WBS-5 T-GRD-03 kalem bulgusu: <see cref="GrdItemProvisioner"/> ödev kalemini idempotent açar,
/// var olan kalemi ve notları korur, eşzamanlı çağrılarda tek kalem üretir.
/// </summary>
public sealed class GrdItemProvisionerTests(GrdPostgresFixture fixture) : IClassFixture<GrdPostgresFixture>
{
    private static int _nextId = 50_000;
    private static int NextId() => Interlocked.Increment(ref _nextId);

    /// <summary>Yalnızca verilen dersleri tanıyan sahte CRS dizini.</summary>
    private sealed class Courses(params int[] known) : ICourseDirectory
    {
        public Task<CourseInfo?> FindAsync(int courseId, CancellationToken ct = default) =>
            Task.FromResult(known.Contains(courseId)
                ? new CourseInfo(courseId, 1, "Ders", "D" + courseId, true, null, null)
                : null);
    }

    private GrdItemProvisioner Provisioner(GrdDbContext db, params int[] courses) => new(db, new Courses(courses));

    [Fact]
    public async Task Creates_assignment_item_with_defaults_and_is_idempotent()
    {
        var (courseId, assignmentId) = (NextId(), NextId());
        await using var db = fixture.CreateContext();
        var provisioner = Provisioner(db, courseId);

        var first = await provisioner.EnsureAssignmentItemAsync(assignmentId, courseId, "Ödev 1");
        var second = await provisioner.EnsureAssignmentItemAsync(assignmentId, courseId, "Yeni ad");

        Assert.Equal(first, second);
        await using var check = fixture.CreateContext();
        var item = await check.Items.SingleAsync(x => x.AssignmentId == assignmentId);
        Assert.Equal(first, item.Id);
        Assert.Equal(courseId, item.CourseId);
        Assert.Equal(GradeItemType.Assignment, item.Type);
        Assert.Equal("Ödev 1", item.Name);
        Assert.Equal(GrdService.DefaultMinScore, item.MinScore);
        Assert.Equal(GrdService.DefaultMaxScore, item.MaxScore);
        Assert.False(item.Hidden);
        Assert.False(item.Locked);
    }

    [Fact]
    public async Task Long_title_is_truncated_to_column_length()
    {
        var (courseId, assignmentId) = (NextId(), NextId());
        await using var db = fixture.CreateContext();

        await Provisioner(db, courseId).EnsureAssignmentItemAsync(assignmentId, courseId, new string('a', 300));

        await using var check = fixture.CreateContext();
        Assert.Equal(255, (await check.Items.SingleAsync(x => x.AssignmentId == assignmentId)).Name.Length);
    }

    [Fact]
    public async Task Existing_item_and_learner_grades_are_preserved()
    {
        var (courseId, assignmentId) = (NextId(), NextId());
        var lockAt = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        int itemId;
        await using (var seed = fixture.CreateContext())
        {
            var item = new GradeItem
            {
                CourseId = courseId, AssignmentId = assignmentId, Type = GradeItemType.Assignment, Name = "Özel ad",
                MinScore = 10m, MaxScore = 50m, Hidden = true, Locked = true, LockAt = lockAt
            };
            seed.Items.Add(item);
            await seed.SaveChangesAsync();
            itemId = item.Id;
            seed.LearnerGrades.Add(new LearnerGrade
            {
                ItemId = itemId, LearnerId = 7, RawScore = 30m, FinalScore = 42m, Overridden = true,
                UpdatedAt = DateTimeOffset.UtcNow
            });
            await seed.SaveChangesAsync();
        }
        await using var check = fixture.CreateContext();
        var gradeBefore = await check.LearnerGrades.AsNoTracking().SingleAsync(x => x.ItemId == itemId);

        await using var db = fixture.CreateContext();
        Assert.Equal(itemId, await Provisioner(db, courseId).EnsureAssignmentItemAsync(assignmentId, courseId, "Başka ad"));

        var after = await check.Items.AsNoTracking().SingleAsync(x => x.AssignmentId == assignmentId);
        Assert.Equal(("Özel ad", 10m, 50m, true, true, (DateTimeOffset?)lockAt),
            (after.Name, after.MinScore, after.MaxScore, after.Hidden, after.Locked, after.LockAt));
        var gradeAfter = await check.LearnerGrades.AsNoTracking().SingleAsync(x => x.ItemId == itemId);
        Assert.Equivalent(gradeBefore, gradeAfter);
    }

    [Fact]
    public async Task Concurrent_calls_create_a_single_item()
    {
        var (courseId, assignmentId) = (NextId(), NextId());
        const int callers = 10;
        using var start = new Barrier(callers);

        var ids = await Task.WhenAll(Enumerable.Range(0, callers).Select(_ => Task.Run(async () =>
        {
            await using var db = fixture.CreateContext();
            start.SignalAndWait();
            return await Provisioner(db, courseId).EnsureAssignmentItemAsync(assignmentId, courseId, "Ödev");
        })));

        Assert.Single(ids.Distinct());
        await using var check = fixture.CreateContext();
        Assert.Equal(1, await check.Items.CountAsync(x => x.AssignmentId == assignmentId));
    }

    [Fact]
    public async Task Waits_for_the_grd_course_lock()
    {
        var (courseId, assignmentId) = (NextId(), NextId());
        await using var holder = fixture.CreateContext();
        await using var tx = await holder.Database.BeginTransactionAsync();
        await holder.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock({0x41534743},{courseId})");

        await using var db = fixture.CreateContext();
        var call = Provisioner(db, courseId).EnsureAssignmentItemAsync(assignmentId, courseId, "Ödev");
        await Task.Delay(500);
        Assert.False(call.IsCompleted);

        await tx.CommitAsync();
        var id = await call.WaitAsync(TimeSpan.FromSeconds(30));
        await using var check = fixture.CreateContext();
        Assert.Equal(id, (await check.Items.SingleAsync(x => x.AssignmentId == assignmentId)).Id);
    }

    [Theory]
    [InlineData(0, 1, "Ödev", "invalid_assignment")]
    [InlineData(1, 0, "Ödev", "invalid_course")]
    [InlineData(1, 1, " ", "validation_failed")]
    public async Task Invalid_input_is_rejected_with_422(int assignmentId, int courseId, string title, string code)
    {
        await using var db = fixture.CreateContext();
        var error = await Assert.ThrowsAsync<AppException>(() =>
            Provisioner(db, courseId).EnsureAssignmentItemAsync(assignmentId, courseId, title));
        Assert.Equal((422, code), (error.StatusCode, error.Code));
    }

    [Fact]
    public async Task Unknown_course_returns_404_and_writes_nothing()
    {
        var (courseId, assignmentId) = (NextId(), NextId());
        await using var db = fixture.CreateContext();

        var error = await Assert.ThrowsAsync<AppException>(() =>
            Provisioner(db).EnsureAssignmentItemAsync(assignmentId, courseId, "Ödev"));

        Assert.Equal(404, error.StatusCode);
        await using var check = fixture.CreateContext();
        Assert.False(await check.Items.AnyAsync(x => x.AssignmentId == assignmentId));
    }

    [Fact]
    public async Task Item_bound_to_another_course_returns_409_and_is_unchanged()
    {
        var (courseId, otherCourseId, assignmentId) = (NextId(), NextId(), NextId());
        await using var db = fixture.CreateContext();
        var provisioner = Provisioner(db, courseId, otherCourseId);
        var id = await provisioner.EnsureAssignmentItemAsync(assignmentId, courseId, "Ödev");

        var error = await Assert.ThrowsAsync<AppException>(() =>
            provisioner.EnsureAssignmentItemAsync(assignmentId, otherCourseId, "Ödev"));

        Assert.Equal((409, "grade_item_course_mismatch"), (error.StatusCode, error.Code));
        await using var check = fixture.CreateContext();
        var item = await check.Items.SingleAsync(x => x.AssignmentId == assignmentId);
        Assert.Equal((id, courseId), (item.Id, item.CourseId));
    }

    [Fact]
    public async Task Concurrent_calls_with_different_courses_leave_one_item()
    {
        var (courseA, courseB, assignmentId) = (NextId(), NextId(), NextId());
        using var start = new Barrier(2);

        async Task<Exception?> Call(int courseId)
        {
            await using var db = fixture.CreateContext();
            start.SignalAndWait();
            try { await Provisioner(db, courseA, courseB).EnsureAssignmentItemAsync(assignmentId, courseId, "Ödev"); return null; }
            catch (Exception ex) { return ex; }
        }

        var results = await Task.WhenAll(Task.Run(() => Call(courseA)), Task.Run(() => Call(courseB)));

        Assert.Single(results, r => r is null);
        var conflict = Assert.IsType<AppException>(Assert.Single(results, r => r is not null));
        Assert.Equal("grade_item_course_mismatch", conflict.Code);
        await using var check = fixture.CreateContext();
        Assert.Equal(1, await check.Items.CountAsync(x => x.AssignmentId == assignmentId));
    }
}
