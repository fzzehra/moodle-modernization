using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.DataMigration.Crs;

/// <summary>m_course → crs_courses. Site dersi (category = 0, id 1) aktarılmaz. Moodle id'leri korunur.</summary>
public sealed class CrsCoursesStep : IMigrationStep
{
    public const string StepName = "crs.courses";
    public string Name => StepName;
    public IReadOnlyList<string> DependsOn { get; } = [CrsCategoriesStep.StepName];

    public async Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct)
    {
        await using var scope = ctx.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CrsDbContext>();
        await using var tx = ctx.DryRun ? null : await db.Database.BeginTransactionAsync(ct);
        if (tx is not null) await db.Database.ExecuteSqlRawAsync("LOCK TABLE crs_courses IN SHARE ROW EXCLUSIVE MODE", ct);

        var existing = await db.Courses.ToDictionaryAsync(c => c.Id, ct);
        var shorts = existing.Values.ToDictionary(c => c.ShortName, c => c.Id, StringComparer.Ordinal);
        var idNumbers = existing.Values.Where(c => c.IdNumber != null).ToDictionary(c => c.IdNumber!, c => c.Id, StringComparer.Ordinal);
        int count = 0, inserted = 0, updated = 0, skipped = 0;
        var errors = new List<string>();
        var lost = new List<string> { "Ders özeti, biçim (format), ders ayarları, grup modu, dil, tema, bitiş-izleme ve bölüm sırası alanları hedefte tutulmaz." };
        var mapIds = new List<long>();
        var srcShort = new HashSet<string>(StringComparer.Ordinal);
        var srcIdn = new HashSet<string>(StringComparer.Ordinal);

        await using var cmd = ctx.Source.CreateCommand();
        cmd.CommandText = "SELECT id, category, fullname, shortname, idnumber, visible, startdate, enddate FROM m_course ORDER BY id";
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var sid = r.L(0);
            var category = r.L(1);
            if (category == 0) { lost.Add($"course #{sid}: site dersi (kategori 0) hedefte yok, aktarılmadı."); continue; }
            count++;
            var full = r.S(2).Trim(); var shortName = r.S(3).Trim();
            var idn = r.S(4).Trim(); string? idNumber = idn.Length == 0 ? null : idn;
            if (!MigrationHelpers.FitsInt(sid) || !MigrationHelpers.FitsInt(category) || full.Length == 0 || shortName.Length == 0)
            { errors.Add($"course #{sid}: geçersiz kimlik, kategori ya da boş ad."); continue; }
            if (full.Length > 255 || shortName.Length > 100 || (idNumber?.Length ?? 0) > 100)
            { errors.Add($"course #{sid}: ad/kısa ad/idnumber hedef uzunluk sınırını aşıyor (veri kesilmedi, düzeltme gerekir)."); continue; }
            if (!srcShort.Add(shortName) || (idNumber != null && !srcIdn.Add(idNumber)))
            { errors.Add($"course #{sid}: kısa ad veya idnumber kaynakta yinelenen."); continue; }
            if (await ctx.IdMap.FindAsync(CrsCategoriesStep.StepName, category, ct) is not { } catId)
            { errors.Add($"course #{sid}: kategori #{category} eşlemesi yok."); continue; }
            if (shorts.TryGetValue(shortName, out var o1) && o1 != sid || idNumber != null && idNumbers.TryGetValue(idNumber, out var o2) && o2 != sid)
            { errors.Add($"course #{sid}: kısa ad veya idnumber hedefte başka bir derste kullanılıyor."); continue; }
            var mapped = await ctx.IdMap.FindAsync(Name, sid, ct);
            if (mapped is not null && mapped != sid) { errors.Add($"course #{sid}: eşleme çakışması."); continue; }

            var visible = r.L(5) == 1;
            var start = MigrationHelpers.Time(r.L(6)); var end = MigrationHelpers.Time(r.L(7));
            if (!existing.TryGetValue((int)sid, out var cur))
            {
                inserted++;
                if (!ctx.DryRun)
                    db.Courses.Add(new Course { Id = (int)sid, CategoryId = (int)catId, FullName = full, ShortName = shortName,
                        IdNumber = idNumber, Visible = visible, StartDate = start, EndDate = end });
            }
            else if (cur.CategoryId != catId || cur.FullName != full || cur.ShortName != shortName || cur.IdNumber != idNumber ||
                     cur.Visible != visible || cur.StartDate != start || cur.EndDate != end)
            {
                updated++;
                if (!ctx.DryRun)
                { cur.CategoryId = (int)catId; cur.FullName = full; cur.ShortName = shortName; cur.IdNumber = idNumber;
                  cur.Visible = visible; cur.StartDate = start; cur.EndDate = end; }
            }
            else skipped++;
            mapIds.Add(sid);
        }
        await r.CloseAsync();
        if (errors.Count > 0) return new(count, 0, 0, skipped, lost, errors);

        if (tx is not null)
        {
            await db.SaveChangesAsync(ct);
            await MigrationHelpers.ResetSequenceAsync(db, "crs_courses", "Id", db.Courses.Select(x => x.Id), ct);
            await tx.CommitAsync(ct);
        }
        foreach (var sid in mapIds) await ctx.IdMap.SetAsync(Name, sid, sid, ct);
        return new(count, inserted, updated, skipped, lost, []);
    }
}
