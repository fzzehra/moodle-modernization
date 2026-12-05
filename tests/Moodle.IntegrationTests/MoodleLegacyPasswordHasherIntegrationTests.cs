using System.Net;
using System.Net.Http.Json;
using CryptSharp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Api.Auth;
using Moodle.Infrastructure.Auth;

namespace Moodle.IntegrationTests;

/// <summary>
/// Ekip kararı ("Parolalar", WBS-4-7 iş bölümü): aktarılmış bir kullanıcı Moodle'ın gerçek eski parola
/// özetiyle (05.12.2026'da bu makinedeki <c>moodle-docker</c> ortamındaki <c>m_user.password</c> sütunu
/// sorgulanarak doğrulanan SHA-512 crypt/<c>$6$</c> biçimi) gelir; ilk girişte doğrulanıp sessizce Identity
/// biçimine çevrilir. Gerçek PostgreSQL + gerçek HTTP ile uçtan uca: <c>AuthService.LoginAsync</c>'e hiç
/// dokunulmadan, yalnızca <see cref="MoodleLegacyPasswordHasher{TUser}"/>'ın DI kaydı sayesinde çalıştığını kanıtlar.
/// </summary>
public sealed class MoodleLegacyPasswordHasherIntegrationTests(AuthPostgresFixture fixture) : IClassFixture<AuthPostgresFixture>
{
    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    [Fact]
    public async Task Legacy_sha512_crypt_hash_authenticates_and_is_silently_rehashed_to_identity_format()
    {
        var factory = fixture.CreateFactory();
        var username = Unique("tasinan");
        var user = await AuthPostgresFixture.SeedUserAsync(factory, username, "gecici-parola");

        // Aktarım senaryosunu simüle et: UserManager'ın ürettiği Identity özetinin üzerine, Moodle'dan
        // gelmiş gibi gerçek bir SHA-512 crypt özeti yaz (aktarım aracının yapacağı tam olarak budur).
        const string legacyPassword = "eski-moodle-parolasi";
        var legacyHash = Crypter.Sha512.Crypt(legacyPassword);
        await using (var db = fixture.CreateContext())
        {
            var row = await db.Users.SingleAsync(u => u.Id == user.Id);
            row.PasswordHash = legacyHash;
            await db.SaveChangesAsync();
        }

        using var client = factory.CreateClient();

        // Eski parolayla giriş başarılı olmalı.
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password = legacyPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = (await login.Content.ReadFromJsonAsync<LoginResponse>())!;
        Assert.True(body.Authenticated);

        // Özet artık $6$ değil, Identity'nin kendi biçiminde (SuccessRehashNeeded otomatik yeniden yazdı).
        await using (var db = fixture.CreateContext())
        {
            var row = await db.Users.SingleAsync(u => u.Id == user.Id);
            Assert.False(MoodleLegacyPasswordHasher<AppUser>.IsLegacyMoodleCryptHash(row.PasswordHash!));
            Assert.NotEqual(legacyHash, row.PasswordHash);
        }

        // Aynı parolayla, artık yeni biçim üzerinden, tekrar giriş hâlâ çalışır (süreklilik kırılmadı).
        using var secondClient = factory.CreateClient();
        var secondLogin = await secondClient.PostAsJsonAsync("/api/v1/auth/login", new { username, password = legacyPassword });
        Assert.Equal(HttpStatusCode.OK, secondLogin.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_against_a_legacy_hash_is_rejected_without_rehashing()
    {
        var factory = fixture.CreateFactory();
        var username = Unique("tasinan");
        var user = await AuthPostgresFixture.SeedUserAsync(factory, username, "gecici-parola");
        var legacyHash = Crypter.Sha512.Crypt("eski-moodle-parolasi");
        await using (var db = fixture.CreateContext())
        {
            var row = await db.Users.SingleAsync(u => u.Id == user.Id);
            row.PasswordHash = legacyHash;
            await db.SaveChangesAsync();
        }

        using var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password = "yanlis-parola" });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        await using var check = fixture.CreateContext();
        Assert.Equal(legacyHash, (await check.Users.SingleAsync(u => u.Id == user.Id)).PasswordHash);
    }
}
