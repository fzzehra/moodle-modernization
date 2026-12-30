using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.DataMigration.Crs;

/// <summary>m_course_categories → crs_categories. Moodle id'leri korunur; üst kategoriler önce eklenir (depth sırası).</summary>
public sealed class CrsCategoriesStep : IMigrationStep
{
    public const string StepName = "crs.categories";
    public string Name => StepName;
    public IReadOnlyList<string> DependsOn { get; } = [];

    public async Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct)
    {
        await using var scope = ctx.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CrsDbContext>();
        await using var tx = ctx.DryRun ? null : await db.Database.BeginTransactionAsync(ct);
        if (tx is not null) await db.Database.ExecuteSqlRawAsync("LOCK TABLE crs_categories IN SHARE ROW EXCLUSIVE MODE", ct);

        var existing = await db.Categories.ToDictionaryAsync(c => c.Id, ct);
        int count = 0, inserted = 0, updated = 0, skipped = 0;
        var errors = new List<string>();
        var lost = new List<string> { "Kategori açıklaması, idnumber, tema, sıra (sortorder) ve görünürlük alanları hedefte tutulmaz." };
        var sourceIds = new HashSet<long>();
        var rows = new List<(long Id, string Name, long Parent)>();

        await using (var cmd = ctx.Source.CreateCommand())
        {
            cmd.CommandText = "SELECT id, name, parent FROM m_course_categories ORDER BY depth, id";
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct)) rows.Add((r.L(0), r.S(1), r.L(2)));
        }
        foreach (var (id, nameRaw, parent) in rows) sourceIds.Add(id);
        var pending = new List<(CourseCategory Entity, bool IsNew)>();
        foreach (var (sid, nameRaw, parent) in rows)
        {
            count++;
            var name = nameRaw.Trim();
            if (!MigrationHelpers.FitsInt(sid) || name.Length == 0) { errors.Add($"category #{sid}: geçersiz kimlik veya boş ad."); continue; }
            if (name.Length > 255) { lost.Add($"category #{sid}: ad 255 karaktere kısaltıldı."); name = name[..255]; }
            if (parent != 0 && !sourceIds.Contains(parent)) { errors.Add($"category #{sid}: üst kategori #{parent} kaynakta yok."); continue; }
            int? parentId = parent == 0 ? null : (int)parent;
            var mapped = await ctx.IdMap.FindAsync(Name, sid, ct);
            if (mapped is not null && mapped != sid) { errors.Add($"category #{sid}: eşleme çakışması."); continue; }

            if (!existing.TryGetValue((int)sid, out var cur))
            {
                inserted++;
                if (!ctx.DryRun) { var e = new CourseCategory { Id = (int)sid, Name = name, ParentId = parentId }; pending.Add((e, true)); }
            }
            else if (cur.Name != name || cur.ParentId != parentId)
            {
                updated++;
                if (!ctx.DryRun) { cur.Name = name; cur.ParentId = parentId; }
            }
            else skipped++;
        }
        if (errors.Count > 0) return new(count, 0, 0, skipped, lost, errors);

        if (tx is not null)
        {
            // Üst kategoriler önce (depth sırası): her seviyeyi ayrı kaydet, FK sırası garanti olsun.
            foreach (var (e, _) in pending) { db.Categories.Add(e); await db.SaveChangesAsync(ct); }
            await db.SaveChangesAsync(ct);
            await MigrationHelpers.ResetSequenceAsync(db, "crs_categories", "Id", db.Categories.Select(x => x.Id), ct);
            await tx.CommitAsync(ct);
        }
        foreach (var (sid, _, _) in rows) await ctx.IdMap.SetAsync(Name, sid, sid, ct);
        return new(count, inserted, updated, skipped, lost, []);
    }
}
