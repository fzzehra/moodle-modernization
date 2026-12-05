using Microsoft.AspNetCore.Identity;
using Moodle.Infrastructure.Auth;

namespace Moodle.UnitTests;

/// <summary>
/// Ekip kararı ("Parolalar", WBS-4-7 iş bölümü): Moodle'ın eski parola özetini (bcrypt varsayımıyla, bkz.
/// <see cref="MoodleLegacyPasswordHasher{TUser}"/> belgesi) tanıyıp doğrulayan ve başarılı doğrulamada
/// <see cref="PasswordVerificationResult.SuccessRehashNeeded"/> döndüren özel parola doğrulayıcı. Saf mantık;
/// gerçek <c>AppUser</c>/veritabanı gerekmez, test nesnesi herhangi bir sınıf olabilir (<c>TUser</c> jenerik).
/// </summary>
public sealed class MoodleLegacyPasswordHasherTests
{
    private sealed class FakeUser;

    private readonly MoodleLegacyPasswordHasher<FakeUser> _hasher = new();
    private readonly FakeUser _user = new();

    // Moodle'ın password_hash($password, PASSWORD_DEFAULT) çıktısına karşılık gelen gerçek bir bcrypt özeti
    // (BCrypt.Net ile "eski-sifre" parolası için üretildi; aktarılmış bir Moodle kullanıcısını temsil eder).
    private static readonly string LegacyHash = BCrypt.Net.BCrypt.HashPassword("eski-sifre");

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
    public void HashPassword_always_produces_the_new_identity_format_not_bcrypt()
    {
        var hash = _hasher.HashPassword(_user, "herhangi-sifre");
        Assert.False(MoodleLegacyPasswordHasher<FakeUser>.IsLegacyMoodleBcryptHash(hash));
    }

    [Theory]
    [InlineData("$2a$")]
    [InlineData("$2b$")]
    [InlineData("$2y$")]
    public void Recognizes_all_three_bcrypt_prefixes_moodle_could_have_produced(string prefix)
    {
        // Gerçek bcrypt özeti her zaman tam 60 karakterdir; önek + 10$ + 53 dolgu karakteri = 60.
        var syntheticBcryptHash = prefix + "10$" + new string('N', 53);
        Assert.Equal(60, syntheticBcryptHash.Length);
        Assert.True(MoodleLegacyPasswordHasher<FakeUser>.IsLegacyMoodleBcryptHash(syntheticBcryptHash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("AQAAAAIAAYagAAAAEJ3x9n5+base64identityhashlooksnothinglikebcrypt==")]
    [InlineData("$6$rounds=5000$abcstaticsaltvalue$glibcSha512CryptWouldLookLikeThis")]
    public void Does_not_misclassify_non_bcrypt_strings_as_legacy(string notBcrypt)
    {
        Assert.False(MoodleLegacyPasswordHasher<FakeUser>.IsLegacyMoodleBcryptHash(notBcrypt));
    }
}
