using System.Reflection;

namespace Moodle.UnitTests;

/// <summary>
/// Katman kurallarını denetler (WBS-2 §2.2). Bağımlılık yönü içeriye doğrudur:
/// Api → Application/Infrastructure/Web, Infrastructure → Application → Domain.
/// Bir kural bozulursa derleme sırasında değil, bu testte yakalanır (K13).
/// </summary>
public class ArchitectureTests
{
    private static IReadOnlySet<string> MoodleRefs(Assembly a) =>
        a.GetReferencedAssemblies()
         .Select(n => n.Name!)
         .Where(n => n.StartsWith("Moodle.", StringComparison.Ordinal))
         .ToHashSet();

    [Fact]
    public void Domain_hicbir_katmana_bagli_degildir() =>
        Assert.Empty(MoodleRefs(typeof(Moodle.Application.Abstractions.ContextRef).Assembly)
            .Except(["Moodle.Domain"]));

    [Fact]
    public void Application_yalnizca_Domaine_baglidir()
    {
        var refs = MoodleRefs(typeof(Moodle.Application.Abstractions.ICurrentUser).Assembly);
        Assert.True(refs.IsSubsetOf(new HashSet<string> { "Moodle.Domain" }),
            "Application yalnızca Domain'e bağlanabilir: " + string.Join(", ", refs));
    }

    [Fact]
    public void Infrastructure_Api_ve_Webe_bagli_degildir()
    {
        var refs = MoodleRefs(typeof(Moodle.Infrastructure.DependencyInjection).Assembly);
        Assert.DoesNotContain("Moodle.Api", refs);
        Assert.DoesNotContain("Moodle.Web", refs);
    }

    [Fact]
    public void Web_diger_Moodle_katmanlarina_bagli_degildir()
    {
        // Arayüz yalnızca API'yi (HTTP) bilir; iş mantığına ve veri erişimine doğrudan erişmez.
        var refs = MoodleRefs(typeof(Moodle.Web.Routes).Assembly);
        Assert.Empty(refs);
    }

    [Fact]
    public void ADV_sozlesmeleri_sozlesmedeki_katmanlardadir()
    {
        // docs/ADV-Ortak-Sozlesmeler-v3.md §3–§5: varlıklar ve enum'lar Domain'de, ortak arayüzler Application'da.
        var domain = typeof(Moodle.Domain.Advising.EnrolmentRequest).Assembly;
        Assert.All(new[]
        {
            typeof(Moodle.Domain.Advising.PrerequisiteRule), typeof(Moodle.Domain.Advising.CourseCapacity),
            typeof(Moodle.Domain.Advising.CompletedCourse), typeof(Moodle.Domain.Advising.AdvisorAssignment),
            typeof(Moodle.Domain.Advising.PrerequisiteKind), typeof(Moodle.Domain.Advising.EnrolmentRequestStatus),
            typeof(Moodle.Domain.Advising.CompletionSource),
        }, t => Assert.Same(domain, t.Assembly));

        var application = typeof(Moodle.Application.Abstractions.ICurrentUser).Assembly;
        Assert.All(new[]
        {
            typeof(Moodle.Application.Abstractions.IPrerequisiteQuery), typeof(Moodle.Application.Abstractions.ICapacityQuery),
            typeof(Moodle.Application.Abstractions.ICourseEnrolmentCommand), typeof(Moodle.Application.Advising.IEnrolmentRequestService),
            typeof(Moodle.Application.Advising.IAdvisorDecisionService),
        }, t => Assert.True(t.IsInterface && t.Assembly == application, t.FullName));
    }

    [Fact]
    public void Application_EF_Core_gibi_veri_erisim_paketlerine_bagli_degildir()
    {
        var names = typeof(Moodle.Application.Abstractions.ICurrentUser).Assembly
            .GetReferencedAssemblies().Select(n => n.Name!);
        Assert.DoesNotContain(names, n => n.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                                          || n.StartsWith("Npgsql", StringComparison.Ordinal));
    }

    [Fact]
    public void Migration_araci_Api_ve_Webe_bagli_degildir()
    {
        // Aktarım aracı (WBS-4) konsol uygulamasıdır; yalnızca Application ve Infrastructure'ı bilir.
        var asm = System.Reflection.Assembly.Load("Moodle.Migration");
        var refs = MoodleRefs(asm);
        Assert.DoesNotContain("Moodle.Api", refs);
        Assert.DoesNotContain("Moodle.Web", refs);
    }

    private static bool IsNtfNamespace(string? ns) =>
        ns is not null && (ns.StartsWith("Moodle.Application.Notifications", StringComparison.Ordinal)
            || ns.StartsWith("Moodle.Domain.Notifications", StringComparison.Ordinal)
            || ns.StartsWith("Moodle.Infrastructure.Notifications", StringComparison.Ordinal)
            || ns.StartsWith("Moodle.Api.Notifications", StringComparison.Ordinal));

    private static IEnumerable<Type> Related(MemberInfo m) => m switch
    {
        MethodInfo mi => new[] { mi.ReturnType }.Concat(mi.GetParameters().Select(p => p.ParameterType)),
        PropertyInfo pi => [pi.PropertyType],
        FieldInfo fi => [fi.FieldType],
        ConstructorInfo ci => ci.GetParameters().Select(p => p.ParameterType),
        _ => [],
    };

    private static IEnumerable<Type> Flatten(Type t) =>
        t.IsGenericType ? t.GetGenericArguments().SelectMany(Flatten).Prepend(t) : [t];

    private static IEnumerable<MemberInfo> OwnMembers(Type type) =>
        type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => m is MethodInfo or PropertyInfo or FieldInfo or ConstructorInfo);

    [Fact]
    public void Diger_moduller_Notifications_ad_alanini_dogrudan_kullanmaz()
    {
        // docs/NTF-Ortak-Olay-Sozlesmesi.md §2, §8: modüller NTF'yi tanımaz, yalnız IDomainEventPublisher ile olay yayınlar.
        var assemblies = new[]
        {
            typeof(Moodle.Application.Abstractions.ICurrentUser).Assembly,
            typeof(Moodle.Infrastructure.DependencyInjection).Assembly,
        };
        var offenders = new List<string>();
        foreach (var asm in assemblies)
        foreach (var type in asm.GetTypes().Where(t => !IsNtfNamespace(t.Namespace)))
        foreach (var member in OwnMembers(type))
        foreach (var related in Related(member).SelectMany(Flatten).Where(t => IsNtfNamespace(t.Namespace)))
            offenders.Add($"{type.FullName}.{member.Name} -> {related.FullName}");
        Assert.Empty(offenders);
    }

    // Modül -> o modülün kendi DbContext'i (src/Moodle.Infrastructure/<Klasör>/<X>DbContext.cs).
    // EventsDbContext kasıtlı dışarıda: ortak olay altyapısı, tüm modüllerin paylaştığı tek tablo.
    private static readonly Dictionary<string, Type> ModuleDbContexts = new()
    {
        ["ADV"] = typeof(Moodle.Infrastructure.Advising.AdvDbContext),
        ["AUTH"] = typeof(Moodle.Infrastructure.Auth.AuthDbContext),
        ["CRS"] = typeof(Moodle.Infrastructure.Courses.CrsDbContext),
        ["FILE"] = typeof(Moodle.Infrastructure.Files.FilesDbContext),
        ["GRD"] = typeof(Moodle.Infrastructure.Grading.GrdDbContext),
        ["NTF"] = typeof(Moodle.Infrastructure.Notifications.NtfDbContext),
        ["ASG"] = typeof(Moodle.Infrastructure.Persistence.MoodleDbContext), // tarihsel ad; ASG'nin tablolarını taşır.
    };

    // AssignmentStore ASG'nindir ama tarihsel olarak paylaşılan Persistence klasöründe durur; ad alanından anlaşılmaz.
    private static string? OwningModule(Type type) =>
        RootType(type) == typeof(Moodle.Infrastructure.Persistence.AssignmentStore) ? "ASG" : OwningModule(type.Namespace);

    private static string? OwningModule(string? ns) => ns switch
    {
        null => null,
        _ when ns.StartsWith("Moodle.Infrastructure.Advising", StringComparison.Ordinal) => "ADV",
        _ when ns.StartsWith("Moodle.Infrastructure.Auth", StringComparison.Ordinal) => "AUTH",
        _ when ns.StartsWith("Moodle.Infrastructure.Courses", StringComparison.Ordinal) => "CRS",
        _ when ns.StartsWith("Moodle.Infrastructure.Files", StringComparison.Ordinal) => "FILE",
        _ when ns.StartsWith("Moodle.Infrastructure.Grading", StringComparison.Ordinal) => "GRD",
        _ when ns.StartsWith("Moodle.Infrastructure.Notifications", StringComparison.Ordinal) => "NTF",
        _ when ns.StartsWith("Moodle.Infrastructure.Assignments", StringComparison.Ordinal) => "ASG",
        _ => null, // paylaşılan altyapı (Abstractions, Events, Persistence, Fakes, Migration, ...): bu kuralın dışında.
    };

    // docs/mimari/C4-diyagramlari.md "Arayüz kuralının istisnaları" (Seray, 27.12.2026): her modül diğerinin
    // arayüzünü çağırmalıdır (WBS-2 §2.2), ama bu sınıflar performans/pratiklik için DbContext'i doğrudan alır.
    // Yeni bir doğrudan erişim buraya eklenmeden main'e giremez; mevcutları arayüze taşımak ayrı bir iştir.
    private static readonly HashSet<(string Type, string DbContext)> KnownCrossModuleDbContextExceptions = new()
    {
        ("Moodle.Infrastructure.Advising.AdvCompletionManagementService", "CrsDbContext"),
        ("Moodle.Infrastructure.Advising.AdvCompletionManagementService", "AuthDbContext"),
        ("Moodle.Infrastructure.Advising.AdvCourseAdvisingSettingsService", "CrsDbContext"),
        ("Moodle.Infrastructure.Advising.AdvAdvisorDecisionService", "CrsDbContext"),
        ("Moodle.Infrastructure.Advising.AdvCapacityQuery", "CrsDbContext"),
        ("Moodle.Infrastructure.Advising.AdvCourseDeletionGuard", "CrsDbContext"),
        ("Moodle.Infrastructure.Advising.AdvCourseDeletedExtension", "CrsDbContext"),
        ("Moodle.Infrastructure.Advising.AdvCourseLifecycleLock", "CrsDbContext"),
        ("Moodle.Infrastructure.Advising.AdvPrerequisiteQuery", "CrsDbContext"),
        ("Moodle.Infrastructure.Advising.AdvEnrolmentRequestService", "CrsDbContext"),
        ("Moodle.Infrastructure.Advising.AdvPrerequisiteManagementService", "CrsDbContext"),
        ("Moodle.Infrastructure.Advising.AdvSampleSeedContributor", "AuthDbContext"),
        ("Moodle.Infrastructure.Advising.AdvStudentCapacityGate", "CrsDbContext"),
        ("Moodle.Infrastructure.Assignments.AsgCourseDeletedExtension", "FilesDbContext"),
        ("Moodle.Infrastructure.Assignments.AsgSampleSeedContributor", "CrsDbContext"),
        ("Moodle.Infrastructure.Persistence.AssignmentStore", "FilesDbContext"),
        ("Moodle.Infrastructure.Files.CourseFilesSeedContributor", "CrsDbContext"),
        ("Moodle.Infrastructure.Grading.GrdUserNameQuery", "AuthDbContext"),
        ("Moodle.Infrastructure.Grading.GrdCourseDeletedExtension", "MoodleDbContext"),
    };

    // Derleyici üretimi iç içe tipleri (birincil kurucu alanları, async durum makineleri, lambda görüntü
    // sınıfları) dışarıdan görünen en dıştaki kullanıcı tipine indirger; tek bir gerçek bağımlılık bu
    // tiplerde birden çok üyeye yayılabilir (ör. hem kurucu parametresi hem yakalanan alan).
    private static Type RootType(Type t)
    {
        while (t.DeclaringType is { } outer) t = outer;
        return t;
    }

    [Fact]
    public void Moduller_baska_modulun_DbContextini_belgelenmemis_sekilde_kullanmaz()
    {
        var infrastructure = typeof(Moodle.Infrastructure.DependencyInjection).Assembly;
        var found = new HashSet<(string Type, string DbContext, string Module, string Foreign)>();
        foreach (var type in infrastructure.GetTypes())
        {
            var ownModule = OwningModule(type);
            if (ownModule is null) continue;
            foreach (var member in OwnMembers(type))
            foreach (var related in Related(member).SelectMany(Flatten))
            {
                var foreignModule = ModuleDbContexts
                    .FirstOrDefault(kv => kv.Value == related && kv.Key != ownModule).Key;
                if (foreignModule is null) continue;
                found.Add((RootType(type).FullName!, related.Name, ownModule, foreignModule));
            }
        }
        var staleExceptions = new HashSet<(string, string)>(KnownCrossModuleDbContextExceptions);
        var newOffenders = new List<string>();
        foreach (var (type, dbContext, ownModule, foreignModule) in found)
            if (!staleExceptions.Remove((type, dbContext)))
                newOffenders.Add($"{type} -> {dbContext} ({foreignModule} modülünün DbContext'i, {ownModule} içinden)");

        Assert.Empty(newOffenders);
        // Listede artık olmayan (düzeltilmiş) istisnaları da görünür kıl: sessizce büyüyen bir allowlist olmasın.
        Assert.Empty(staleExceptions.Select(e => $"Artık yok, listeden silinebilir: {e.Item1} -> {e.Item2}"));
    }
}
