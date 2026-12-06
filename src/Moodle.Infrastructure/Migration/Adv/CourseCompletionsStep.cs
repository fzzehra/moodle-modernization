using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Domain.Advising;
using Moodle.Infrastructure.Advising;

namespace Moodle.Infrastructure.DataMigration.Adv;

public sealed class CourseCompletionsStep : IMigrationStep
{
    public string Name => "adv.completed_courses";

    public IReadOnlyList<string> DependsOn { get; } = ["auth.users", "crs.courses"];

    public async Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct)
    {
        await using var scope = ctx.Services.CreateAsyncScope();
        var target = scope.ServiceProvider.GetRequiredService<AdvDbContext>();
        await using var transaction = ctx.DryRun ? null : await target.Database.BeginTransactionAsync(ct);
        if (transaction is not null)
            await target.Database.ExecuteSqlRawAsync("LOCK TABLE adv_completed_courses IN SHARE ROW EXCLUSIVE MODE", ct);

        var sourceCount = 0;
        var hasCompletedRows = false;
        var inserted = 0;
        var updated = 0;
        var skipped = 0;
        var lostInfo = new List<string>();
        var errors = new List<string>();
        var pairs = new HashSet<(int Student, int Course)>();
        var missingMaps = new List<int>();

        await using var command = ctx.Source.CreateCommand();
        command.CommandText = """
            SELECT id, userid, course, timecompleted
            FROM m_course_completions
            ORDER BY id
            """;
        await using var rows = await command.ExecuteReaderAsync(ct);
        while (await rows.ReadAsync(ct))
        {
            sourceCount++;
            if (rows.IsDBNull(3) || rows.GetInt64(3) == 0)
            {
                skipped++;
                continue;
            }

            hasCompletedRows = true;
            var sourceId = rows.GetInt64(0);
            var completedAt = rows.GetInt64(3);
            if (sourceId is <= 0 or >= int.MaxValue || completedAt < 0 || completedAt > DateTimeOffset.MaxValue.ToUnixTimeSeconds())
            {
                errors.Add($"course_completions #{sourceId}: geçersiz kimlik veya tamamlama zamanı.");
                continue;
            }

            var student = await ctx.IdMap.FindAsync("auth.users", rows.GetInt64(1), ct);
            var course = await ctx.IdMap.FindAsync("crs.courses", rows.GetInt64(2), ct);
            if (student is null || course is null)
            {
                lostInfo.Add($"course_completions #{sourceId}: kullanıcı veya ders eşlemesi yok.");
                skipped++;
                continue;
            }

            var id = (int)sourceId;
            if (student is <= 0 or > int.MaxValue || course is <= 0 or > int.MaxValue ||
                !pairs.Add(((int)student.Value, (int)course.Value)))
            {
                errors.Add($"course_completions #{sourceId}: geçersiz veya yinelenen kullanıcı-ders eşlemesi.");
                continue;
            }

            var mappedId = await ctx.IdMap.FindAsync(Name, sourceId, ct);
            var existing = await target.CompletedCourses
                .SingleOrDefaultAsync(item => item.Id == id, ct);
            var otherWithPair = await target.CompletedCourses.AnyAsync(
                item => item.StudentUserId == (int)student.Value && item.CourseId == (int)course.Value && item.Id != id,
                ct);
            if ((mappedId is not null && mappedId != id) || otherWithPair ||
                (existing is not null && (existing.Source != CompletionSource.MoodleImport ||
                    existing.StudentUserId != student || existing.CourseId != course)))
            {
                errors.Add($"course_completions #{sourceId}: hedef kimlik veya kullanıcı-ders çifti çakışması.");
                continue;
            }

            var time = DateTimeOffset.FromUnixTimeSeconds(completedAt);
            if (existing is null)
            {
                inserted++;
                if (!ctx.DryRun)
                    target.CompletedCourses.Add(new CompletedCourse
                    {
                        Id = id,
                        StudentUserId = (int)student.Value,
                        CourseId = (int)course.Value,
                        CompletedAt = time,
                        Source = CompletionSource.MoodleImport
                    });
            }
            else if (existing.CompletedAt != time)
            {
                updated++;
                if (!ctx.DryRun)
                    existing.CompletedAt = time;
            }
            else
                skipped++;

            if (mappedId is null)
                missingMaps.Add(id);
        }

        if (hasCompletedRows)
            lostInfo.Add("Moodle tamamlama kaydının timeenrolled, timestarted ve reaggregate alanları hedefte tutulmaz.");

        if (errors.Count > 0)
            return new(sourceCount, 0, 0, skipped, lostInfo, errors);

        if (transaction is not null)
        {
            await target.SaveChangesAsync(ct);
            if (inserted > 0)
            {
                // Explicit Moodle IDs bypass PostgreSQL identity generation.
                await target.Database.ExecuteSqlRawAsync("""
                    SELECT setval(seq, GREATEST(
                        COALESCE(pg_sequence_last_value(seq), 0),
                        (SELECT MAX("Id") FROM adv_completed_courses)))
                    FROM (SELECT pg_get_serial_sequence('adv_completed_courses', 'Id')::regclass AS seq) AS identity_sequence
                    """, ct);
            }
            await transaction.CommitAsync(ct);
            // The target row is recoverable by its preserved ID if writing the map has to be retried.
            foreach (var id in missingMaps)
                await ctx.IdMap.SetAsync(Name, id, id, ct);
        }

        return new(sourceCount, inserted, updated, skipped, lostInfo, []);
    }
}
