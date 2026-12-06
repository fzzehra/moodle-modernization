using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.Auth;
using Moodle.Application.DataMigration;
using Moodle.Infrastructure.Auth;

namespace Moodle.Infrastructure.DataMigration.Auth;

/// <summary>
/// Sistem rolleri: m_config.siteadmins → SiteAdmin; sistem bağlamındaki (contextlevel 10) "manager" ataması → Manager.
/// Yalnızca ekler (var olan rol atamalarını silmez). Ders bağlamı rolleri crs.enrolments adımında taşınır.
/// </summary>
public sealed class AuthRolesStep : IMigrationStep
{
    public string Name => "auth.roles";
    public IReadOnlyList<string> DependsOn { get; } = [AuthUsersStep.StepName];

    public async Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct)
    {
        var wanted = new Dictionary<string, SortedSet<long>>(StringComparer.Ordinal)
        { [CapabilityRules.SiteAdmin] = [], [CapabilityRules.Manager] = [] };
        var lost = new List<string>();

        await using (var c = ctx.Source.CreateCommand())
        {
            c.CommandText = "SELECT value FROM m_config WHERE name = 'siteadmins'";
            var v = await c.ExecuteScalarAsync(ct) as string;
            foreach (var part in (v ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (long.TryParse(part, out var uid)) wanted[CapabilityRules.SiteAdmin].Add(uid);
        }
        var otherSystem = new SortedSet<string>(StringComparer.Ordinal);
        await using (var c = ctx.Source.CreateCommand())
        {
            c.CommandText = """
                SELECT ra.userid, r.shortname
                FROM m_role_assignments ra
                JOIN m_role r ON r.id = ra.roleid
                JOIN m_context x ON x.id = ra.contextid
                WHERE x.contextlevel = 10 ORDER BY ra.userid
                """;
            await using var rows = await c.ExecuteReaderAsync(ct);
            while (await rows.ReadAsync(ct))
            {
                if (rows.S(1) == "manager") wanted[CapabilityRules.Manager].Add(rows.L(0));
                else otherSystem.Add(rows.S(1));
            }
        }
        if (otherSystem.Count > 0)
            lost.Add("Sistem bağlamında hedefte karşılığı olmayan roller aktarılmadı: " + string.Join(", ", otherSystem));
        lost.Add("Moodle'ın özel rol/yetenek tanımları (m_role_capabilities) taşınmaz; yetkiler CapabilityRules ile belirlenir.");

        await using var scope = ctx.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        await using var tx = ctx.DryRun ? null : await db.Database.BeginTransactionAsync(ct);

        int source = wanted.Values.Sum(s => s.Count), inserted = 0, skipped = 0;
        var errors = new List<string>();
        var roleIds = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var name in wanted.Keys)
        {
            var role = await db.Roles.SingleOrDefaultAsync(r => r.Name == name, ct);
            if (role is null && !ctx.DryRun)
            {
                role = new IdentityRole<int>(name) { NormalizedName = name.ToUpperInvariant() };
                db.Roles.Add(role);
                await db.SaveChangesAsync(ct);
            }
            if (role is not null) roleIds[name] = role.Id;
        }

        foreach (var (roleName, users) in wanted)
            foreach (var sid in users)
            {
                var userId = await ctx.IdMap.FindAsync(AuthUsersStep.StepName, sid, ct);
                if (userId is null) { lost.Add($"{roleName} ataması: Moodle kullanıcı #{sid} için eşleme yok, atlandı."); skipped++; continue; }
                var has = roleIds.TryGetValue(roleName, out var rid) &&
                          await db.UserRoles.AnyAsync(x => x.UserId == (int)userId && x.RoleId == rid, ct);
                if (has) { skipped++; continue; }
                inserted++;
                if (!ctx.DryRun) db.UserRoles.Add(new IdentityUserRole<int> { UserId = (int)userId, RoleId = rid });
            }

        if (tx is not null) { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        return new(source, inserted, 0, skipped, lost, errors);
    }
}
