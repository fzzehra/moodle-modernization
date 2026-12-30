using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.Auth;
using Moodle.Application.DataMigration;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Auth;
using Moodle.Infrastructure.DataMigration.Auth;
using Moodle.Infrastructure.Courses;

namespace Moodle.Infrastructure.DataMigration.Crs;

/// <summary>
/// m_user_enrolments (+ m_enrol) → crs_enrolments. Ders rolü, ders bağlamındaki (contextlevel 50) role_assignments'tan gelir
/// (editingteacher > teacher > student). Aynı (ders, kullanıcı) çifti birden çok kayıt yönteminden gelirse tek kayıt tutulur.
/// EnrolledBy ← modifierid (0 veya aktarılmamış kullanıcı → null), EnrolledAt ← timecreated (ekip kararı ADV-BR-01).
/// Moodle modifierid'yi her güncellemede ezdiği için, sonradan değiştirilmiş kayıtlarda bu değer son değiştireni gösterir.
/// </summary>
public sealed class CrsEnrolmentsStep : IMigrationStep
{
    public const string StepName = "crs.enrolments";
    public string Name => StepName;
    public IReadOnlyList<string> DependsOn { get; } = [AuthUsersStep.StepName, CrsCoursesStep.StepName];

    private static readonly Dictionary<string, (string Role, int Rank)> Roles = new()
    {
        ["editingteacher"] = (CapabilityRules.EditingTeacher, 3),
        ["teacher"] = (CapabilityRules.Teacher, 2),
        ["student"] = (CapabilityRules.Student, 1),
    };

    public async Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct)
    {
        // 1) (ders, kullanıcı) → en yüksek desteklenen rol
        var roleOf = new Dictionary<(long, long), (string Role, int Rank)>();
        var unsupported = new SortedSet<string>(StringComparer.Ordinal);
        await using (var c = ctx.Source.CreateCommand())
        {
            c.CommandText = """
                SELECT x.instanceid, ra.userid, r.shortname
                FROM m_role_assignments ra
                JOIN m_role r ON r.id = ra.roleid
                JOIN m_context x ON x.id = ra.contextid
                WHERE x.contextlevel = 50
                """;
            await using var rr = await c.ExecuteReaderAsync(ct);
            while (await rr.ReadAsync(ct))
            {
                var key = (rr.L(0), rr.L(1));
                if (!Roles.TryGetValue(rr.S(2), out var role)) { unsupported.Add(rr.S(2)); continue; }
                if (!roleOf.TryGetValue(key, out var prev) || prev.Rank < role.Rank) roleOf[key] = role;
            }
        }

        await using var scope = ctx.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CrsDbContext>();
        await using var tx = ctx.DryRun ? null : await db.Database.BeginTransactionAsync(ct);
        if (tx is not null) await db.Database.ExecuteSqlRawAsync("LOCK TABLE crs_enrolments IN SHARE ROW EXCLUSIVE MODE", ct);

        var existingById = await db.Enrolments.ToDictionaryAsync(e => e.Id, ct);
        var pairs = existingById.Values.ToDictionary(e => (e.CourseId, e.UserId), e => e.Id);
        var seenPairs = new Dictionary<(long, long), long>();
        int count = 0, inserted = 0, updated = 0, skipped = 0, noRole = 0, dupPairs = 0, unmapped = 0;
        int noModifier = 0, unmappedModifier = 0, modifiedLater = 0;
        var errors = new List<string>();
        var lost = new List<string>();
        var mapIds = new List<long>();

        await using var cmd = ctx.Source.CreateCommand();
        cmd.CommandText = """
            SELECT ue.id, e.courseid, ue.userid, ue.status, ue.timestart, ue.timeend, ue.timecreated, ue.modifierid, ue.timemodified
            FROM m_user_enrolments ue JOIN m_enrol e ON e.id = ue.enrolid
            ORDER BY ue.id
            """;
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            count++;
            long sid = r.L(0), courseSrc = r.L(1), userSrc = r.L(2);
            if (!MigrationHelpers.FitsInt(sid)) { errors.Add($"enrolment #{sid}: geçersiz kimlik."); continue; }
            var course = await ctx.IdMap.FindAsync(CrsCoursesStep.StepName, courseSrc, ct);
            var user = await ctx.IdMap.FindAsync(AuthUsersStep.StepName, userSrc, ct);
            if (course is null || user is null) { unmapped++; skipped++; continue; }
            if (seenPairs.TryGetValue((courseSrc, userSrc), out var first))
            { dupPairs++; skipped++; lost.Add($"enrolment #{sid}: aynı ders-kullanıcı çifti için #{first} zaten alındı (başka kayıt yöntemi), atlandı."); continue; }
            seenPairs[(courseSrc, userSrc)] = sid;

            string role;
            if (roleOf.TryGetValue((courseSrc, userSrc), out var found)) role = found.Role;
            else { role = CapabilityRules.Student; noRole++; }
            var suspended = r.L(3) == 1;
            var starts = MigrationHelpers.Time(r.L(4)); var ends = MigrationHelpers.Time(r.L(5));
            var created = MigrationHelpers.Time(r.L(6));
            var modifierSrc = r.L(7);
            int? enrolledBy = null;
            if (modifierSrc <= 0) noModifier++;
            else if (await ctx.IdMap.FindAsync(AuthUsersStep.StepName, modifierSrc, ct) is { } modifier) enrolledBy = (int)modifier;
            else unmappedModifier++;
            if (enrolledBy is not null && r.L(8) > r.L(6)) modifiedLater++;

            var mapped = await ctx.IdMap.FindAsync(Name, sid, ct);
            if (mapped is not null && mapped != sid) { errors.Add($"enrolment #{sid}: eşleme çakışması."); continue; }
            if (pairs.TryGetValue(((int)course, (int)user), out var otherId) && otherId != sid)
            { errors.Add($"enrolment #{sid}: ders-kullanıcı çifti hedefte başka kimlikte (#{otherId}) var."); continue; }

            if (!existingById.TryGetValue((int)sid, out var cur))
            {
                inserted++;
                if (!ctx.DryRun)
                    db.Enrolments.Add(new CourseEnrolment { Id = (int)sid, CourseId = (int)course, UserId = (int)user, Role = role,
                        Suspended = suspended, StartsAt = starts, EndsAt = ends, EnrolledAt = created, EnrolledBy = enrolledBy });
            }
            else if (cur.CourseId != course || cur.UserId != user || cur.Role != role || cur.Suspended != suspended ||
                     cur.StartsAt != starts || cur.EndsAt != ends ||
                     cur.EnrolledBy is null && enrolledBy is not null || cur.EnrolledAt is null && created is not null)
            {
                updated++;
                if (!ctx.DryRun)
                {
                    cur.Role = role; cur.Suspended = suspended; cur.StartsAt = starts; cur.EndsAt = ends;
                    // Kaydı yapan ve kayıt zamanı yalnızca boşsa doldurulur (ilk aktarım bu alanlardan önce yapılmış olabilir); dolu değer ezilmez.
                    cur.EnrolledBy ??= enrolledBy; cur.EnrolledAt ??= created;
                }
            }
            else skipped++;
            mapIds.Add(sid);
        }
        await r.CloseAsync();

        if (unmapped > 0) lost.Add($"{unmapped} kayıt, dersi veya kullanıcısı aktarılmadığı için atlandı.");
        if (noRole > 0) lost.Add($"{noRole} kayıtta ders rolü ataması yoktu; Student varsayıldı.");
        if (unsupported.Count > 0) lost.Add("Ders bağlamında hedefte karşılığı olmayan roller aktarılmadı: " + string.Join(", ", unsupported));
        if (noModifier > 0) lost.Add($"{noModifier} kayıtta modifierid 0; EnrolledBy null bırakıldı.");
        if (unmappedModifier > 0) lost.Add($"{unmappedModifier} kayıtta modifierid aktarılmamış bir kullanıcıyı (ör. guest) gösteriyor; EnrolledBy null bırakıldı.");
        if (modifiedLater > 0) lost.Add($"{modifiedLater} kayıt oluşturulduktan sonra değiştirilmiş (timemodified > timecreated); Moodle modifierid'yi her güncellemede ezdiği için EnrolledBy ilk kaydı yapanı değil son değiştireni gösterebilir.");
        lost.Add("EnrolledAt = Moodle timecreated. Kayıt yöntemi (enrol), grup üyelikleri ve kayıt süresi hedefte tutulmaz.");
        if (errors.Count > 0) return new(count, 0, 0, skipped, lost, errors);

        if (tx is not null)
        {
            await db.SaveChangesAsync(ct);
            await MigrationHelpers.ResetSequenceAsync(db, "crs_enrolments", "Id", db.Enrolments.Select(x => x.Id), ct);
            await tx.CommitAsync(ct);
        }
        foreach (var sid in mapIds) await ctx.IdMap.SetAsync(Name, sid, sid, ct);
        return new(count, inserted, updated, skipped, lost, []);
    }
}
