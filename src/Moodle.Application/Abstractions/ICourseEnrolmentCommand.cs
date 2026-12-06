namespace Moodle.Application.Abstractions;

// YZ destekli (Claude Code): docs/ADV-Ortak-Sozlesmeler-v3.md §5.3 ile birebir. Gerçek gerçekleme CRS'dedir
// (Sinem) ve bu aşamada yoktur; geliştirmede Moodle.Infrastructure.Fakes.FakeCourseEnrolmentCommand kullanılır.

/// <param name="EnrolledByUserId">Otomatik onayda öğrencinin kendisi, danışman onayında kararı veren kişi.
/// CRS bu kişinin yetkisini kontrol etmez.</param>
/// <param name="MaxActiveStudents">Çağıran bu değeri ders başına ADV kontenjan kilidini (K1) aldığı ADV
/// transaction'ında okumuş olmalı ve kilidi komut dönene kadar tutmalıdır (sözleşme §6). null = sınırsız.</param>
/// <param name="AllowOverCapacity">K3: yetkili manuel kayıt kontenjanı aşabilir. true ise CapacityReached dönmez;
/// kayıt sınırı aşıyorsa komut uyarı loglar. Kilit protokolü aynıdır.</param>
public sealed record StudentEnrolmentCommand(
    int CourseId, int StudentUserId, int EnrolledByUserId, int? MaxActiveStudents, bool AllowOverCapacity = false);

public enum StudentEnrolmentOutcome
{
    /// <summary>Yeni Student kaydı yazıldı.</summary>
    Enrolled = 1,

    /// <summary>Etkin Student kaydı zaten var; onay sayılır.</summary>
    AlreadyActiveStudent = 2,

    /// <summary>Askıda, süresi geçmiş, henüz başlamamış ya da başka rolde kayıt var; onay SAYILMAZ, hiçbir şey değiştirilmez.</summary>
    ConflictingEnrolment = 3,

    /// <summary>Kilit altındaki sayımda kontenjan dolu (AllowOverCapacity = false iken).</summary>
    CapacityReached = 4,
}

public sealed record ExistingEnrolmentInfo(
    int EnrolmentId, string Role, bool Suspended, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt);

/// <param name="EnrolledAt">Enrolled durumunda dolu. AlreadyActiveStudent durumunda, eski veya aktarılmış
/// kayıtlarda null olabilir.</param>
/// <param name="ActiveStudents">Kilit altındaki K2 sayımı: kontenjandan sayılan kayıtlar (ileri tarihli dahil). Alan adı
/// sözleşme uyumu için korunur.</param>
public sealed record StudentEnrolmentResult(
    StudentEnrolmentOutcome Outcome, int? EnrolmentId, DateTimeOffset? EnrolledAt,
    int ActiveStudents, ExistingEnrolmentInfo? Existing);

/// <summary>
/// CRS (Sinem): öğrenciyi tek örtük manuel yöntemle Student rolüyle kaydeden iç komut.
/// HTTP'ye açılmaz. Yetki kontrolünü ADV yapar; bu komut IAccessPolicy'yi çağırmaz ve
/// course.role.assign yetkisini tekrar kontrol etmez.
/// Tek CRS transaction'ı içinde mevcut CRS ders kilidi (crs_courses satırı FOR UPDATE) alınır, sonra sırasıyla
/// (1) mevcut kayıt, (2) kontenjan (K2: rol Student, askıda değil, süresi dolmamış kayıtlar sayılır; ileri tarihli dahil) kontrol edilir, (3) kayıt eklenir;
/// EnrolledBy ve EnrolledAt yazılır. Komut ADV kontenjan kilidini ALMAZ ve ADV'yi çağırmaz (K1, sözleşme §6):
/// o kilit çağıranın ADV bağlantısındadır; aynı kilidi ikinci bir bağlantıda istemek kendi kendini kilitler.
/// Mevcut kayıt kontrolü kontenjan kontrolünden önce geldiği için tekrar denemeler idempotenttir.
/// Beklenen iş sonuçları exception değil, sonuç olarak döner. Ders yoksa veya silinmekteyse
/// AppException.NotFound; geçersiz girdi AppException.Validation.
/// </summary>
public interface ICourseEnrolmentCommand
{
    Task<StudentEnrolmentResult> EnrolStudentAsync(StudentEnrolmentCommand command, CancellationToken ct = default);
}
