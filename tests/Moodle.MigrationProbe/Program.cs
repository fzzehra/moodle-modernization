using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Application.Files;
using Moodle.Infrastructure.DataMigration;
using Moodle.Infrastructure.DataMigration.Asg;
using Moodle.Infrastructure.Files;
using Npgsql;

// Test-only child process. Ephemeral credentials arrive through stdin, never arguments or output.
var input=JsonSerializer.Deserialize<Input>(await Console.In.ReadLineAsync() ?? throw new InvalidOperationException())!;
await using var target=NpgsqlDataSource.Create(input.Target);
await using var source=new NpgsqlConnection(input.Source);await source.OpenAsync();
await using var services=new ServiceCollection().AddSingleton<IAsgMigrationCheckpoint>(new Pause(input.Checkpoint)).BuildServiceProvider();
var step=new AsgGrdFileMigrationStep(target,new LocalDiskFileStore(new FileStoreOptions(input.Store)),new(input.Filedir,true),new ControlledCleanScanner());
var result=await step.RunAsync(new(source,new NpgsqlIdMap(target),false,services),default);
Console.WriteLine(result.Failed?"failed":"finished");
return result.Failed?1:0;

record Input(string Target,string Source,string Store,string Filedir,string Checkpoint);
sealed class ControlledCleanScanner:IVirusScanner
{public Task<VirusScanResult> ScanAsync(Stream content,CancellationToken ct)=>Task.FromResult(VirusScanResult.Clean);}
sealed class Pause(string checkpoint) : IAsgMigrationCheckpoint
{
    public async Task ReachedAsync(string point,CancellationToken ct)
    {
        if(point!=checkpoint)return;
        Console.WriteLine(point);await Console.Out.FlushAsync(ct);
        await Task.Delay(Timeout.Infinite,ct);
    }
}
