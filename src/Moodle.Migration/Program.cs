using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Moodle.Application.DataMigration;
using Moodle.Infrastructure.DataMigration;
using Npgsql;
using Moodle.Infrastructure.DataMigration.Asg;
using Moodle.Infrastructure.Files;
using Moodle.Infrastructure.DataMigration.Grd;
using Moodle.Application.Files;

// Kullanım:
//   dotnet run --project src/Moodle.Migration -- --source "<moodle pg bağlantısı>" --target "<yeni pg bağlantısı>"
//        [--dry-run] [--only adım1,adım2] [--report-dir ./migration-report]
// Adımlar (IMigrationStep) modüllerin kendi kayıt noktalarından eklenir; bkz. MigrationSteps.Register.
string? Arg(string name) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();

var source = Arg("--source");
var target = Arg("--target");
if (source is null || target is null)
{
    Console.Error.WriteLine("Kullanım: --source <moodle bağlantısı> --target <hedef bağlantısı> [--dry-run] [--only <adımlar>] [--report-dir <klasör>]");
    return 2;
}
var sourceFiles = Arg("--source-filedir");
var targetFiles = Arg("--target-filedir");
var wantsAsg = (Arg("--only") ?? "").Split(',', StringSplitOptions.TrimEntries).Any(n=>n is "asg.grd_file" or "grd.item_backfill");
var archiveDirectory=Arg("--approved-archive-directory");
var withAsg = sourceFiles is not null || targetFiles is not null || wantsAsg || archiveDirectory is not null;
var clamHost = Arg("--clamav-host") ?? "clamav";
var clamPort = 3310;
if (withAsg && (sourceFiles is null || targetFiles is null || !args.Contains("--offline-target") ||
    !int.TryParse(Arg("--clamav-port") ?? "3310", out clamPort) || clamPort is < 1 or > 65535 || string.IsNullOrWhiteSpace(clamHost)))
{
    await Console.Error.WriteLineAsync("ASG aktarımı --source-filedir, --target-filedir ve --offline-target gerektirir; geçerli ClamAV host/port sağlayın.");
    return 2;
}
if (withAsg)
{
    sourceFiles = Path.GetFullPath(sourceFiles!);
    targetFiles = Path.GetFullPath(targetFiles!);
    if (!Directory.Exists(sourceFiles) || sourceFiles == targetFiles ||
        targetFiles.StartsWith(sourceFiles.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
        sourceFiles.StartsWith(targetFiles.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
    {
        await Console.Error.WriteLineAsync("Kaynak filedir var olmalı; kaynak ve hedef dizinleri ayrı ve iç içe olmayan konumlarda olmalıdır.");
        return 2;
    }
}

if(archiveDirectory is not null)
{
    archiveDirectory=Path.GetFullPath(archiveDirectory);
    var paths=new[]{sourceFiles!,targetFiles!,archiveDirectory};
    if(paths.Any(p=>paths.Any(q=>p!=q && p.StartsWith(q.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.Ordinal)))
        || paths.Distinct(StringComparer.Ordinal).Count()!=3)
    { await Console.Error.WriteLineAsync("Arşiv, kaynak filedir ve hedef store ayrı/iç içe olmayan özel dizinlerde olmalıdır.");return 2; }
}

var dryRun = args.Contains("--dry-run");
var reportDir = Arg("--report-dir") ?? "migration-report";

await using var targetSource = NpgsqlDataSource.Create(target);
await using var sourceConn = new NpgsqlConnection(source);
await sourceConn.OpenAsync();

var services = new ServiceCollection();
services.AddSingleton(targetSource);
MigrationSteps.Register(services, target);
if (withAsg)
{
    services.AddSingleton<IFileStore>(new LocalDiskFileStore(new FileStoreOptions(targetFiles!)));
    services.AddSingleton<IVirusScanner>(new ClamAvVirusScanner(new ClamAvOptions { Host = clamHost, Port = clamPort }));
    services.AddAsgGrdFileMigration(new AsgMigrationOptions(sourceFiles!, OfflineTarget: true, ApprovedArchiveDirectory: archiveDirectory));
    services.AddGrdItemBackfillMigration(target,"asg.grd_file");
}
await using var provider = services.BuildServiceProvider();

var realMap = new NpgsqlIdMap(targetSource);
await realMap.EnsureCreatedAsync(default);
IIdMap map = dryRun ? new DryRunIdMap(realMap) : realMap;

var probe = new NpgsqlTargetDataProbe(targetSource, ["AspNetUsers", "crs_courses"]);
// --only a,b : yalnızca bu adımlar ve bağımlı oldukları adımlar çalışır (ör. --only adv.completed_courses).
var all = provider.GetServices<IMigrationStep>().ToList();
var only = Arg("--only");
if (only is not null)
{
    var byName = all.ToDictionary(s => s.Name, StringComparer.Ordinal);
    var wanted = new HashSet<string>(StringComparer.Ordinal);
    void Add(string n)
    {
        if (!byName.TryGetValue(n, out var st)) { Console.Error.WriteLine($"Bilinmeyen adım: {n}. Adımlar: {string.Join(", ", byName.Keys.Order())}"); Environment.Exit(2); }
        if (wanted.Add(n)) foreach (var d in st.DependsOn) Add(d);
    }
    foreach (var n in only.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) Add(n);
    if(wanted.Contains("asg.grd_file"))Add("grd.item_backfill");
    all = all.Where(s => wanted.Contains(s.Name)).ToList();
}
var runner = new MigrationRunner(all, probe);

try
{
    var report = await runner.RunAsync(new MigrationContext(sourceConn, map, dryRun, provider), default);
    Directory.CreateDirectory(reportDir);
    await File.WriteAllTextAsync(Path.Combine(reportDir, "report.md"), report.ToMarkdown());
    await File.WriteAllTextAsync(Path.Combine(reportDir, "report.json"), report.ToJson());
    Console.WriteLine(report.ToMarkdown());
    return report.Success ? 0 : 1;
}
catch (MigrationPlanException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 3;
}

/// <summary>Her modül adımlarını buraya ekler: services.AddSingleton&lt;IMigrationStep, AsgSubmissionsStep&gt;().</summary>
internal static class MigrationSteps
{
    public static void Register(IServiceCollection services, string targetConnection)
    {
        // Hedef DbContext'ler adımlara bağlantı dizesiyle doğrudan verilir (modül yapılandırma değişkenleri gerekmez).
        services.AddDbContext<Moodle.Infrastructure.Auth.AuthDbContext>(o => o.UseNpgsql(targetConnection));
        services.AddDbContext<Moodle.Infrastructure.Courses.CrsDbContext>(o => o.UseNpgsql(targetConnection));
        services.AddDbContext<Moodle.Infrastructure.Advising.AdvDbContext>(o => o.UseNpgsql(targetConnection));
        services.AddSingleton<IMigrationStep, Moodle.Infrastructure.DataMigration.Adv.CourseCompletionsStep>(); // adv.completed_courses
        services.AddAuthCrsMigration(); // auth.users, auth.roles, crs.categories/courses/sections/enrolments
    }
}
