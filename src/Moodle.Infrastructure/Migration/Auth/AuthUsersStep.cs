using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Infrastructure.Auth;

namespace Moodle.Infrastructure.DataMigration.Auth;

/// <summary>
/// m_user → AspNetUsers. Moodle kullanıcı id'si korunur (AppUser.Id ValueGeneratedNever; diğer modüller kullanıcıya yalnızca id ile başvurur).
/// Misafir (guest, id 1) aktarılmaz. Yalnızca <c>$6$</c> (SHA-512 crypt) parola özetleri taşınır
/// (MoodleLegacyPasswordHasher ilk girişte doğrular ve Identity biçimine çevirir); başka biçimler için parola boş bırakılır
/// ve ilk girişte parola değişikliği zorunlu kılınır. Yeniden koşuda parola özeti ASLA ezilmez (kullanıcı değiştirmiş olabilir).
/// </summary>
public sealed class AuthUsersStep : IMigrationStep
{
    public const string StepName = "auth.users";
    public string Name => StepName;
    public IReadOnlyList<string> DependsOn { get; } = [];

    public async Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct)
    {
        await using var scope = ctx.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        await using var tx = ctx.DryRun ? null : await db.Database.BeginTransactionAsync(ct);
        if (tx is not null)
            await db.Database.ExecuteSqlRawAsync("""LOCK TABLE "AspNetUsers" IN SHARE ROW EXCLUSIVE MODE""", ct);

        var existingById = await db.Users.ToDictionaryAsync(u => u.Id, ct);
        var byNormalized = existingById.Values.Where(u => u.NormalizedUserName != null)
            .ToDictionary(u => u.NormalizedUserName!, u => u.Id);

        int sourceCount = 0, inserted = 0, updated = 0, skipped = 0, noPassword = 0, nonManual = 0, deletedCount = 0;
        var errors = new List<string>();
        var lost = new List<string>();
        var maps = new List<(long Id, bool Needed)>();
        var seenNames = new HashSet<string>(StringComparer.Ordinal);

        await using var cmd = ctx.Source.CreateCommand();
        cmd.CommandText = """
            SELECT id, username, password, firstname, lastname, email, suspended, deleted, auth, confirmed
            FROM m_user ORDER BY id
            """;
        await using var rows = await cmd.ExecuteReaderAsync(ct);
        while (await rows.ReadAsync(ct))
        {
            sourceCount++;
            var sid = rows.L(0);
            var username = rows.S(1).Trim();
            if (username == "guest") { skipped++; lost.Add($"user #{sid} (guest): misafir hesabı hedefte yok, aktarılmadı."); continue; }
            if (!MigrationHelpers.FitsInt(sid) || username.Length == 0)
            { errors.Add($"user #{sid}: geçersiz kimlik veya boş kullanıcı adı."); continue; }

            var normalized = username.ToUpperInvariant();
            if (!seenNames.Add(normalized)) { errors.Add($"user #{sid}: kullanıcı adı '{username}' kaynakta yinelenen (büyük/küçük harf duyarsız)."); continue; }

            var id = (int)sid;
            var hash = rows.S(2);
            var auth = rows.S(8);
            var legacyOk = MoodleLegacyPasswordHasher<AppUser>.IsLegacyMoodleCryptHash(hash);
            var suspended = rows.L(6) == 1 || auth == "nologin";
            var deleted = rows.L(7) == 1;
            var email = rows.S(5).Trim();
            var first = Trunc(rows.S(3), 100);
            var last = Trunc(rows.S(4), 100);
            if (auth != "manual") nonManual++;
            if (deleted) deletedCount++;
            if (!legacyOk) noPassword++;

            if (byNormalized.TryGetValue(normalized, out var other) && other != id)
            { errors.Add($"user #{sid}: kullanıcı adı '{username}' hedefte başka kimlikte (#{other}) var."); continue; }

            var mapped = await ctx.IdMap.FindAsync(Name, sid, ct);
            if (mapped is not null && mapped != id) { errors.Add($"user #{sid}: eşleme çakışması (#{mapped})."); continue; }

            if (!existingById.TryGetValue(id, out var user))
            {
                inserted++;
                if (!ctx.DryRun)
                    db.Users.Add(new AppUser
                    {
                        Id = id, UserName = username, NormalizedUserName = normalized,
                        Email = email.Length == 0 ? null : email,
                        NormalizedEmail = email.Length == 0 ? null : email.ToUpperInvariant(),
                        EmailConfirmed = rows.L(9) == 1, LockoutEnabled = true,
                        PasswordHash = legacyOk ? hash : null, RequirePasswordChange = !legacyOk,
                        SecurityStamp = Guid.NewGuid().ToString("N"), ConcurrencyStamp = Guid.NewGuid().ToString(),
                        FirstName = first, LastName = last, Suspended = suspended, Deleted = deleted,
                    });
            }
            else if (user.UserName != username || user.FirstName != first || user.LastName != last ||
                     user.Suspended != suspended || user.Deleted != deleted ||
                     (email.Length == 0 ? null : email) != user.Email)
            {
                if (user.UserName != username && mapped is null)
                { errors.Add($"user #{sid}: hedefte bu kimlikte farklı bir kullanıcı var (aktarımla oluşmamış)."); continue; }
                updated++;
                if (!ctx.DryRun)
                {
                    user.UserName = username; user.NormalizedUserName = normalized;
                    user.Email = email.Length == 0 ? null : email; user.NormalizedEmail = user.Email?.ToUpperInvariant();
                    user.FirstName = first; user.LastName = last; user.Suspended = suspended; user.Deleted = deleted;
                }
            }
            else skipped++;

            byNormalized[normalized] = id;
            maps.Add((sid, mapped is null));
        }

        if (noPassword > 0)
            lost.Add($"{noPassword} kullanıcının parola özeti $6$ (SHA-512 crypt) biçiminde değil; parola boş bırakıldı ve ilk girişte parola değişikliği zorunlu (parola sıfırlama gerekir).");
        if (nonManual > 0) lost.Add($"{nonManual} kullanıcıda auth yöntemi 'manual' değil; hedefte yalnızca yerel parola girişi var (nologin → askıya alınmış).");
        if (deletedCount > 0) lost.Add($"{deletedCount} silinmiş kullanıcı Deleted=true olarak taşındı.");
        lost.Add("Moodle kullanıcı profil alanları (telefon, adres, dil, saat dilimi, resim vb.) hedefte tutulmaz.");

        if (errors.Count > 0) return new(sourceCount, 0, 0, skipped, lost, errors);

        if (tx is not null)
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        // Id korunduğu için eşleme commit sonrası yeniden yazılabilir (çökme sonrası kurtarma güvenli).
        foreach (var (sid, _) in maps) await ctx.IdMap.SetAsync(Name, sid, sid, ct);
        return new(sourceCount, inserted, updated, skipped, lost, []);
    }

    private static string Trunc(string s, int max) => s.Length <= max ? s : s[..max];
}
