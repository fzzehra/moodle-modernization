using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.DataMigration;
using Moodle.Infrastructure.DataMigration.Adv;
using Npgsql;

namespace Moodle.IntegrationTests;

public sealed class CourseCompletionsMigrationTests(AdvPostgresFixture fixture) : IClassFixture<AdvPostgresFixture>
{
    [Fact]
    public async Task Runner_imports_using_mapped_references_and_preserves_ids_across_retries()
    {
        await using var database = fixture.CreateContext();
        var connection = database.Database.GetConnectionString()!;
        await using var source = await OpenSourceAsync(connection, """
            INSERT INTO m_course_completions VALUES
                (4000, 6, 2, 1700000000),
                (4001, 6, 3, NULL),
                (4002, 6, 4, 0),
                (4003, 7, 5, 1700000000),
                (4004, 8, 2, 1700000000);
            """);
        await using var dataSource = NpgsqlDataSource.Create(connection);
        var map = new NpgsqlIdMap(dataSource);
        await map.EnsureCreatedAsync(default);
        await using var services = Services(connection);
        var completion = new CourseCompletionsStep();
        Assert.Throws<MigrationPlanException>(() => new MigrationRunner([completion]).Plan());
        var runner = new MigrationRunner([
            completion,
            new MappingStep("crs.courses", (2, 102)),
            new MappingStep("auth.users", (6, 106), (8, 108))
        ]);
        // Missing parent mappings should be visible as losses, even if raw IDs happen to fit the target type.
        var dryRun = await runner.RunAsync(new(source, new DryRunIdMap(map), true, services), default);
        var preview = Assert.Single(dryRun.Steps, step => step.Name == completion.Name).Result;
        Assert.Equal((5, 2, 0, 3), (preview.SourceCount, preview.Inserted, preview.Updated, preview.Skipped));
        Assert.Contains(preview.LostInfo, loss => loss.Contains("#4003"));
        Assert.False(await map.AnyAsync(default));
        Assert.Empty(await database.CompletedCourses.ToListAsync());

        var context = new MigrationContext(source, map, false, services);
        var imported = await runner.RunAsync(context, default);
        Assert.True(imported.Success);
        Assert.Equal(preview.Inserted, Assert.Single(imported.Steps, step => step.Name == completion.Name).Result.Inserted);
        var row = await database.CompletedCourses.AsNoTracking().SingleAsync(item => item.Id == 4000);
        Assert.Equal((106, 102, CompletionSource.MoodleImport), (row.StudentUserId, row.CourseId, row.Source));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), row.CompletedAt);
        Assert.Equal(4000L, await map.FindAsync(completion.Name, 4000, default));
        Assert.Null(await map.FindAsync(completion.Name, 4003, default));

        var manual = new CompletedCourse
        {
            StudentUserId = 500,
            CourseId = 600,
            CompletedAt = DateTimeOffset.UtcNow,
            Source = CompletionSource.Manual
        };
        database.CompletedCourses.Add(manual);
        await database.SaveChangesAsync();
        Assert.True(manual.Id > 4004);

        var unchanged = await completion.RunAsync(context, default);
        Assert.Equal((0, 0, 5), (unchanged.Inserted, unchanged.Updated, unchanged.Skipped));
        await using var update = new NpgsqlCommand("UPDATE m_course_completions SET timecompleted = 1700000001 WHERE id = 4000", source);
        await update.ExecuteNonQueryAsync();
        var changed = await completion.RunAsync(context, default);
        Assert.Equal((0, 1, 4), (changed.Inserted, changed.Updated, changed.Skipped));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000001),
            (await database.CompletedCourses.AsNoTracking().SingleAsync(item => item.Id == 4000)).CompletedAt);

        await map.SetAsync("auth.users", 9, 500, default);
        await map.SetAsync("crs.courses", 3, 600, default);
        await map.SetAsync("crs.courses", 4, 700, default);
        await using var legacyRow = new NpgsqlCommand("""
            INSERT INTO m_course_completions VALUES
                (4008, 6, 4, 1700000002),
                (4010, 9, 3, 1700000002);
            """, source);
        await legacyRow.ExecuteNonQueryAsync();
        var collision = await completion.RunAsync(context, default);
        Assert.True(collision.Failed);
        Assert.Equal(0, collision.Inserted);
        Assert.Null(await map.FindAsync(completion.Name, 4010, default));
        Assert.False(await database.CompletedCourses.AnyAsync(item => item.Id == 4008 || item.Id == 4010));
        Assert.Null(await map.FindAsync(completion.Name, 4008, default));
        Assert.Equal(CompletionSource.Manual,
            (await database.CompletedCourses.AsNoTracking().SingleAsync(item => item.Id == manual.Id)).Source);
    }

    private static ServiceProvider Services(string connection) => new ServiceCollection()
        .AddDbContext<AdvDbContext>(options => options.UseNpgsql(connection))
        .BuildServiceProvider();

    private static async Task<NpgsqlConnection> OpenSourceAsync(string connection, string setup)
    {
        var source = new NpgsqlConnection(connection);
        try
        {
            await source.OpenAsync();
            await using var command = new NpgsqlCommand("""
                CREATE TEMP TABLE m_course_completions (
                    id bigint PRIMARY KEY, userid bigint NOT NULL, course bigint NOT NULL, timecompleted bigint
                );
                """ + setup, source);
            await command.ExecuteNonQueryAsync();
            return source;
        }
        catch
        {
            await source.DisposeAsync();
            throw;
        }
    }

    private sealed class MappingStep(string name, params (long Source, long Target)[] mappings) : IMigrationStep
    {
        public string Name => name;
        public IReadOnlyList<string> DependsOn => [];

        public async Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct)
        {
            foreach (var (source, target) in mappings)
                await ctx.IdMap.SetAsync(name, source, target, ct);
            return MigrationStepResult.Empty;
        }
    }
}
