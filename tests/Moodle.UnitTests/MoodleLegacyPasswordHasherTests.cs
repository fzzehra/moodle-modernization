using CryptSharp;
using Microsoft.AspNetCore.Identity;
using Moodle.Infrastructure.Auth;

namespace Moodle.UnitTests;

/// <summary>
/// Ekip kararı ("Parolalar", WBS-4-7 iş bölümü): Moodle'ın eski parola özetini (gerçek
/// <c>moodle-docker</c> veritabanı sorgulanarak doğrulanan SHA-512 crypt/<c>$6$</c> biçimiyle, bkz.
/// <see cref="MoodleLegacyPasswordHasher{TUser}"/> belgesi) tanıyıp doğrulayan ve başarılı doğrulamada
/// <see cref="PasswordVerificationResult.SuccessRehashNeeded"/> döndüren özel parola doğrulayıcı. Saf mantık;
/// gerçek <c>AppUser</c>/veritabanı gerekmez, test nesnesi herhangi bir sınıf olabilir (<c>TUser</c> jenerik).
/// </summary>
public sealed class MoodleLegacyPasswordHasherTests
{
    private sealed class FakeUser;

    private readonly MoodleLegacyPasswordHasher<FakeUser> _hasher = new();
    private readonly FakeUser _user = new();

    // Gerçek Moodle'ın ürettiğiyle aynı biçimde (CryptSharp'ın SHA-512 crypt gerçeklemesi, glibc crypt(3)
    // ile uyumlu) "eski-sifre" parolası için üretilmiş bir özet; aktarılmış bir Moodle kullanıcısını temsil eder.
    private static readonly string LegacyHash = Crypter.Sha512.Crypt("eski-sifre");

    [Fact]
    public void Legacy_hash_really_looks_like_moodles_real_format()
    {
        // Gerçek moodle-docker ortamındaki m_user.password sütunu "$6$rounds=..." ile başlar (05.12.2026'da
        // doğrulandı); CryptSharp'ın ürettiği özetin de aynı önekte olduğunu burada tekrar teyit ediyoruz.
        Assert.StartsWith("$6$", LegacyHash);
    }

    [Fact]
    public void Correct_legacy_password_verifies_and_requests_a_rehash()
    {
        var result = _hasher.VerifyHashedPassword(_user, LegacyHash, "eski-sifre");
        Assert.Equal(PasswordVerificationResult.SuccessRehashNeeded, result);
    }

    [Fact]
    public void Wrong_legacy_password_fails_without_requesting_a_rehash()
    {
        var result = _hasher.VerifyHashedPassword(_user, LegacyHash, "yanlis-sifre");
        Assert.Equal(PasswordVerificationResult.Failed, result);
    }

    [Fact]
    public void Already_migrated_identity_hash_still_verifies_through_the_normal_path()
    {
        var identityHash = _hasher.HashPassword(_user, "yeni-sifre");
        Assert.Equal(PasswordVerificationResult.Success, _hasher.VerifyHashedPassword(_user, identityHash, "yeni-sifre"));
        Assert.Equal(PasswordVerificationResult.Failed, _hasher.VerifyHashedPassword(_user, identityHash, "yanlis-sifre"));
    }

    [Fact]
    public void HashPassword_always_produces_the_new_identity_format_not_legacy_crypt()
    {
        var hash = _hasher.HashPassword(_user, "herhangi-sifre");
        Assert.False(MoodleLegacyPasswordHasher<FakeUser>.IsLegacyMoodleCryptHash(hash));
    }

    [Fact]
    public void Recognizes_the_sha512_crypt_prefix()
    {
        Assert.True(MoodleLegacyPasswordHasher<FakeUser>.IsLegacyMoodleCryptHash(LegacyHash));
        Assert.True(MoodleLegacyPasswordHasher<FakeUser>.IsLegacyMoodleCryptHash("$6$rounds=5000$somesalt$somehash"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("AQAAAAIAAYagAAAAEJ3x9n5+base64identityhashlooksnothinglikecrypt==")]
    [InlineData("$2y$10$abcdefghijklmnopqrstuvABCDEFGHIJKLMNOPQRSTUVWXYZ012345")] // bcrypt — araştırılan ama Moodle'da kullanılmadığı doğrulanan biçim
    public void Does_not_misclassify_non_sha512_crypt_strings_as_legacy(string notLegacy)
    {
        Assert.False(MoodleLegacyPasswordHasher<FakeUser>.IsLegacyMoodleCryptHash(notLegacy));
    }
}
