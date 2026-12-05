using Microsoft.AspNetCore.Identity;

namespace Moodle.Infrastructure.Auth;

/// <summary>
/// Ekip kararı (WBS-4-7 iş bölümü, "Parolalar"): Moodle'daki parola özetleri ASP.NET Core Identity biçimine
/// uymuyor. Bu sınıf aktarılmış bir kullanıcı ilk kez eski parolasıyla giriş yaptığında Moodle'ın özetini
/// tanıyıp doğrular; başarılıysa <see cref="PasswordVerificationResult.SuccessRehashNeeded"/> döner ve
/// <see cref="UserManager{TUser}.CheckPasswordAsync"/> parolayı otomatik olarak Identity'nin kendi biçimiyle
/// yeniden yazar (<c>AuthService</c>'te ek kod gerekmez) — zaten Identity biçiminde olan (yeni kaydedilmiş
/// veya zaten taşınmış) kullanıcılar olağan <see cref="PasswordHasher{TUser}"/> yoluyla doğrulanmaya devam eder.
///
/// <para><b>Varsayım, doğrulanmadı:</b> Moodle'ın çekirdek <c>hash_internal_user_password()</c>'ı
/// (<c>public/lib/moodlelib.php</c>) PHP'nin <c>password_hash($password, PASSWORD_DEFAULT)</c>'ını çağırır;
/// <c>PASSWORD_DEFAULT</c> PHP 5.5'ten beri (dolayısıyla Moodle 3.x'ten beri) bcrypt'tir (<c>$2y$</c> önekli).
/// Ekibin kendi kararı "özet biçimi önce eski veritabanından kontrol edilecek" diyor; bu oturumda gerçek
/// Moodle veritabanına erişim yoktu (ayrı <c>moodle-docker</c> ortamı kurulu değildi), bu yüzden yalnızca
/// bcrypt desteklendi. Aktarım sırasında gerçek özetlerin <c>$2y$</c>/<c>$2a$</c>/<c>$2b$</c> ile başladığı
/// doğrulanmalı; başlamıyorsa (ör. eski <c>$6$</c> crypt biçimi) bu sınıfa ikinci bir dal eklenmelidir.</para>
/// </summary>
public sealed class MoodleLegacyPasswordHasher<TUser>(PasswordHasher<TUser> identityHasher) : IPasswordHasher<TUser>
    where TUser : class
{
    public MoodleLegacyPasswordHasher() : this(new PasswordHasher<TUser>()) { }

    public string HashPassword(TUser user, string password) => identityHasher.HashPassword(user, password);

    public PasswordVerificationResult VerifyHashedPassword(TUser user, string hashedPassword, string providedPassword)
    {
        if (!IsLegacyMoodleBcryptHash(hashedPassword))
            return identityHasher.VerifyHashedPassword(user, hashedPassword, providedPassword);

        return BCrypt.Net.BCrypt.Verify(providedPassword, hashedPassword)
            ? PasswordVerificationResult.SuccessRehashNeeded
            : PasswordVerificationResult.Failed;
    }

    /// <summary>
    /// Identity'nin kendi özeti her zaman base64'tür (<c>=</c> dolgusuyla bitebilir, <c>$</c> içermez);
    /// bcrypt özeti her zaman <c>$2a$</c>/<c>$2b$</c>/<c>$2y$</c> ile başlar ve toplam 60 karakterdir. İki
    /// biçim asla çakışmaz, bu yüzden önek kontrolü güvenlidir.
    /// </summary>
    public static bool IsLegacyMoodleBcryptHash(string hashedPassword) =>
        hashedPassword.Length == 60 &&
        (hashedPassword.StartsWith("$2a$", StringComparison.Ordinal) ||
         hashedPassword.StartsWith("$2b$", StringComparison.Ordinal) ||
         hashedPassword.StartsWith("$2y$", StringComparison.Ordinal));
}
