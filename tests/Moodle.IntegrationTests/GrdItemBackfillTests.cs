using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.Abstractions;
using Moodle.Application.DataMigration;
using Moodle.Domain.Assignments;
using Moodle.Domain.Courses;
using Moodle.Domain.Grading;
using Moodle.Infrastructure.Courses;
using Moodle.Infrastructure.DataMigration;
using Moodle.Infrastructure.DataMigration.Grd;
using Moodle.Infrastructure.Grading;
using Moodle.Infrastructure.Persistence;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Moodle.IntegrationTests;

/// <summary>Tek PostgreSQL kapsayıcısı; her test ASG, CRS ve GRD şemaları kurulu kendi veritabanını alır.</summary>
public sealed class GrdBackfillPostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();
    private int _next;

    public async Task<string> CreateDatabaseAsync()
    {
        var name = $"grd_backfill_{Interlocked.Increment(ref _next)}";
        await using (var admin = new NpgsqlConnection(_container.GetConnectionString()))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
            await create.ExecuteNonQueryAsync();
        }
        var connection = new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name }.ConnectionString;
        await using (var asg = Contexts.Asg(connection)) await asg.Database.MigrateAsync();
        await using (var crs = Contexts.Crs(connection)) await crs.Database.MigrateAsync();
        await using (var grd = Contexts.Grd(connection)) await grd.Database.MigrateAsync();
        return connection;
    }

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

file static class Contexts
{
    public static MoodleDbContext Asg(string c) => new(new DbContextOptionsBuilder<MoodleDbContext>().UseNpgsql(c).Options);
    public static CrsDbContext Crs(string c) => new(new DbContextOptionsBuilder<CrsDbContext>().UseNpgsql(c).Options);
    public static GrdDbContext Grd(string c) => new(new DbContextOptionsBuilder<GrdDbContext>().UseNpgsql(c).Options);
}

/// <summary>
/// YZ destekli (Claude Code). WBS-5 T-GRD-03: <see cref="GrdItemBackfill"/> eksik ödev kalemlerini
/// <see cref="GrdItemProvisioner"/> üzerinden açar; var olan kalemlere, notlara ve sınırlara dokunmaz; tekrar
/// çalıştırıldığında kayıt üretmez. <see cref="IAssignmentQuery.ListAsync"/> gerçek ASG deposu üzerinden sınanır.
/// </summary>
public sealed class GrdItemBackfillTests(GrdBackfillPostgresFixture fixture) : IClassFixture<GrdBackfillPostgresFixture>
{
    private static async Task<int> CourseAsync(string c)
    {
        await using var crs = Contexts.Crs(c);
        var category = new CourseCategory { Name = "GRD backfill " + Guid.NewGuid() };
        crs.Categories.Add(category);
        await crs.SaveChangesAsync();
        var course = new Course { CategoryId = category.Id, FullName = "Backfill dersi", ShortName = "GB-" + Guid.NewGuid().ToString("N")[..12] };
        crs.Courses.Add(course);
        await crs.SaveChangesAsync();
        return course.Id;
    }

    private static async Task<int[]> AssignmentsAsync(string c, int courseId, params string[] titles)
    {
        await using var asg = Contexts.Asg(c);
        var rows = titles.Select(t => new Assignment { CourseId = courseId, SectionId = 1, Title = t }).ToArray();
        asg.Assignments.AddRange(rows);
        await asg.SaveChangesAsync();
        return rows.Select(a => a.Id).ToArray();
    }

    /// <summary>Uygulamadaki gerçek bağımlılıklarla (ASG deposu, CRS dizini, GRD sağlayıcısı) kurulan backfill.</summary>
    private static (GrdItemBackfill Backfill, IAsyncDisposable Scope) Create(string c)
    {
        var services = new ServiceCollection().AddGrdItemBackfillMigration(c).BuildServiceProvider();
        var scope = services.CreateAsyncScope();
        return (scope.ServiceProvider.GetRequiredService<GrdItemBackfill>(), new Disposer(scope, services));
    }

    private sealed class Disposer(AsyncServiceScope scope, ServiceProvider services) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() { await scope.DisposeAsync(); await services.DisposeAsync(); }
    }

    private static async Task<GradeItem[]> ItemsAsync(string c)
    {
        await using var grd = Contexts.Grd(c);
        return await grd.Items.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync();
    }

    [Fact]
    public async Task List_returns_assignments_of_all_courses_in_id_order_with_keyset_paging()
    {
        var c = await fixture.CreateDatabaseAsync();
        var (courseA, courseB) = (await CourseAsync(c), await CourseAsync(c));
        var a = await AssignmentsAsync(c, courseA, "A1", "A2");
        var b = await AssignmentsAsync(c, courseB, "B1");
        var all = a.Concat(b).Order().ToArray();
        await using var asg = Contexts.Asg(c);
        IAssignmentQuery query = new AssignmentQuery(new AssignmentStore(asg));

        var first = await query.ListAsync(0, 2);
        var second = await query.ListAsync(first[^1].Id, 2);

        Assert.Equal(all[..2], first.Select(x => x.Id));
        Assert.Equal(all[2..], second.Select(x => x.Id));
        Assert.Empty(await query.ListAsync(all[^1], 2));
        var b1 = Assert.Single(second, x => x.Id == b[0]);
        Assert.Equal((courseB, "B1"), (b1.CourseId, b1.Title));
    }

    [Fact]
    public async Task Creates_missing_items_with_defaults_and_second_run_writes_nothing()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        var ids = await AssignmentsAsync(c, courseId, "Ödev 1", "Ödev 2", "Ödev 3", "Ödev 4", "Ödev 5");
        var (backfill, scope) = Create(c);
        await using var _ = scope;

        var first = await backfill.RunAsync(batchSize: 2);
        var afterFirst = await ItemsAsync(c);
        var second = await backfill.RunAsync(batchSize: 2);

        Assert.Equal((5, 0, 5, 5), (first.Scanned, first.AlreadyPresent, first.Missing, first.Created));
        Assert.Empty(first.Failures);
        Assert.Equal((5, 5, 0, 0), (second.Scanned, second.AlreadyPresent, second.Missing, second.Created));
        Assert.Equivalent(afterFirst, await ItemsAsync(c), strict: true);
        Assert.Equal(ids, afterFirst.Select(x => x.AssignmentId!.Value).Order());
        Assert.All(afterFirst, item =>
        {
            Assert.Equal((courseId, GradeItemType.Assignment, GrdService.DefaultMinScore, GrdService.DefaultMaxScore),
                (item.CourseId, item.Type, item.MinScore, item.MaxScore));
            Assert.Equal("Ödev " + (Array.IndexOf(ids, item.AssignmentId!.Value) + 1), item.Name);
            Assert.False(item.Hidden);
            Assert.False(item.Locked);
        });
    }

    [Fact]
    public async Task Existing_items_limits_grades_and_metadata_are_not_changed()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        var (graded, missing) = (await AssignmentsAsync(c, courseId, "Notlu ödev"), await AssignmentsAsync(c, courseId, "Kalemsiz"));
        var lockAt = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await using (var grd = Contexts.Grd(c))
        {
            var item = new GradeItem
            {
                CourseId = courseId, AssignmentId = graded[0], Type = GradeItemType.Assignment, Name = "Elle verilen ad",
                MinScore = 5m, MaxScore = 40m, Hidden = true, Locked = true, LockAt = lockAt
            };
            grd.Items.Add(item);
            await grd.SaveChangesAsync();
            grd.LearnerGrades.Add(new LearnerGrade
            {
                ItemId = item.Id, LearnerId = 7, RawScore = 30m, FinalScore = 35m, Overridden = true,
                UpdatedAt = DateTimeOffset.UtcNow
            });
            grd.AssignmentGrades.Add(new AssignmentGrade
            {
                AssignmentId = graded[0], LearnerId = 7, Attempt = 0, GraderId = 2, Score = 30m, Feedback = "İyi", GradedAt = DateTimeOffset.UtcNow
            });
            await grd.SaveChangesAsync();
        }
        async Task<object> SnapshotAsync()
        {
            await using var grd = Contexts.Grd(c);
            return new
            {
                Item = await grd.Items.AsNoTracking().SingleAsync(x => x.AssignmentId == graded[0]),
                Learner = await grd.LearnerGrades.AsNoTracking().ToArrayAsync(),
                Assessments = await grd.AssignmentGrades.AsNoTracking().ToArrayAsync(),
                // xmin: satır yeniden yazılırsa değişir (aynı değerle UPDATE dahil).
                Versions = await grd.Database.SqlQuery<string>(
                    $"SELECT xmin::text AS \"Value\" FROM grd_items WHERE \"AssignmentId\" = {graded[0]}").ToArrayAsync(),
            };
        }
        var before = await SnapshotAsync();
        var (backfill, scope) = Create(c);
        await using var _ = scope;

        var result = await backfill.RunAsync();

        Assert.Equal((2, 1, 1, 1), (result.Scanned, result.AlreadyPresent, result.Missing, result.Created));
        Assert.Equivalent(before, await SnapshotAsync(), strict: true);
        Assert.Contains(await ItemsAsync(c), x => x.AssignmentId == missing[0]);
    }

    [Fact]
    public async Task Dry_run_reports_missing_items_and_writes_nothing()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        await AssignmentsAsync(c, courseId, "Ödev 1", "Ödev 2");
        var (backfill, scope) = Create(c);
        await using var _ = scope;

        var result = await backfill.RunAsync(dryRun: true);

        // Dry-run'da Created açılacak kalem sayısıdır; gerçek çalıştırma aynı veride aynı sayıyı verir.
        Assert.Equal((2, 0, 2, 2, 0), (result.Scanned, result.AlreadyPresent, result.Missing, result.Created, result.CreatedConcurrently));
        Assert.Empty(result.Failures);
        Assert.Empty(await ItemsAsync(c));
    }

    [Fact]
    public async Task Failures_are_reported_without_stopping_and_rerun_completes_the_rest()
    {
        var c = await fixture.CreateDatabaseAsync();
        var (courseId, otherCourseId) = (await CourseAsync(c), await CourseAsync(c));
        var orphan = await AssignmentsAsync(c, 999_999, "Dersi yok");
        var mismatched = await AssignmentsAsync(c, courseId, "Başka derse bağlı");
        var ok = await AssignmentsAsync(c, courseId, "Sorunsuz");
        await using (var grd = Contexts.Grd(c))
        {
            grd.Items.Add(new GradeItem
            {
                CourseId = otherCourseId, AssignmentId = mismatched[0], Type = GradeItemType.Assignment, Name = "Yanlış ders",
                MinScore = 0m, MaxScore = 100m
            });
            await grd.SaveChangesAsync();
        }
        var (backfill, scope) = Create(c);
        await using var _ = scope;

        var first = await backfill.RunAsync();
        var second = await backfill.RunAsync();

        Assert.Equal((3, 0, 2, 1), (first.Scanned, first.AlreadyPresent, first.Missing, first.Created));
        Assert.Equal(
            [new GradeItemBackfillFailure(orphan[0], 999_999, "not_found"),
             new GradeItemBackfillFailure(mismatched[0], courseId, "grade_item_course_mismatch")],
            first.Failures.OrderBy(f => f.AssignmentId));
        Assert.Equal((3, 1, 1, 0, 2), (second.Scanned, second.AlreadyPresent, second.Missing, second.Created, second.Failures.Count));
        var items = await ItemsAsync(c);
        Assert.Equal(2, items.Length);
        Assert.Equal(otherCourseId, items.Single(x => x.AssignmentId == mismatched[0]).CourseId);
        Assert.Contains(items, x => x.AssignmentId == ok[0]);
        Assert.DoesNotContain(items, x => x.AssignmentId == orphan[0]);
    }

    [Fact]
    public async Task Concurrent_runs_create_one_item_per_assignment()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        var ids = await AssignmentsAsync(c, courseId, Enumerable.Range(1, 20).Select(i => $"Ödev {i}").ToArray());
        using var start = new Barrier(3);

        var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Task.Run(async () =>
        {
            var (backfill, scope) = Create(c);
            await using var __ = scope;
            start.SignalAndWait();
            return await backfill.RunAsync(batchSize: 3);
        })));

        Assert.All(results, r => Assert.Empty(r.Failures));
        var items = await ItemsAsync(c);
        Assert.Equal(ids, items.Select(x => x.AssignmentId!.Value).Order());
        Assert.Equal(20, items.Length);
        // Her kalemi tek bir çalışma "açtım" der; diğerleri eşzamanlı açılmış sayar, açılmış gibi raporlamaz.
        Assert.Equal(20, results.Sum(r => r.Created));
        Assert.All(results, r => Assert.Equal(r.Missing, r.Created + r.CreatedConcurrently));
    }

    /// <summary>GRD ders kilidini tutan ayrı bir bağlantı (not girişi ya da ders silme temizliği yerine).</summary>
    private static async Task<(GrdDbContext Db, IDbContextTransaction Tx)> HoldCourseLockAsync(string c, int courseId)
    {
        var db = Contexts.Grd(c);
        var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({0x41534743},{courseId})");
        return (db, tx);
    }

    [Fact]
    public async Task Item_created_by_a_grade_entry_during_the_lock_wait_is_not_counted_as_created()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        var ids = await AssignmentsAsync(c, courseId, "Ödev");
        var (backfill, scope) = Create(c);
        await using var _ = scope;
        var (holder, tx) = await HoldCourseLockAsync(c, courseId);
        await using var __ = holder;

        var run = backfill.RunAsync();
        await Task.Delay(500);
        Assert.False(run.IsCompleted);
        // İlk not girişi kalemi aynı kilit altında açar (GrdService.SaveAssignmentGradeAsync).
        holder.Items.Add(new GradeItem
        {
            CourseId = courseId, AssignmentId = ids[0], Type = GradeItemType.Assignment, Name = "Not girişinden",
            MinScore = 0m, MaxScore = 100m
        });
        await holder.SaveChangesAsync();
        await tx.CommitAsync();
        var result = await run.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal((1, 0, 1, 0, 1), (result.Scanned, result.AlreadyPresent, result.Missing, result.Created, result.CreatedConcurrently));
        Assert.Empty(result.Failures);
        Assert.Equal("Not girişinden", Assert.Single(await ItemsAsync(c)).Name);
    }

    [Fact]
    public async Task Course_deleted_during_the_lock_wait_gets_no_orphan_item()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        var ids = await AssignmentsAsync(c, courseId, "Ödev");
        var (backfill, scope) = Create(c);
        await using var _ = scope;
        // Dry-run dersi CRS okuma önbelleğine alır; silme sonrası bayat kayıt kullanılmamalı.
        Assert.Equal(1, (await backfill.RunAsync(dryRun: true)).Created);
        var (holder, tx) = await HoldCourseLockAsync(c, courseId);
        await using var __ = holder;

        var run = backfill.RunAsync();
        await Task.Delay(500);
        Assert.False(run.IsCompleted);
        await using (var crs = Contexts.Crs(c)) await new CrsService(crs).DeleteCourseAsync(courseId);
        await tx.DisposeAsync();                                   // kilidi bırakır (geri alma; kilit sahibi yazmadı)
        var result = await run.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal((1, 0, 1, 0, 0), (result.Scanned, result.AlreadyPresent, result.Missing, result.Created, result.CreatedConcurrently));
        Assert.Equal(new GradeItemBackfillFailure(ids[0], courseId, "not_found"), Assert.Single(result.Failures));
        Assert.Empty(await ItemsAsync(c));
    }

    private sealed class FailingStep(string name) : IMigrationStep
    {
        public string Name => name;
        public IReadOnlyList<string> DependsOn { get; } = [];
        public Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct) =>
            Task.FromResult(MigrationStepResult.Empty with { Errors = ["aktarım başarısız"] });
    }

    private sealed class PassingStep(string name) : IMigrationStep
    {
        public string Name => name;
        public IReadOnlyList<string> DependsOn { get; } = [];
        public Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct) =>
            Task.FromResult(MigrationStepResult.Empty);
    }

    private static async Task<MigrationReport> RunStepsAsync(string c, bool dryRun, IMigrationStep? upstream, params string[] dependsOn)
    {
        var services = new ServiceCollection();
        if (upstream is not null) services.AddSingleton(upstream);
        services.AddGrdItemBackfillMigration(c, dependsOn);
        await using var provider = services.BuildServiceProvider();
        await using var source = new NpgsqlConnection(c);
        await using var dataSource = NpgsqlDataSource.Create(c);
        var map = new NpgsqlIdMap(dataSource);
        await map.EnsureCreatedAsync(default);
        var runner = new MigrationRunner(provider.GetServices<IMigrationStep>());
        return await runner.RunAsync(new MigrationContext(source, map, dryRun, provider), default);
    }

    [Fact]
    public async Task Migration_step_runs_standalone_and_reports_counts()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        await AssignmentsAsync(c, courseId, "Ödev 1", "Ödev 2");

        var dry = await RunStepsAsync(c, dryRun: true, upstream: null);
        Assert.Empty(await ItemsAsync(c));
        var real = await RunStepsAsync(c, dryRun: false, upstream: null);
        var again = await RunStepsAsync(c, dryRun: false, upstream: null);

        var d = Assert.Single(dry.Steps);
        Assert.Equal((GrdItemBackfillStep.StepName, MigrationStepStatus.Succeeded, 2, 2, 0), (d.Name, d.Status, d.Result.SourceCount, d.Result.Inserted, d.Result.Skipped));
        var r = Assert.Single(real.Steps);
        Assert.Equal((MigrationStepStatus.Succeeded, 2, 2, 0), (r.Status, r.Result.SourceCount, r.Result.Inserted, r.Result.Skipped));
        var a = Assert.Single(again.Steps);
        Assert.Equal((MigrationStepStatus.Succeeded, 2, 0, 2), (a.Status, a.Result.SourceCount, a.Result.Inserted, a.Result.Skipped));
        Assert.Equal(2, (await ItemsAsync(c)).Length);
    }

    [Fact]
    public async Task Migration_step_runs_after_a_successful_import_and_is_skipped_after_a_failed_one()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        await AssignmentsAsync(c, courseId, "Ödev 1");

        var failed = await RunStepsAsync(c, false, new FailingStep("asg.grd_file"), "asg.grd_file");
        Assert.Equal(MigrationStepStatus.SkippedDependency, failed.Steps.Single(s => s.Name == GrdItemBackfillStep.StepName).Status);
        Assert.Empty(await ItemsAsync(c));

        var passed = await RunStepsAsync(c, false, new PassingStep("asg.grd_file"), "asg.grd_file");
        Assert.Equal(["asg.grd_file", GrdItemBackfillStep.StepName], passed.Steps.Select(s => s.Name));
        Assert.Equal(MigrationStepStatus.Succeeded, passed.Steps[^1].Status);
        Assert.Single(await ItemsAsync(c));
    }

    [Fact]
    public async Task Dry_run_step_reports_the_same_counts_errors_and_status_as_the_real_run()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        await AssignmentsAsync(c, 999_999, "Dersi yok");
        await AssignmentsAsync(c, courseId, "Sorunsuz");

        var dry = Assert.Single((await RunStepsAsync(c, dryRun: true, upstream: null)).Steps);
        Assert.Empty(await ItemsAsync(c));
        var real = Assert.Single((await RunStepsAsync(c, dryRun: false, upstream: null)).Steps);

        Assert.Equal((MigrationStepStatus.Failed, 2, 1, 0), (dry.Status, dry.Result.SourceCount, dry.Result.Inserted, dry.Result.Skipped));
        Assert.Equal((dry.Status, dry.Result.SourceCount, dry.Result.Inserted, dry.Result.Skipped),
            (real.Status, real.Result.SourceCount, real.Result.Inserted, real.Result.Skipped));
        Assert.Equal(dry.Result.Errors, real.Result.Errors);
    }

    [Fact]
    public async Task Migration_step_fails_with_per_assignment_errors_but_keeps_created_items()
    {
        var c = await fixture.CreateDatabaseAsync();
        var courseId = await CourseAsync(c);
        var orphan = await AssignmentsAsync(c, 999_999, "Dersi yok");
        await AssignmentsAsync(c, courseId, "Sorunsuz");

        var report = await RunStepsAsync(c, dryRun: false, upstream: null);

        var step = Assert.Single(report.Steps);
        Assert.Equal((MigrationStepStatus.Failed, 1), (step.Status, step.Result.Inserted));
        Assert.Contains($"Ödev #{orphan[0]}", Assert.Single(step.Result.Errors));
        Assert.Single(await ItemsAsync(c));
    }
}
