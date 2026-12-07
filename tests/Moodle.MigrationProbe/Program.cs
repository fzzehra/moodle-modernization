using Moodle.MigrationProbe;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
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
if(input.Checkpoint=="prepare-schema")
{
    var connection=input.Target;
    DbContext[] contexts=[
        new Moodle.Infrastructure.Auth.AuthDbContext(new DbContextOptionsBuilder<Moodle.Infrastructure.Auth.AuthDbContext>().UseNpgsql(connection).Options),
        new Moodle.Infrastructure.Courses.CrsDbContext(new DbContextOptionsBuilder<Moodle.Infrastructure.Courses.CrsDbContext>().UseNpgsql(connection).Options),
        new Moodle.Infrastructure.Persistence.MoodleDbContext(new DbContextOptionsBuilder<Moodle.Infrastructure.Persistence.MoodleDbContext>().UseNpgsql(connection).Options),
        new Moodle.Infrastructure.Grading.GrdDbContext(new DbContextOptionsBuilder<Moodle.Infrastructure.Grading.GrdDbContext>().UseNpgsql(connection).Options),
        new FilesDbContext(new DbContextOptionsBuilder<FilesDbContext>().UseNpgsql(connection).Options)];
    try { foreach(var db in contexts)await db.Database.MigrateAsync(); }
    finally { foreach(var db in contexts)await db.DisposeAsync(); }
    Console.WriteLine("schema-prepared");return 0;
}
await using var source=new NpgsqlConnection(input.Source);await source.OpenAsync();
await using var services=new ServiceCollection().AddSingleton<IAsgMigrationCheckpoint>(new Pause(input.Checkpoint)).BuildServiceProvider();
var step=new AsgGrdFileMigrationStep(target,new LocalDiskFileStore(new FileStoreOptions(input.Store)),new(input.Filedir,true,ApprovedArchiveDirectory:input.Archive),input.ClamHost is null?new ControlledCleanScanner():new ClamAvVirusScanner(new ClamAvOptions{Host=input.ClamHost,Port=3310}));
var result=await step.RunAsync(new(source,new NpgsqlIdMap(target),false,services),default);
Console.WriteLine(result.Failed?"failed":"finished");
return result.Failed?1:0;
