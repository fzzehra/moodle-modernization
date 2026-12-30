using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.DataMigration.Crs;

/// <summary>
/// m_course_sections → crs_sections ve <b>"crs.sections" kimlik eşlemesi</b> (Moodle section id → crs_sections.Id).
/// ASG adımı ödevin bölümünü bu eşlemeyle bulur (<c>IIdMap.FindAsync("crs.sections", moodleSectionId)</c>);
/// bu yüzden o adım <c>DependsOn</c>'a <see cref="StepName"/> eklemelidir.
/// </summary>
public sealed class CrsSectionsStep : IMigrationStep
{
    public const string StepName = "crs.sections";
    public string Name => StepName;
    public IReadOnlyList<string> DependsOn { get; } = [CrsCoursesStep.StepName];

    public async Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct)
    {
        await using var scope = ctx.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CrsDbContext>();
        await using var tx = ctx.DryRun ? null : await db.Database.BeginTransactionAsync(ct);
        if (tx is not null) await db.Database.ExecuteSqlRawAsync("LOCK TABLE crs_sections IN SHARE ROW EXCLUSIVE MODE", ct);

        var existing = await db.Sections.ToDictionaryAsync(s => s.Id, ct);
        int count = 0, inserted = 0, updated = 0, skipped = 0;
        var errors = new List<string>();
        var lost = new List<string> { "Bölüm özeti, görünürlük, kullanılabilirlik koşulları ve etkinlik sırası (sequence) hedefte tutulmaz." };
        var mapIds = new List<long>();
        int truncated = 0, unmappedCourse = 0;

        await using var cmd = ctx.Source.CreateCommand();
        cmd.CommandText = "SELECT id, course, section, name FROM m_course_sections ORDER BY id";
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            count++;
            var sid = r.L(0); var courseSrc = r.L(1); var number = r.L(2);
            var name = r.S(3).Trim();
            if (!MigrationHelpers.FitsInt(sid)) { errors.Add($"section #{sid}: geçersiz kimlik."); continue; }
            if (await ctx.IdMap.FindAsync(CrsCoursesStep.StepName, courseSrc, ct) is not { } courseId)
            { unmappedCourse++; skipped++; continue; } // site dersinin bölümleri vb.
            if (name.Length == 0) name = number == 0 ? "Genel" : $"Bölüm {number}";
            if (name.Length > 255) { name = name[..255]; truncated++; }
            var mapped = await ctx.IdMap.FindAsync(Name, sid, ct);
            if (mapped is not null && mapped != sid) { errors.Add($"section #{sid}: eşleme çakışması."); continue; }

            if (!existing.TryGetValue((int)sid, out var cur))
            {
                inserted++;
                if (!ctx.DryRun) db.Sections.Add(new CourseSection { Id = (int)sid, CourseId = (int)courseId, Name = name });
            }
            else if (cur.CourseId != courseId || cur.Name != name)
            {
                updated++;
                if (!ctx.DryRun) { cur.CourseId = (int)courseId; cur.Name = name; }
            }
            else skipped++;
            mapIds.Add(sid);
        }
        await r.CloseAsync();
        if (truncated > 0) lost.Add($"{truncated} bölüm adı 255 karaktere kısaltıldı.");
        if (unmappedCourse > 0) lost.Add($"{unmappedCourse} bölümün dersi aktarılmadığı (site dersi vb.) için atlandı.");
        lost.Add("Adı boş bölümlere ad verildi: 0 → \"Genel\", diğerleri → \"Bölüm N\".");
        if (errors.Count > 0) return new(count, 0, 0, skipped, lost, errors);

        if (tx is not null)
        {
            await db.SaveChangesAsync(ct);
            await MigrationHelpers.ResetSequenceAsync(db, "crs_sections", "Id", db.Sections.Select(x => x.Id), ct);
            await tx.CommitAsync(ct);
        }
        foreach (var sid in mapIds) await ctx.IdMap.SetAsync(Name, sid, sid, ct);
        return new(count, inserted, updated, skipped, lost, []);
    }
}
