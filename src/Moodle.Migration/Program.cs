using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Moodle.Application.DataMigration;
using Moodle.Infrastructure.DataMigration;
using Npgsql;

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
var dryRun = args.Contains("--dry-run");
var reportDir = Arg("--report-dir") ?? "migration-report";

await using var targetSource = NpgsqlDataSource.Create(target);
await using var sourceConn = new NpgsqlConnection(source);
await sourceConn.OpenAsync();

var services = new ServiceCollection();
services.AddSingleton(targetSource);
MigrationSteps.Register(services, target);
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
