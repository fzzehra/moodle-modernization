using Microsoft.EntityFrameworkCore;
using Moodle.Application.Courses;
using Moodle.Application.Errors;
using Moodle.Domain.Assignments;
using Moodle.Domain.Courses;
using Moodle.Domain.Grading;
using Moodle.Infrastructure.Courses;
using Moodle.Infrastructure.Grading;
using Moodle.Infrastructure.Persistence;
using Npgsql;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code). T-GRD-03 ASG–GRD ortak transaction: <see cref="AssignmentStore.AddAsync"/> yeni ödevin not
/// kalemini <see cref="GrdItemProvisioner"/> ile aynı fiziksel bağlantı ve transaction'da açar. Kalem açılamazsa ödev de
/// geri alınır; ASG yazma çiti ile GRD ders kilidi aynı ('ASGC', ders) kilit olduğundan ayrı bağlantıda beklenmez.
/// Gerçek PostgreSQL; CRS dizini gerçek <see cref="CrsService"/>'tir.
/// </summary>
public sealed class AsgGrdCreateTransactionTests(GrdBackfillPostgresFixture fixture) : IClassFixture<GrdBackfillPostgresFixture>
{
    private const int CourseLock = 0x41534743;

    private static MoodleDbContext Asg(string c) => new(new DbContextOptionsBuilder<MoodleDbContext>().UseNpgsql(c).Options);
    private static CrsDbContext Crs(string c) => new(new DbContextOptionsBuilder<CrsDbContext>().UseNpgsql(c).Options);
    private static GrdDbContext Grd(string c) => new(new DbContextOptionsBuilder<GrdDbContext>().UseNpgsql(c).Options);

    /// <summary>Uygulamadaki gibi kurulmuş depo: ASG bağlamı, GRD bağlamı ve gerçek CRS dizini; hepsi kendi bağlantısıyla.</summary>
    private sealed class Writer : IAsyncDisposable
    {
        private readonly MoodleDbContext asg;
        private readonly GrdDbContext grd;
        private readonly CrsDbContext crs;

        public Writer(string asgConnection, string grdConnection)
            : this(asgConnection, new DbContextOptionsBuilder<GrdDbContext>().UseNpgsql(grdConnection).Options) { }

        public Writer(string asgConnection, DbContextOptions<GrdDbContext> grdOptions)
        {
            asg = Asg(asgConnection);
            grd = new GrdDbContext(grdOptions);
            crs = Crs(asgConnection);
            Store = new AssignmentStore(asg, null, new GrdItemProvisioner(grd, new CrsService(crs)));
        }

        public AssignmentStore Store { get; }
        public MoodleDbContext AsgDb => asg;

        public async ValueTask DisposeAsync()
        {
            await asg.DisposeAsync();
            await grd.DisposeAsync();
            await crs.DisposeAsync();
        }
    }

    private static async Task<int> CourseAsync(string c)
    {
        await using var crs = Crs(c);
        var category = new CourseCategory { Name = "ASG-GRD " + Guid.NewGuid() };
        crs.Categories.Add(category);
        await crs.SaveChangesAsync();
        var course = new Course { CategoryId = category.Id, FullName = "Ortak transaction", ShortName = "AG-" + Guid.NewGuid().ToString("N")[..12] };
        crs.Courses.Add(course);
        await crs.SaveChangesAsync();
        return course.Id;
    }

    private static Assignment NewAssignment(int courseId, string title = "Ödev") =>
        new() { CourseId = courseId, SectionId = 1, Title = title };

    private static async Task<(Assignment[] Assignments, GradeItem[] Items)> RowsAsync(string c)
    {
        await using var asg = Asg(c);
        await using var grd = Grd(c);
        return (await asg.Assignments.AsNoTracking().OrderBy(a => a.Id).ToArrayAsync(),
            await grd.Items.AsNoTracking().OrderBy(i => i.Id).ToArrayAsync());
    }

    private static async Task<(GrdDbContext Db, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction Tx)> HoldCourseLockAsync(string c, int courseId)
    {
        var db = Grd(c);
        var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({CourseLock},{courseId})");
        return (db, tx);
    }

    [Fact]
    public async Task Create_commits_the_assignment_and_its_grade_item_together()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        await using var writer = new Writer(c, c);
        var assignment = NewAssignment(courseId, "Proje raporu");

        await writer.Store.AddAsync(assignment, default);

        var (assignments, items) = await RowsAsync(c);
        Assert.Equal(assignment.Id, Assert.Single(assignments).Id);
        var item = Assert.Single(items);
        Assert.Equal((assignment.Id, courseId, GradeItemType.Assignment, "Proje raporu", GrdService.DefaultMinScore, GrdService.DefaultMaxScore, false, false),
            (item.AssignmentId, item.CourseId, item.Type, item.Name, item.MinScore, item.MaxScore, item.Hidden, item.Locked));
    }

    [Fact]
    public async Task Grade_item_lives_in_the_callers_transaction_and_rolls_back_with_it()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        await using var writer = new Writer(c, c);
        await using (var outer = await writer.AsgDb.Database.BeginTransactionAsync())
        {
            await writer.Store.AddAsync(NewAssignment(courseId), default);
            // Commit edilmeden başka bağlantıdan görünmez: kalem ayrı bir transaction'da commit edilmemiştir.
            var (pendingAssignments, pendingItems) = await RowsAsync(c);
            Assert.Equal((0, 0), (pendingAssignments.Length, pendingItems.Length));
            await outer.RollbackAsync();
        }

        var (assignments, items) = await RowsAsync(c);
        Assert.Empty(assignments);
        Assert.Empty(items);
    }

    [Fact]
    public async Task Grd_failure_rolls_back_the_assignment()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        await using (var crs = Crs(c)) await new CrsService(crs).DeleteCourseAsync(courseId);   // CRS'de yok, ASG çiti henüz işaretlemedi
        await using var writer = new Writer(c, c);

        var error = await Assert.ThrowsAsync<AppException>(() => writer.Store.AddAsync(NewAssignment(courseId), default));

        Assert.Equal(404, error.StatusCode);
        var (assignments, items) = await RowsAsync(c);
        Assert.Empty(assignments);
        Assert.Empty(items);
    }

    [Fact]
    public async Task Mismatched_grd_database_is_rejected_with_503_without_leaking_the_connection_and_writes_nothing()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        var asg = new NpgsqlConnectionStringBuilder(c);
        var other = new NpgsqlConnectionStringBuilder(c) { Database = asg.Database + "_grd_elsewhere" };
        await using var writer = new Writer(c, other.ConnectionString);

        var error = await Assert.ThrowsAsync<AppException>(() => writer.Store.AddAsync(NewAssignment(courseId), default));

        Assert.Equal((503, "grade_item_transaction_unavailable"), (error.StatusCode, error.Code));
        foreach (var secret in new[] { asg.Host!, asg.Database!, other.Database!, asg.Username!, asg.Password!, c, other.ConnectionString })
            Assert.DoesNotContain(secret, error.Message, StringComparison.OrdinalIgnoreCase);
        var (assignments, items) = await RowsAsync(c);
        Assert.Empty(assignments);
        Assert.Empty(items);
    }

    [Fact]
    public async Task Unconfigured_grd_connection_is_rejected_with_503_and_writes_nothing()
    {
        // GrdDatabaseConfiguration.Configure (S2068, #146) ortam değişkeni yoksa bağlantı dizesiz UseNpgsql() kaydeder.
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        await using var writer = new Writer(c, new DbContextOptionsBuilder<GrdDbContext>().UseNpgsql().Options);

        var error = await Assert.ThrowsAsync<AppException>(() => writer.Store.AddAsync(NewAssignment(courseId), default));

        Assert.Equal((503, "grade_item_transaction_unavailable"), (error.StatusCode, error.Code));
        var (assignments, items) = await RowsAsync(c);
        Assert.Empty(assignments);
        Assert.Empty(items);
    }

    [Theory]
    [InlineData("Host")]
    [InlineData("Port")]
    [InlineData("Username")]
    public async Task Any_differing_connection_identity_field_is_rejected(string field)
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        var other = new NpgsqlConnectionStringBuilder(c);
        switch (field)
        {
            case "Host": other.Host = "grd-elsewhere.invalid"; break;
            case "Port": other.Port += 1; break;
            default: other.Username += "_other"; break;
        }
        await using var writer = new Writer(c, other.ConnectionString);

        var error = await Assert.ThrowsAsync<AppException>(() => writer.Store.AddAsync(NewAssignment(courseId), default));

        Assert.Equal("grade_item_transaction_unavailable", error.Code);
        Assert.Empty((await RowsAsync(c)).Assignments);
    }

    [Fact]
    public async Task Create_waits_for_a_course_lock_held_elsewhere_and_then_completes()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        await using var writer = new Writer(c, c);
        var (holder, tx) = await HoldCourseLockAsync(c, courseId);
        await using var _ = holder;

        var create = writer.Store.AddAsync(NewAssignment(courseId), default);
        await Task.Delay(500);
        Assert.False(create.IsCompleted);
        await tx.CommitAsync();
        await create.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Single((await RowsAsync(c)).Items);
    }

    [Fact]
    public async Task Concurrent_creates_grade_entries_and_backfills_neither_deadlock_nor_duplicate_items()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        // Kalemi olmayan eski ödevler: backfill ve "ilk not girişi" (provisioner) bunlar için yarışır.
        int[] legacy;
        await using (var asg = Asg(c))
        {
            var rows = Enumerable.Range(1, 5).Select(i => NewAssignment(courseId, $"Eski {i}")).ToArray();
            asg.Assignments.AddRange(rows);
            await asg.SaveChangesAsync();
            legacy = rows.Select(a => a.Id).ToArray();
        }
        using var start = new Barrier(12);

        var creates = Enumerable.Range(0, 6).Select(i => Task.Run(async () =>
        {
            await using var writer = new Writer(c, c);
            start.SignalAndWait();
            await writer.Store.AddAsync(NewAssignment(courseId, $"Yeni {i}"), default);
        }));
        var gradeEntries = Enumerable.Range(0, 3).Select(_ => Task.Run(async () =>
        {
            await using var grd = Grd(c);
            await using var crs = Crs(c);
            var provisioner = new GrdItemProvisioner(grd, new CrsService(crs));
            start.SignalAndWait();
            foreach (var id in legacy) await provisioner.EnsureAssignmentItemAsync(id, courseId, "Not girişi");
        }));
        var backfills = Enumerable.Range(0, 3).Select(_ => Task.Run(async () =>
        {
            await using var grd = Grd(c);
            await using var asg = Asg(c);
            await using var crs = Crs(c);
            var backfill = new GrdItemBackfill(grd, new AssignmentQuery(new AssignmentStore(asg)),
                new GrdItemProvisioner(grd, new CrsService(crs)));
            start.SignalAndWait();
            Assert.Empty((await backfill.RunAsync(batchSize: 2)).Failures);
        }));

        await Task.WhenAll(creates.Concat(gradeEntries).Concat(backfills)).WaitAsync(TimeSpan.FromSeconds(90));

        var (assignments, items) = await RowsAsync(c);
        Assert.Equal(11, assignments.Length);
        Assert.Equal(assignments.Select(a => a.Id), items.Select(i => i.AssignmentId!.Value).Order());
        Assert.All(items, i => Assert.Equal(courseId, i.CourseId));
    }

    [Fact]
    public async Task Course_deleted_while_create_waits_for_the_lock_leaves_no_assignment_and_no_item()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        await using var writer = new Writer(c, c);
        var (holder, tx) = await HoldCourseLockAsync(c, courseId);   // ör. GRD ders silme temizliği kilidi tutuyor
        await using var _ = holder;

        var create = writer.Store.AddAsync(NewAssignment(courseId), default);
        await Task.Delay(500);
        Assert.False(create.IsCompleted);
        await using (var crs = Crs(c)) await new CrsService(crs).DeleteCourseAsync(courseId);
        await tx.DisposeAsync();

        var error = await Assert.ThrowsAsync<AppException>(() => create.WaitAsync(TimeSpan.FromSeconds(30)));
        Assert.Equal(404, error.StatusCode);
        var (assignments, items) = await RowsAsync(c);
        Assert.Empty(assignments);
        Assert.Empty(items);
    }

    [Fact]
    public async Task Item_created_before_course_deletion_is_removed_by_the_grd_cleanup()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        await using (var writer = new Writer(c, c)) await writer.Store.AddAsync(NewAssignment(courseId), default);
        Assert.Single((await RowsAsync(c)).Items);

        await using (var crs = Crs(c)) await new CrsService(crs).DeleteCourseAsync(courseId);
        await using (var grd = Grd(c))
        await using (var asg = Asg(c))
            await new GrdCourseDeletedExtension(grd, asg).HandleAsync(
                new CrsChangeEvent(1, "course.deleted", courseId, null, null, DateTimeOffset.UtcNow, 1, []));

        Assert.Empty((await RowsAsync(c)).Items);
    }

    [Fact]
    public async Task Existing_items_grades_and_backfill_are_unchanged_by_a_new_assignment()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        int existingAssignment;
        await using (var asg = Asg(c))
        {
            var a = NewAssignment(courseId, "Notlu");
            asg.Assignments.Add(a);
            await asg.SaveChangesAsync();
            existingAssignment = a.Id;
        }
        await using (var grd = Grd(c))
        {
            var item = new GradeItem
            {
                CourseId = courseId, AssignmentId = existingAssignment, Type = GradeItemType.Assignment, Name = "Elle verilen ad",
                MinScore = 5m, MaxScore = 40m, Hidden = true, Locked = true, LockAt = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero)
            };
            grd.Items.Add(item);
            await grd.SaveChangesAsync();
            grd.LearnerGrades.Add(new LearnerGrade { ItemId = item.Id, LearnerId = 7, RawScore = 30m, FinalScore = 35m, Overridden = true, UpdatedAt = DateTimeOffset.UtcNow });
            grd.AssignmentGrades.Add(new AssignmentGrade { AssignmentId = existingAssignment, LearnerId = 7, Attempt = 0, GraderId = 2, Score = 30m, Feedback = "İyi", GradedAt = DateTimeOffset.UtcNow });
            await grd.SaveChangesAsync();
        }
        async Task<object> SnapshotAsync()
        {
            await using var grd = Grd(c);
            return new
            {
                Item = await grd.Items.AsNoTracking().SingleAsync(x => x.AssignmentId == existingAssignment),
                Learner = await grd.LearnerGrades.AsNoTracking().ToArrayAsync(),
                Assessments = await grd.AssignmentGrades.AsNoTracking().ToArrayAsync(),
                Versions = await grd.Database.SqlQuery<string>(
                    $"SELECT xmin::text AS \"Value\" FROM grd_items WHERE \"AssignmentId\" = {existingAssignment}").ToArrayAsync(),
            };
        }
        var before = await SnapshotAsync();

        await using (var writer = new Writer(c, c)) await writer.Store.AddAsync(NewAssignment(courseId, "Yeni"), default);
        GradeItemBackfillResult backfill;
        await using (var grd = Grd(c))
        await using (var asg = Asg(c))
        await using (var crs = Crs(c))
            backfill = await new GrdItemBackfill(grd, new AssignmentQuery(new AssignmentStore(asg)), new GrdItemProvisioner(grd, new CrsService(crs))).RunAsync();

        Assert.Equivalent(before, await SnapshotAsync(), strict: true);
        Assert.Equal((2, 2, 0, 0, 0), (backfill.Scanned, backfill.AlreadyPresent, backfill.Missing, backfill.Created, backfill.CreatedConcurrently));
        Assert.Equal(2, (await RowsAsync(c)).Items.Length);
    }
}
