using Moodle.Application.Abstractions;

namespace Moodle.Application.Auth;

/// <summary>
/// Rol, bağlam ve yetenek modeli (AUTH-FR-02, 03, 07; WBS-1 §4.1, WBS-2 §3.1.4). Saf mantık: veritabanı,
/// HTTP veya EF Core'a bağımlı değildir, bu yüzden <c>Moodle.UnitTests</c>'te doğrudan test edilir.
/// Gerçek <c>IAccessPolicy</c> gerçeklemesi (<c>Moodle.Infrastructure.Auth.AuthAccessPolicy</c>) yalnızca
/// kullanıcının sistem rollerini ve ders bağlamındaki rolünü toplar, kararı burada verdirir.
/// </summary>
public static class CapabilityRules
{
    /// <summary>PLAN-FR-05: başka bir öğrencinin planını görüntüleme (danışman ataması dışında, ör. yönetici).</summary>
    public const string PlanViewAll = "plan.viewall";

    // ADV K4 (WBS-4–7 ekip kararı, 05.12.2026): isimler Sinem'in ADV 1 önerisiyle birebir. "Danışman" bir
    // ders-bağlamı rolü değil, öğrenci-danışman ataması (ADV'nin kendi verisi, henüz yok); bu yüzden
    // adv.request.create/decide tek başına Evaluate(capability, systemRoles, courseRole) ile
    // değerlendirilemez — PlanAuthorization'ın bugün ADV verisi gelene kadar yaptığı gibi, çağıran taraf
    // bu iki yeteneği sistem rolü kontrolünden SONRA ayrıca ADV'nin öğrenci-danışman atama verisiyle
    // (ör. gerçek AdvisorAssignment / bugünkü IAdvisorAssignmentQuery) birleştirmelidir. Yalnızca
    // adv.prerequisite.manage/adv.capacity.manage aşağıda tam değerlendirilir (ders bağlamından bağımsız,
    // yönetici/öğretmen yetkisi yeterli).
    public const string AdvRequestCreate = "adv.request.create";
    public const string AdvRequestDecide = "adv.request.decide";
    public const string AdvPrerequisiteManage = "adv.prerequisite.manage";
    public const string AdvCapacityManage = "adv.capacity.manage";

    public const string SiteAdmin = "SiteAdmin";
    public const string Manager = "Manager";
    public const string EditingTeacher = "EditingTeacher";
    public const string Teacher = "Teacher";
    public const string Student = "Student";

    /// <summary>
    /// Bilinen tüm yetenek adları (WBS-2 §3.1.3 <c>GET /auth/permissions</c> için). Tek kaynak burasıdır;
    /// diğer modüller (CRS, GRD) kendi uçlarında bu listedeki adları kullanır.
    /// </summary>
    public static IReadOnlyList<string> KnownCapabilities { get; } =
    [
        "category.view", "category.manage",
        "course.view", "course.content.view", "course.viewhidden", "course.create", "course.update", "course.delete",
        "enrolment.view", "enrolment.create", "enrolment.update", "enrolment.delete",
        "course.role.assign",
        "course.role.assign:" + EditingTeacher, "course.role.assign:" + Teacher, "course.role.assign:" + Student,
        "grade.edit", "grade.view", "grade.viewall",
        "mod/assign:view", "mod/assign:submit", "mod/assign:grade", "mod/assign:addinstance", "moodle/course:manageactivities",
        PlanViewAll,
        AdvRequestCreate, AdvRequestDecide, AdvPrerequisiteManage, AdvCapacityManage,
    ];

    /// <param name="capability">Yetenek adı (ör. <c>course.update</c>, <c>course.role.assign:Teacher</c>).</param>
    /// <param name="systemRoles">Kullanıcının sistem geneli rolleri (ASP.NET Identity rolleri).</param>
    /// <param name="courseRole">
    /// Bağlam bir ders veya derse bağlı bir kaynaksa kullanıcının o dersteki etkin rolü
    /// (<see cref="EditingTeacher"/>/<see cref="Teacher"/>/<see cref="Student"/>); kayıtlı değilse <c>null</c>.
    /// Bağlam site veya kategori düzeyindeyse çağıran <c>null</c> geçer.
    /// </param>
    public static bool Evaluate(string capability, IReadOnlySet<string> systemRoles, string? courseRole)
    {
        var isSiteManager = systemRoles.Contains(SiteAdmin) || systemRoles.Contains(Manager);
        var isEditingTeacher = courseRole == EditingTeacher;
        var isAnyTeacher = courseRole is EditingTeacher or Teacher;
        var isEnrolled = courseRole is not null;

        return capability switch
        {
            "mod/assign:view" => isSiteManager || isEnrolled,
            "mod/assign:submit" => courseRole == Student,
            "mod/assign:grade" => isSiteManager || isAnyTeacher,
            "mod/assign:addinstance" or "moodle/course:manageactivities" => isSiteManager || isEditingTeacher,
            // Herkese açık: kategori listesi ve görünür ders listesi gizli değildir (WBS-1 §4.1 ile uyumlu;
            // Moodle'da da misafir/öğrenci kategori ve görünür dersleri görebilir).
            "category.view" => true,
            "course.view" => true,
            // AUTH-BR-14: ders içeriği (ör. bölümler) oturumla değil, o dersteki etkin kayıtla açılır;
            // site yöneticisi kayıtsız da görür (Moodle require_login($course) ve moodle/course:view).
            "course.content.view" => isSiteManager || isEnrolled,

            // Site/kategori düzeyi yönetim: yalnızca yönetici (site yöneticisi veya manager).
            "category.manage" => isSiteManager,
            "course.create" => isSiteManager,
            "course.delete" => isSiteManager,

            // Gizli ders ve katılımcı listesi: yönetici veya dersin herhangi bir öğretmeni (AUTH-FR-03).
            "course.viewhidden" => isSiteManager || isAnyTeacher,
            "enrolment.view" => isSiteManager || isAnyTeacher,

            // Ders ayarları ve kayıt yönetimi: yönetici veya dersin düzenleme yetkili öğretmeni.
            // Moodle'da enrol/manual:enrol ve moodle/course:update yalnızca manager+editingteacher'a
            // açıktır (düzenleme yetkisiz "teacher" archetype'ı hariç) — bkz. WBS-1 §4.1.4, §4.4.7.
            "course.update" => isSiteManager || isEditingTeacher,
            "course.managefiles" => isSiteManager || isEditingTeacher,
            "enrolment.create" => isSiteManager || isEditingTeacher,
            "enrolment.update" => isSiteManager || isEditingTeacher,
            "enrolment.delete" => isSiteManager || isEditingTeacher,
            "course.role.assign" => isSiteManager || isEditingTeacher,

            // Öğrenci rolü atamak öğretmenin günlük işidir; öğretmenlik rolü vermek yöneticiye özeldir.
            "course.role.assign:" + Student => isSiteManager || isEditingTeacher,
            "course.role.assign:" + Teacher => isSiteManager,
            "course.role.assign:" + EditingTeacher => isSiteManager,

            // Notlandırma: yönetici veya dersin herhangi bir öğretmeni (editing veya değil) girebilir/görebilir
            // (GRD-FR-01, FR-03; Moodle'da mod/assign:grade her iki öğretmen archetype'ına da açıktır).
            "grade.edit" => isSiteManager || isAnyTeacher,
            "grade.viewall" => isSiteManager || isAnyTeacher,

            // Kişisel not raporu: dersin kayıtlı herhangi bir katılımcısı kendi notunu görebilir (GRD-FR-02).
            "grade.view" => isSiteManager || isEnrolled,

            // PLAN-FR-05: başka bir öğrencinin planını görme (öğrenci bağlamı, ders değil) yalnızca site
            // yöneticisine açıktır; danışman erişimi PlanAuthorization'da ayrıca (ADV verisiyle) denetlenir.
            PlanViewAll => isSiteManager,

            // ADV K4: ön şart/kontenjan tanımlama ders bağlamından bağımsız, öğretmen veya yönetici işi
            // (Moodle'da da bu tür ayarlar düzenleme yetkisiyle sınırlı değil). adv.request.create/decide
            // burada KASITLI olarak yok — yukarıdaki yorum ve bilinmeyen-yetenek varsayılanı geçerli: çağıran
            // taraf ADV'nin öğrenci-danışman atama verisiyle ayrıca karar vermeli.
            AdvPrerequisiteManage or AdvCapacityManage => isSiteManager || isAnyTeacher,

            // Bilinmeyen yetenek: güvenli taraf, yalnızca yönetici (AUTH-NFR-02: yetkisiz erişim reddedilir).
            _ => isSiteManager,
        };
    }
}
