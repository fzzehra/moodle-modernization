using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Infrastructure.DataMigration;
using Npgsql;

// Kullanım:
//   dotnet run --project src/Moodle.Migration -- --source "<moodle pg bağlantısı>" --target "<yeni pg bağlantısı>"
//        [--dry-run] [--report-dir ./migration-report]
// Adımlar (IMigrationStep) modüllerin kendi kayıt noktalarından eklenir; bkz. MigrationSteps.Register.
string? Arg(string name) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();

var source = Arg("--source");
var target = Arg("--target");
if (source is null || target is null)
{
    Console.Error.WriteLine("Kullanım: --source <moodle bağlantısı> --target <hedef bağlantısı> [--dry-run] [--report-dir <klasör>]");
    return 2;
}
var dryRun = args.Contains("--dry-run");
var reportDir = Arg("--report-dir") ?? "migration-report";

await using var targetSource = NpgsqlDataSource.Create(target);
await using var sourceConn = new NpgsqlConnection(source);
await sourceConn.OpenAsync();

var services = new ServiceCollection();
services.AddSingleton(targetSource);
MigrationSteps.Register(services);
await using var provider = services.BuildServiceProvider();

var realMap = new NpgsqlIdMap(targetSource);
await realMap.EnsureCreatedAsync(default);
IIdMap map = dryRun ? new DryRunIdMap(realMap) : realMap;

var probe = new NpgsqlTargetDataProbe(targetSource, ["AspNetUsers", "crs_courses"]);
var runner = new MigrationRunner(provider.GetServices<IMigrationStep>(), probe);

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
    public static void Register(IServiceCollection services)
    {
        // Henüz adım yok; iskelet. İlk adım auth.users (WBS-4 §4 sonraki PR).
    }
}
