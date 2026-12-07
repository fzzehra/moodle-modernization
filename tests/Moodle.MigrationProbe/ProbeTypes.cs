using Moodle.Application.Files;
using Moodle.Infrastructure.DataMigration.Asg;

namespace Moodle.MigrationProbe;

record Input(string Target,string Source,string Store,string Filedir,string Checkpoint,string? Archive=null,string? ClamHost=null);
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
