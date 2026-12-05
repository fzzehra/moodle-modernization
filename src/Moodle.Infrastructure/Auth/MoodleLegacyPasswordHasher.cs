using CryptSharp;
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
/// <para><b>Format, 05.12.2026'da bu makinede kurulu <c>moodle-docker</c> ortamındaki gerçek
/// <c>m_user.password</c> sütunu sorgulanarak doğrulandı</b> (ekibin "önce eski veritabanından kontrol
/// edilecek" kararı gereği): tüm örnek kullanıcılar (admin, ogretmen1, ogrenci1, danisman1, yonetici1)
/// <c>$6$rounds=...</c> önekli, 119 karakterlik **SHA-512 crypt** (glibc <c>crypt(3)</c>) özetine sahip —
/// bcrypt **değil**. İlk taslakta "Moodle'ın <c>PASSWORD_DEFAULT</c> kullandığı için bcrypt olmalı"
/// varsayımı yapılmıştı; bu varsayım yanlış çıktı ve gerçek veriyle düzeltildi (muhtemelen örnek veri
/// `generator`/CLI betiğiyle oluşturulduğundan PHP'nin <c>password_hash()</c>'i değil, Moodle'ın daha eski
/// <c>auth/manual</c>/CLI kullanıcı oluşturma yolundaki bir crypt() çağrısından geçmiş olabilir — kesin
/// neden bu oturumda araştırılmadı, yalnızca gözlemlenen biçim doğrulandı).</para>
/// </summary>
public sealed class MoodleLegacyPasswordHasher<TUser>(PasswordHasher<TUser> identityHasher) : IPasswordHasher<TUser>
    where TUser : class
{
    public MoodleLegacyPasswordHasher() : this(new PasswordHasher<TUser>()) { }

    public string HashPassword(TUser user, string password) => identityHasher.HashPassword(user, password);

    public PasswordVerificationResult VerifyHashedPassword(TUser user, string hashedPassword, string providedPassword)
    {
        if (!IsLegacyMoodleCryptHash(hashedPassword))
            return identityHasher.VerifyHashedPassword(user, hashedPassword, providedPassword);

        // Crypter.CheckPassword, hashedPassword'deki öneğe (ör. "$6$rounds=...$salt$...") bakarak doğru
        // algoritmayı (burada SHA-512 crypt) seçer, aynı tuz/round sayısıyla yeniden hesaplar ve sabit
        // zamanlı karşılaştırır — glibc crypt(3) doğrulamasının CryptSharp'taki karşılığı.
        return Crypter.CheckPassword(providedPassword, hashedPassword)
            ? PasswordVerificationResult.SuccessRehashNeeded
            : PasswordVerificationResult.Failed;
    }

    /// <summary>
    /// Identity'nin kendi özeti her zaman base64'tür (<c>$</c> içermez); Moodle'ın SHA-512 crypt özeti her
    /// zaman <c>$6$</c> ile başlar ve (round sayısı gösterimine bağlı olarak) 106-123 karakter arasındadır
    /// (sabit bir uzunluk yoktur, tuz ve round sayısı değişken uzunlukta olabilir — bu yüzden bcrypt'teki
    /// gibi tam uzunluk kontrolü yapılmaz, yalnızca önek kontrolü yeterlidir; iki biçim asla çakışmaz).
    /// </summary>
    public static bool IsLegacyMoodleCryptHash(string hashedPassword) =>
        hashedPassword.StartsWith("$6$", StringComparison.Ordinal);
}
