using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Application.Files;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Auth;
using Moodle.Infrastructure.Courses;
using Moodle.Infrastructure.DataMigration;
using Moodle.Infrastructure.DataMigration.Asg;
using Moodle.Infrastructure.Files;
using Moodle.Infrastructure.Grading;
using Moodle.Infrastructure.DataMigration.Grd;
using Moodle.Infrastructure.Persistence;
using Npgsql;
using NpgsqlTypes;
using Testcontainers.PostgreSql;

namespace Moodle.IntegrationTests;

public sealed class AsgMigrationDatabase : IAsyncLifetime
{
    private PostgreSqlContainer? postgres;
    private string connection = string.Empty;

    public async Task InitializeAsync()
    {
        // The hosted Mac job starts its own private Unix-socket cluster.
        if (OperatingSystem.IsMacOS() && Environment.GetEnvironmentVariable("ASG_MAC_SOCKET") is { } socket)
        {
            if (!socket.StartsWith("/private/tmp/asg.", StringComparison.Ordinal)
                || Path.GetDirectoryName(socket) != "/private/tmp"
                || !Directory.Exists(socket) || new DirectoryInfo(socket).LinkTarget is not null)
                throw new InvalidOperationException("Invalid temporary PostgreSQL socket directory.");
            connection = new NpgsqlConnectionStringBuilder
            {
                Host = socket, Database = "postgres", Username = Environment.UserName, Pooling = false
            }.ConnectionString;
            return;
        }

        postgres = new PostgreSqlBuilder("postgres:17").Build();
        await postgres.StartAsync();
        connection = postgres.GetConnectionString();
    }

    public async Task DisposeAsync()
    {
        if (postgres is not null) await postgres.DisposeAsync();
    }

    internal async Task<string> DatabaseAsync()
    {
        var name="migration_"+Guid.NewGuid().ToString("N");
        await using var admin=new NpgsqlConnection(connection);await admin.OpenAsync();
        await using var create=new NpgsqlCommand($"CREATE DATABASE {name}",admin);await create.ExecuteNonQueryAsync();
        return new NpgsqlConnectionStringBuilder(connection){Database=name,Pooling=false}.ConnectionString;
    }
}

public sealed class AsgMigrationTests(AsgMigrationDatabase database) : IClassFixture<AsgMigrationDatabase>
{
    private static readonly int[] ExpectedGradeOrder = [802,803];
    private static readonly string FixtureRoot=Path.Combine(AppContext.BaseDirectory,"MigrationFixtures");
    private static readonly JsonArray Cases=JsonNode.Parse(File.ReadAllText(Path.Combine(FixtureRoot,"fixtures.json")))!["cases"]!.AsArray();
    private static readonly JsonSerializerOptions EvidenceOptions=new(){WriteIndented=true};
    private static readonly string[] Tables=["Assignments","SubmissionRules","Submissions","grd_assignment_grades","grd_categories","grd_items","grd_grades","file_blob","file_entry"];
    public static TheoryData<string> Cases19()
    {
        var result=new TheoryData<string>();foreach(var item in Cases)result.Add(item!["id"]!.GetValue<string>());return result;
    }
    private static JsonObject Case(string id)=>Cases.Single(c=>c!["id"]!.GetValue<string>()==id)!.DeepClone().AsObject();

    [Theory]
    [MemberData(nameof(Cases19))]
    public async Task Real_Postgres_and_store_exercise_all_19_prepared_cases(string id)
    {
        await using var lab=await LabAsync(Case(id));
        var before=await lab.SourceSnapshotAsync();
        var step=lab.Step();
        var dry=await step.RunAsync(lab.Context(true),default);
        Assert.Equal(0,await lab.CountAsync("Assignments"));
        Assert.Equal(0,await lab.JournalCountAsync());
        var blocked=id is "F07" or "F08" or "F11" or "F12" or "F13" or "F14" or "F15" or "F16" or "F17";
        if(blocked)
        {
            Assert.True(dry.Failed,$"{id}: unsupported decision must block");
            var failed=await step.RunAsync(lab.Context(false),default);Assert.True(failed.Failed);
            foreach(var table in Tables)Assert.Equal(0,await lab.CountAsync(table));
            Assert.Empty(await lab.HashesAsync());
            Assert.Equal(before,await lab.SourceSnapshotAsync());
            await EvidenceAsync(id,new{outcome="blocked_without_product_writes",failed,counts=await lab.CountsAsync(),source_sha256=Hash(before),original_design=lab.Case["expected"]!["classification"]});
            return;
        }
        Assert.False(dry.Failed,string.Join(';',dry.Errors));
        if(id=="F19")
        {
            await using var failingServices=new ServiceCollection().AddSingleton<IAsgMigrationCheckpoint>(new Failure("after-staging")).BuildServiceProvider();
            var interrupted=await step.RunAsync(lab.Context(false,failingServices),default);
            Assert.True(interrupted.Failed);Assert.Equal(0,await lab.CountAsync("Assignments"));Assert.Empty(await lab.HashesAsync());
            Assert.Equal(1,await lab.JournalCountAsync());
        }
        var first=await lab.RunnerAsync();Assert.True(first.Success,first.ToJson());
        var expected=id=="F19"?Case("F18")["expected"]!["records"]!.AsObject():lab.Case["expected"]!["records"]!.AsObject();
        await lab.AssertRowsAsync(expected);
        var second=await lab.RunnerAsync();Assert.True(second.Success,second.ToJson());
        var repeated=second.Steps.Single(s=>s.Name==step.Name).Result;
        Assert.Equal(0,repeated.Inserted);Assert.Equal(0,repeated.Updated);
        await lab.AssertRowsAsync(expected);
        Assert.Equal(before,await lab.SourceSnapshotAsync());
        await using var files=lab.Files();Assert.True((await new FileConsistencyChecker(files,lab.Store).CheckAsync()).IsConsistent);
        foreach(var hash in await lab.HashesAsync())
        {
            await using var stream=await lab.Store.OpenReadAsync(hash);Assert.NotNull(stream);
            Assert.Equal(hash,Convert.ToHexStringLower(await SHA256.HashDataAsync(stream)));
        }
        await EvidenceAsync(id,new{outcome=id=="F19"?"handled_interruption_rollback_and_resume_verified":"import_repeat_and_reconciliation_verified",dry,first,second,counts=await lab.CountsAsync(),physical_hashes=await lab.HashesAsync(),source_sha256=Hash(before),source_unchanged=true});
    }

    [Theory]
    [MemberData(nameof(Cases19))]
    public async Task Real_AUTH_CRS_steps_produce_maps_for_all_19_ASG_cases(string id)
    {
        await using var lab=await LabAsync(Case(id),realPrerequisites:true);
        await using var services=new ServiceCollection()
            .AddDbContext<AuthDbContext>(o=>o.UseNpgsql(lab.TargetConnection))
            .AddDbContext<CrsDbContext>(o=>o.UseNpgsql(lab.TargetConnection))
            .AddAuthCrsMigration().BuildServiceProvider();
        var steps=services.GetServices<IMigrationStep>().Append(lab.Step()).ToArray();
        var before=await lab.SourceSnapshotAsync();
        var runner=new MigrationRunner(steps);
        var dry=await runner.RunAsync(lab.Context(true,services),default);
        var first=await runner.RunAsync(lab.Context(false,services),default);
        var own=first.Steps.Single(s=>s.Name=="asg.grd_file").Result;
        var blocked=id is "F07" or "F08" or "F11" or "F12" or "F13" or "F14" or "F15" or "F16" or "F17";
        Assert.Equal(blocked,own.Failed);
        Assert.Equal(blocked,dry.Steps.Single(s=>s.Name=="asg.grd_file").Result.Failed);
        Assert.Equal(501,await lab.Map.FindAsync("crs.sections",501,default));
        Assert.Equal(710,await lab.Map.FindAsync("auth.users",710,default));
        Assert.Equal(41,await lab.Map.FindAsync("crs.courses",41,default));
        Assert.Equal(3,await lab.CountAsync("crs_enrolments"));
        if(blocked) foreach(var table in Tables)Assert.Equal(0,await lab.CountAsync(table));
        else
        {
            Assert.True(first.Success,first.ToJson());
            var expected=id=="F19"?Case("F18")["expected"]!["records"]!.AsObject():lab.Case["expected"]!["records"]!.AsObject();
            await lab.AssertRowsAsync(expected);
            var second=await runner.RunAsync(lab.Context(false,services),default);Assert.True(second.Success,second.ToJson());
            Assert.All(second.Steps,s=>Assert.Equal(0,s.Result.Inserted+s.Result.Updated));
        }
        Assert.Equal(before,await lab.SourceSnapshotAsync());
        await EvidenceAsync("real-upstream-"+id,new{fixture=id,real_steps=steps.Select(s=>s.Name),first,blocked,source_unchanged=true});
    }

    [Fact]
    public async Task Shared_CLI_validates_offline_paths_then_dry_runs_imports_and_repeats()
    {
        await using var lab=await LabAsync(Case("F01"),realPrerequisites:true);
        var configuration=new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var cli=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../src/Moodle.Migration/bin",configuration,"net10.0/Moodle.Migration.dll"));
        Assert.True(File.Exists(cli));
        async Task<int> Run(string label,params string[] extra)
        {
            var start=new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH")??"dotnet")
            {RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true};
            foreach(var arg in new[]{cli,"--source",lab.SourceConnection,"--target",lab.TargetConnection,"--only","asg.grd_file","--report-dir",Path.Combine(lab.Root,label)})start.ArgumentList.Add(arg);
            foreach(var arg in extra)start.ArgumentList.Add(arg);
            using var child=Process.Start(start)!;var stdout=child.StandardOutput.ReadToEndAsync();var stderr=child.StandardError.ReadToEndAsync();
            try { await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(90));await stdout;await stderr;return child.ExitCode; }
            finally { if(!child.HasExited)child.Kill(entireProcessTree:true); }
        }
        var before=await lab.SourceSnapshotAsync();
        var filedir=Path.Combine(FixtureRoot,"filedir");
        Assert.Equal(2,await Run("missing"));
        Assert.Equal(2,await Run("overlap","--source-filedir",filedir,"--target-filedir",filedir,"--offline-target"));
        Assert.False(await lab.Map.AnyAsync(default));
        string[] options=["--source-filedir",filedir,"--target-filedir",Path.Combine(lab.Root,"files"),"--offline-target"];
        Assert.Equal(0,await Run("dry",[..options,"--dry-run"]));
        Assert.False(await lab.Map.AnyAsync(default));Assert.Equal(0,await lab.CountAsync("AspNetUsers"));
        Assert.Equal(0,await Run("first",options));
        await lab.AssertRowsAsync(lab.Case["expected"]!["records"]!.AsObject(),provisioned:true);
        Assert.Equal(0,await Run("second",options));
        await lab.AssertRowsAsync(lab.Case["expected"]!["records"]!.AsObject(),provisioned:true);
        Assert.Equal(before,await lab.SourceSnapshotAsync());
        await EvidenceAsync("shared-cli",new{real_cli_process=true,missing_options_exit=2,overlap_exit=2,dry_exit=0,first_exit=0,second_exit=0,source_unchanged=true});
    }

    [Theory]
    [InlineData("Türkçe literal içerik",true)]
    [InlineData("<strong>HTML</strong>",false)]
    [InlineData("A &amp; B",false)]
    [InlineData("two  spaces",false)]
    [InlineData(" leading",false)]
    [InlineData("line\nbreak",false)]
    [InlineData("https://example.invalid",false)]
    public async Task Literal_HTML_is_copied_verbatim_with_format_provenance_but_rich_content_still_blocks(string text,bool accepted)
    {
        var input=Case("F02");var original=input["source"]!["assignsubmission_onlinetext"]![0]!;
        original["onlineformat"]=1;original["onlinetext"]=text;
        await using var lab=await LabAsync(input);var result=await lab.RunnerAsync();Assert.Equal(accepted,result.Success);
        if(accepted)
        {
            await using var query=lab.Target.CreateCommand("SELECT \"Text\" FROM \"Submissions\"");Assert.Equal(text,(string)(await query.ExecuteScalarAsync())!);
            await using var journal=lab.Target.CreateCommand("SELECT source_snapshot->'assignsubmission_onlinetext'->0->>'onlineformat' FROM migration_asg_batches");Assert.Equal("1",(string)(await journal.ExecuteScalarAsync())!);
            Assert.True((await lab.RunnerAsync()).Success);
        }
        else {Assert.Equal(0,await lab.CountAsync("Submissions"));Assert.Contains(result.Steps.Single(s=>s.Name=="asg.grd_file").Result.Errors,e=>e.Contains("D04",StringComparison.Ordinal));}
        await EvidenceAsync("literal-html-"+(accepted?"supported":Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12]),new{accepted,result,text_unchanged=accepted,format_retained=accepted});
    }

    [Theory]
    [InlineData(false,true)]
    [InlineData(true,false)]
    public async Task Source_grade_order_requires_existing_ID_order_and_keeps_original_sort_metadata(bool reverse,bool accepted)
    {
        var input=Case("F08");var source=input["source"]!;
        foreach(var row in source["grade_items"]!.AsArray()){row!["locked"]=0;row["hidden"]=0;row["sortorder"]=reverse?2:1;}
        foreach(var row in source["grade_grades"]!.AsArray()){row!["locked"]=0;row["overridden"]=0;}
        var copy=source["grade_items"]![0]!.DeepClone();copy["id"]=803;copy["sortorder"]=reverse?1:2;copy["itemname"]="Second synthetic item";source["grade_items"]!.AsArray().Add(copy);
        await using var lab=await LabAsync(input);var result=await lab.RunnerAsync();Assert.Equal(accepted,result.Success);
        if(accepted)
        {
            await using var q=lab.Target.CreateCommand("SELECT array_agg(\"Id\" ORDER BY \"Id\") FROM grd_items");Assert.Equal(ExpectedGradeOrder,(int[])(await q.ExecuteScalarAsync())!);
            await using var j=lab.Target.CreateCommand("SELECT source_snapshot->'grade_items'->0->>'sortorder' FROM migration_asg_batches");Assert.Equal("1",(string)(await j.ExecuteScalarAsync())!);
        }
        else Assert.Equal(0,await lab.CountAsync("grd_items"));
        await EvidenceAsync("grade-order-"+(reverse?"blocked":"preserved"),new{accepted,result});
    }

    [Theory]
    [InlineData("none",true)]
    [InlineData("notifications",false)]
    [InlineData("timelimit",false)]
    [InlineData("anonymous",false)]
    [InlineData("attempts",false)]
    public async Task Only_proven_inactive_assignment_settings_are_supported_and_journaled(string mutation,bool accepted)
    {
        var input=Case("F02");var assignment=input["source"]!["assign"]![0]!;
        foreach(var field in new[]{"timelimit","hidegrader","markercount","blindmarking","gradepenalty","nosubmissions","gradingduedate","markingworkflow","completionsubmit","markinganonymous","markingallocation","sendnotifications","optionalmarkercount","sendlatenotifications","submissionattachments","sendstudentnotifications","teamsubmissiongroupingid","requiresubmissionstatement","preventsubmissionnotingroup","requireallteammemberssubmit","activityformat","revealidentities"})assignment[field]=0;
        assignment["alwaysshowdescription"]=1;assignment["maxattempts"]=1;assignment["attemptreopenmethod"]="untilpass";
        if(mutation=="notifications")assignment["sendstudentnotifications"]=1;
        if(mutation=="timelimit")assignment["timelimit"]=60;
        if(mutation=="anonymous")assignment["blindmarking"]=1;
        if(mutation=="attempts")assignment["maxattempts"]=2;
        await using var lab=await LabAsync(input);var result=await lab.RunnerAsync();Assert.Equal(accepted,result.Success);
        if(accepted)
        {
            await using var q=lab.Target.CreateCommand("SELECT source_snapshot->'assign'->0->>'attemptreopenmethod' FROM migration_asg_batches");Assert.Equal("untilpass",(string)(await q.ExecuteScalarAsync())!);
            Assert.Equal(assignment["id"]!.GetValue<int>(),await lab.Map.FindAsync("asg.assignments",assignment["id"]!.GetValue<int>(),default));
        }
        else {Assert.Equal(0,await lab.CountAsync("Assignments"));Assert.Contains(result.Steps.Single(s=>s.Name=="asg.grd_file").Result.Errors,e=>e.StartsWith("D09:",StringComparison.Ordinal));}
        await EvidenceAsync("inactive-settings-"+mutation,new{accepted,result,original_settings_preserved=accepted});
    }

    [Fact]
    public async Task Decimal_zero_penalty_from_real_Moodle_numeric_scale_is_not_coerced_to_integer()
    {
        var input=Case("F07");input["source"]!["assign_grades"]![0]!["grade"]=25m;
        await using var lab=await LabAsync(input);
        await using(var alter=new NpgsqlCommand("ALTER TABLE m_assign_grades ALTER COLUMN penalty TYPE numeric(10,5)",lab.Source))await alter.ExecuteNonQueryAsync();
        var result=await lab.Step().RunAsync(lab.Context(false),default);Assert.False(result.Failed,string.Join(';',result.Errors));
        await using var q=lab.Target.CreateCommand("SELECT \"Score\" FROM grd_assignment_grades");Assert.Equal(25m,(decimal)(await q.ExecuteScalarAsync())!);
        await EvidenceAsync("moodle-decimal-penalty",new{numeric_scale=5,score_preserved=25,penalty_zero_preserved=true});
    }

    private static JsonObject ArchiveFixture()
    {
        var input=Case("F03");var source=input["source"]!;
        source["assign"]![0]!["sendstudentnotifications"]=1;
        source["assign_plugin_config"]!.AsArray().Add(new JsonObject{["id"]=3,["assignment"]=101,["plugin"]="comments",["subtype"]="assignsubmission",["name"]="enabled",["value"]="0"});
        for(var i=0;i<4;i++)
        {
            var row=source["assign_submission"]![0]!.DeepClone();row["id"]=202+i;row["status"]="new";source["assign_submission"]!.AsArray().Add(row);
        }
        for(var i=0;i<6;i++)
        {
            var row=source["files"]![0]!.DeepClone();row["id"]=501+i;
            row["component"]=i<2?"assignfeedback_editpdf":i<4?"mod_resource":"user";
            row["filearea"]=i<2?"stamps":i<4?"content":"draft";row["itemid"]=900+i;row["filename"]="archive-"+i+".txt";
            source["files"]!.AsArray().Add(row);
        }
        return input;
    }

    [Fact]
    public async Task Approved_archive_preserves_original_states_notifications_bytes_and_metadata_and_repeats()
    {
        var input=ArchiveFixture();await using var lab=await LabAsync(input);var before=await lab.SourceSnapshotAsync();var step=lab.Step(archive:true);
        Assert.False((await step.RunAsync(lab.Context(true),default)).Failed);Assert.False(Directory.Exists(lab.Root+"-archive"));
        var first=await step.RunAsync(lab.Context(false),default);Assert.False(first.Failed,string.Join(';',first.Errors));
        var directory=Assert.Single(Directory.GetDirectories(lab.Root+"-archive"));
        var empty=JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(directory,"d03.json")))!.AsArray();Assert.Equal(4,empty.Count);Assert.All(empty,r=>Assert.Equal("new",r!["status"]!.GetValue<string>()));
        var metadata=JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(directory,"d09.json")))!.AsArray();
        Assert.Contains(metadata,r=>r!["table"]!.GetValue<string>()=="assign" && r["source"]!["sendstudentnotifications"]!.GetValue<int>()==1);
        var files=JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(directory,"d13.json")))!.AsArray();Assert.Equal(6,files.Count);
        foreach(var row in files)
        {
            Assert.True(JsonNode.DeepEquals(input["source"]!["files"]!.AsArray().Single(f=>f!["id"]!.GetValue<int>()==row!["source"]!["id"]!.GetValue<int>()),row!["source"]));
            var bytes=await File.ReadAllBytesAsync(Path.Combine(directory,row["archive_content"]!.GetValue<string>()));Assert.Equal(row["sha256"]!.GetValue<string>(),Convert.ToHexStringLower(SHA256.HashData(bytes)));
        }
        var manifest=await File.ReadAllTextAsync(Path.Combine(directory,"manifest.json"));
        Assert.False((await step.RunAsync(lab.Context(false),default)).Failed);Assert.Equal(manifest,await File.ReadAllTextAsync(Path.Combine(directory,"manifest.json")));
        Assert.Equal(1,await lab.CountAsync("Submissions"));Assert.Equal(1,await lab.CountAsync("file_entry"));Assert.Equal(before,await lab.SourceSnapshotAsync());
        if(!OperatingSystem.IsWindows())Assert.Equal(UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute,File.GetUnixFileMode(directory));
        await EvidenceAsync("archive-approved",new{d03_rows=4,d09_notification_rows=1,d13_files=6,source_unchanged=true,repeat_manifest_unchanged=true,product_counts=await lab.CountsAsync(),first});
        await File.WriteAllTextAsync(Path.Combine(directory,"d03.json"),"tampered");
        var rejected=await step.RunAsync(lab.Context(false),default);Assert.True(rejected.Failed);Assert.Equal("tampered",await File.ReadAllTextAsync(Path.Combine(directory,"d03.json")));
        await EvidenceAsync("archive-tamper",new{rejected=true,not_overwritten=true,product_counts=await lab.CountsAsync()});
    }

    [Theory]
    [InlineData("unknown-field")]
    [InlineData("nonempty-new")]
    [InlineData("bad-file-size")]
    [InlineData("active-comments")]
    [InlineData("hidden-activity")]
    [InlineData("hidden-category")]
    public async Task Archive_approval_does_not_bypass_unapproved_or_corrupt_data(string mutation)
    {
        var input=ArchiveFixture();var source=input["source"]!;
        if(mutation=="unknown-field")source["assign"]![0]!["unapproved_new_feature"]=1;
        if(mutation=="nonempty-new")source["assignsubmission_onlinetext"]!.AsArray().Add(new JsonObject{["id"]=1600,["assignment"]=101,["submission"]=202,["onlinetext"]="Do not discard",["onlineformat"]=0});
        if(mutation=="bad-file-size")source["files"]![1]!["filesize"]=999;
        if(mutation=="active-comments")source["assign_plugin_config"]![2]!["value"]="1";
        if(mutation=="hidden-activity")source["course_modules"]![0]!["visible"]=0;
        if(mutation=="hidden-category")source["grade_categories"]!.AsArray().Add(new JsonObject{["id"]=801,["courseid"]=41,["parent"]=0,["fullname"]="Private category",["aggregation"]=13,["hidden"]=1});
        await using var lab=await LabAsync(input);var result=await lab.Step(archive:true).RunAsync(lab.Context(false),default);Assert.True(result.Failed);
        Assert.All((await lab.CountsAsync()).Values,n=>Assert.Equal(0,n));
        await EvidenceAsync("archive-block-"+mutation,new{blocked=true,product_counts=await lab.CountsAsync()});
    }

    [Theory]
    [InlineData("after-archive-blobs")]
    [InlineData("before-archive-complete")]
    [InlineData("after-commit-before-map")]
    public async Task Real_process_kill_preserves_archive_and_recovers_without_duplicate_product_rows(string checkpoint)
    {
        await using var lab=await LabAsync(ArchiveFixture());
        var configuration=new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var probe=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../Moodle.MigrationProbe/bin",configuration,"net10.0/Moodle.MigrationProbe.dll"));
        var start=new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH")??"dotnet"){RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true};
        start.ArgumentList.Add(probe);using var child=Process.Start(start)!;
        try
        {
            await child.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{Target=lab.TargetConnection,Source=lab.SourceConnection,Store=lab.Root,Filedir=Path.Combine(FixtureRoot,"filedir"),Checkpoint=checkpoint,Archive=lab.Root+"-archive"}));
            Assert.Equal(checkpoint,await child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(45)));child.Kill(true);await child.WaitForExitAsync();Assert.NotEqual(0,child.ExitCode);
            var step=lab.Step(archive:true);var resumed=await step.RunAsync(lab.Context(false),default);Assert.False(resumed.Failed,string.Join(';',resumed.Errors));
            var repeated=await step.RunAsync(lab.Context(false),default);Assert.False(repeated.Failed);Assert.Equal(0,repeated.Inserted);
            var directory=Assert.Single(Directory.GetDirectories(lab.Root+"-archive"));Assert.True(File.Exists(Path.Combine(directory,"archive-complete.json")));
            await EvidenceAsync("archive-kill-"+checkpoint,new{checkpoint,child_exit=child.ExitCode,resumed,repeated,counts=await lab.CountsAsync(),archive_complete=true});
        }
        finally{if(!child.HasExited){child.Kill(true);await child.WaitForExitAsync();}}
    }

    [Fact]
    public async Task Imported_grade_ranges_are_unchanged_and_backfill_runs_only_after_success_without_duplicates()
    {
        var input=Case("F03");var source=input["source"]!;
        var assignment=source["assign"]![0]!.DeepClone();assignment["id"]=102;source["assign"]!.AsArray().Add(assignment);
        var module=source["course_modules"]![0]!.DeepClone();module["id"]=302;module["instance"]=102;source["course_modules"]!.AsArray().Add(module);
        var plugin=source["assign_plugin_config"]![0]!.DeepClone();plugin["id"]=3;plugin["assignment"]=102;source["assign_plugin_config"]!.AsArray().Add(plugin);
        source["grade_items"]!.AsArray().Add(new JsonObject{["id"]=802,["courseid"]=41,["categoryid"]=0,["itemname"]="Original range",["itemtype"]="mod",["itemmodule"]="assign",["iteminstance"]=101,["itemnumber"]=0,["gradetype"]=1,["grademin"]=5,["grademax"]=200,["hidden"]=0,["locked"]=0,["locktime"]=0,["calculation"]="",["sortorder"]=0});
        await using var lab=await LabAsync(input);
        await using var services=new ServiceCollection().AddGrdItemBackfillMigration(lab.TargetConnection,"asg.grd_file").BuildServiceProvider();
        IMigrationStep[] steps=[new Prerequisite("auth.users"),new Prerequisite("auth.roles"),new Prerequisite("crs.courses"),new Prerequisite("crs.sections"),new Prerequisite("crs.enrolments"),lab.Step(),..services.GetServices<IMigrationStep>()];
        var first=await new MigrationRunner(steps).RunAsync(lab.Context(false,services),default);Assert.True(first.Success,first.ToJson());Assert.Equal(1,first.Steps.Single(s=>s.Name=="grd.item_backfill").Result.Inserted);
        await using var q=lab.Target.CreateCommand("SELECT to_jsonb(t)::text FROM grd_items t WHERE \"Id\"=802");var original=(string)(await q.ExecuteScalarAsync())!;var row=JsonNode.Parse(original)!;Assert.Equal(5,row["MinScore"]!.GetValue<decimal>());Assert.Equal(200,row["MaxScore"]!.GetValue<decimal>());
        var second=await new MigrationRunner(steps).RunAsync(lab.Context(false,services),default);Assert.True(second.Success,second.ToJson());Assert.Equal(0,second.Steps.Single(s=>s.Name=="grd.item_backfill").Result.Inserted);Assert.Equal(original,(string)(await q.ExecuteScalarAsync())!);Assert.Equal(2,await lab.CountAsync("grd_items"));
        await EvidenceAsync("archive-grd-backfill",new{first,second,original_range_preserved=true,duplicates=0});
    }

    [Theory]
    [InlineData("after-staging")]
    [InlineData("after-commit-before-map")]
    public async Task Killed_process_recovers_without_duplicate_rows_or_untracked_content(string checkpoint)
    {
        await using var lab=await LabAsync(Case("F18"));
        var configuration=new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var probe=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../Moodle.MigrationProbe/bin",configuration,"net10.0/Moodle.MigrationProbe.dll"));
        Assert.True(File.Exists(probe));
        var start=new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH")??"dotnet")
        {RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true};
        start.ArgumentList.Add(probe);using var child=Process.Start(start)!;
        try
        {
            await child.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{Target=lab.TargetConnection,Source=lab.SourceConnection,Store=lab.Root,Filedir=Path.Combine(FixtureRoot,"filedir"),Checkpoint=checkpoint}));
            Assert.Equal(checkpoint,await child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(45)));
            child.Kill(entireProcessTree:true);await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
            Assert.NotEqual(0,child.ExitCode);
            var productBefore=await lab.CountAsync("Assignments");
            Assert.Equal(checkpoint=="after-staging"?0:1,productBefore);
            Assert.Equal(1,await lab.JournalCountAsync());
            var physical=await lab.HashesAsync();Assert.Single(physical);
            await using(var journal=lab.Target.CreateCommand("SELECT content_manifest::text FROM migration_asg_batches"))
            {
                var tracked=(string)(await journal.ExecuteScalarAsync())!;
                Assert.Contains(physical[0],tracked);
            }
            var resumed=await lab.RunnerAsync();Assert.True(resumed.Success,resumed.ToJson());
            await lab.AssertRowsAsync(Case("F18")["expected"]!["records"]!.AsObject());
            var again=await lab.RunnerAsync();Assert.Equal(0,again.Steps.Single(s=>s.Name=="asg.grd_file").Result.Inserted);
            await EvidenceAsync("kill-"+checkpoint,new{checkpoint,child_exit=child.ExitCode,product_rows_before_resume=productBefore,journal_identified_all_content=true,resumed,counts=await lab.CountsAsync(),hashes=await lab.HashesAsync()});
        }
        finally { if(!child.HasExited){child.Kill(true);await child.WaitForExitAsync();} }
    }

    [Fact]
    public async Task Mapped_references_are_used_and_unowned_target_collisions_are_rejected()
    {
        await using var lab=await LabAsync(Case("F02"),offset:1000);
        var result=await lab.RunnerAsync();Assert.True(result.Success,result.ToJson());
        await using(var verify=lab.Target.CreateCommand("SELECT \"CourseId\",\"SectionId\" FROM \"Assignments\""))
        await using(var rows=await verify.ExecuteReaderAsync()) {Assert.True(await rows.ReadAsync());Assert.Equal(1041,rows.GetInt32(0));Assert.Equal(1501,rows.GetInt32(1));}
        await using(var change=lab.Target.CreateCommand("UPDATE \"Assignments\" SET \"Title\"='existing target value'"))await change.ExecuteNonQueryAsync();
        var collision=await lab.Step().RunAsync(lab.Context(false),default);Assert.True(collision.Failed);
        await using var title=lab.Target.CreateCommand("SELECT \"Title\" FROM \"Assignments\"");Assert.Equal("existing target value",await title.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Positive_and_null_scores_import_exactly_without_approving_sentinel_or_flag_timestamp_loss()
    {
        var input=Case("F07");input["source"]!["assign_grades"]![0]!["grade"]=null;
        input["source"]!["assign_grades"]![1]!["grade"]=12.12345m;
        await using var lab=await LabAsync(input);
        var result=await lab.RunnerAsync();Assert.True(result.Success,result.ToJson());
        await using var q=lab.Target.CreateCommand("SELECT \"Score\" FROM grd_assignment_grades ORDER BY \"Id\"");
        await using var rows=await q.ExecuteReaderAsync();Assert.True(await rows.ReadAsync());Assert.True(rows.IsDBNull(0));Assert.True(await rows.ReadAsync());Assert.Equal(12.12345m,rows.GetDecimal(0));
        await EvidenceAsync("numeric-supported",new{outcome="null_and_five_decimal_score_preserved",result});
    }

    [Theory]
    [InlineData("rich-text","D04")]
    [InlineData("external-reference","D11")]
    [InlineData("submitted-time","D03/D05")]
    [InlineData("empty-new","D03/D05")]
    [InlineData("unsupported-field","D09")]
    [InlineData("precision","D07")]
    [InlineData("grade-timestamp","D08")]
    [InlineData("wrong-owner","D06")]
    public async Task Unapproved_or_invalid_data_is_not_silently_converted(string mutation,string expectedCode)
    {
        var input=Case(mutation is "external-reference" or "wrong-owner"?"F03":mutation=="precision"?"F07":mutation=="grade-timestamp"?"F08":"F02");
        var source=input["source"]!;
        switch(mutation)
        {
            case "rich-text":source["assignsubmission_onlinetext"]![0]!["onlineformat"]=1;source["assignsubmission_onlinetext"]![0]!["onlinetext"]="<strong>Rich text</strong>";break;
            case "external-reference":source["files"]![0]!["referencefileid"]=77;break;
            case "submitted-time":source["assign_submission"]![0]!["status"]="submitted";break;
            case "empty-new":source["assign_submission"]![0]!["status"]="new";source["assignsubmission_onlinetext"]![0]!["onlinetext"]="";break;
            case "precision":source["assign_grades"]![0]!["grade"]=null;source["assign_grades"]![1]!["grade"]=0.123456m;break;
            case "wrong-owner":source["files"]![0]!["userid"]=711;break;
            case "grade-timestamp":source["grade_items"]![0]!["sortorder"]=0;break;
        }
        await using var lab=await LabAsync(input);
        if(mutation=="unsupported-field")
        {await using var c=new NpgsqlCommand("ALTER TABLE m_assign ADD COLUMN unsupported_setting bigint DEFAULT 1",lab.Source);await c.ExecuteNonQueryAsync();}
        var before=await lab.SourceSnapshotAsync();var result=await lab.Step().RunAsync(lab.Context(false),default);
        Assert.True(result.Failed);Assert.Contains(result.Errors,e=>e.Contains(expectedCode,StringComparison.Ordinal));
        Assert.Equal(0,await lab.CountAsync("Assignments"));Assert.Empty(await lab.HashesAsync());Assert.Equal(before,await lab.SourceSnapshotAsync());
        await EvidenceAsync("guard-"+mutation,new{mutation,result,product_rows=0,source_unchanged=true});
    }

    [Fact]
    public async Task Same_size_corrupt_bytes_fail_legacy_SHA1_before_any_target_write()
    {
        await using var lab=await LabAsync(Case("F03"));
        var hash=lab.Case["source"]!["files"]![0]!["contenthash"]!.GetValue<string>();
        var source=Path.Combine(FixtureRoot,"filedir",hash[..2],hash[2..4],hash);
        var root=lab.Root+"-corrupt-source";var path=Path.Combine(root,hash[..2],hash[2..4],hash);Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var data=await File.ReadAllBytesAsync(source);data[0]^=1;await File.WriteAllBytesAsync(path,data);
        var step=new AsgGrdFileMigrationStep(lab.Target,lab.Store,new(root,true),new ControlledScanner());
        var result=await step.RunAsync(lab.Context(false),default);Assert.True(result.Failed);Assert.Contains(result.Errors,e=>e.Contains("SHA1"));
        Assert.Equal(0,await lab.CountAsync("Assignments"));Assert.Empty(await lab.HashesAsync());
        await EvidenceAsync("same-size-sha1-corruption",new{result,source_size=data.Length,product_rows=0});
    }

    [Fact]
    public async Task A_map_to_a_missing_target_user_and_an_inconsistent_owned_ID_are_rejected()
    {
        await using var lab=await LabAsync(Case("F02"));
        await lab.Map.SetAsync("auth.users",710,999,default);
        var missing=await lab.Step().RunAsync(lab.Context(false),default);Assert.True(missing.Failed);
        await lab.Map.SetAsync("auth.users",710,710,default);await lab.Map.SetAsync("asg.assignments",101,999,default);
        var collision=await lab.Step().RunAsync(lab.Context(false),default);Assert.True(collision.Failed);
        Assert.Equal(0,await lab.CountAsync("Assignments"));
    }

    [Fact]
    public async Task Representable_gradebook_visibility_and_final_value_are_preserved_without_recalculation()
    {
        var input=Case("F08");input["source"]!["grade_items"]![0]!["locked"]=0;input["source"]!["grade_items"]![0]!["sortorder"]=0;
        input["source"]!["grade_grades"]![0]!["locked"]=0;input["source"]!["grade_grades"]![0]!["overridden"]=0;
        await using var lab=await LabAsync(input);var result=await lab.RunnerAsync();Assert.True(result.Success,result.ToJson());
        var expected=input["expected"]!["records"]!.DeepClone().AsObject();expected["grd_items"]![0]!["Locked"]=false;expected["grd_grades"]![0]!["Locked"]=false;expected["grd_grades"]![0]!["Overridden"]=false;
        await lab.AssertRowsAsync(expected);
        var repeated=await lab.RunnerAsync();Assert.Equal(0,repeated.Steps.Single(s=>s.Name=="asg.grd_file").Result.Inserted);
        await EvidenceAsync("gradebook-supported",new{result,repeated,counts=await lab.CountsAsync(),flags_and_final_not_recalculated=true});
    }

    [Theory]
    [InlineData("single",true)]
    [InlineData("ambiguous",false)]
    [InlineData("wrong-user",false)]
    public async Task Submitted_time_requires_a_unique_real_event_with_matching_identity_and_context(string variant,bool accepted)
    {
        var input=Case("F02");input["source"]!["assign_submission"]![0]!["status"]="submitted";
        await using var lab=await LabAsync(input);
        await using(var events=new NpgsqlCommand("""
            CREATE TABLE m_logstore_standard_log(id bigint,objectid bigint,userid bigint,contextid bigint,courseid bigint,timecreated bigint,eventname text,objecttable text);
            INSERT INTO m_logstore_standard_log VALUES (1,201,710,901,41,1700000005,'\mod_assign\event\assessable_submitted','assign_submission');
            """,lab.Source))await events.ExecuteNonQueryAsync();
        if(variant=="ambiguous") {await using var extra=new NpgsqlCommand("INSERT INTO m_logstore_standard_log SELECT 2,objectid,userid,contextid,courseid,timecreated+1,eventname,objecttable FROM m_logstore_standard_log",lab.Source);await extra.ExecuteNonQueryAsync();}
        if(variant=="wrong-user") {await using var wrong=new NpgsqlCommand("UPDATE m_logstore_standard_log SET userid=711",lab.Source);await wrong.ExecuteNonQueryAsync();}
        var result=await lab.Step().RunAsync(lab.Context(false),default);Assert.Equal(!accepted,result.Failed);
        if(accepted)
        {
            var expected=input["expected"]!["records"]!.DeepClone().AsObject();expected["Submissions"]![0]!["Status"]="submitted";expected["Submissions"]![0]!["SubmittedAt"]="2023-11-14T22:13:25Z";
            await lab.AssertRowsAsync(expected);
        }
        else Assert.Equal(0,await lab.CountAsync("Assignments"));
        await EvidenceAsync("submission-event-"+variant,new{variant,result,accepted,source_event_used_instead_of_timemodified=accepted});
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Malware_or_unavailable_scanner_never_accepts_content(bool unavailable)
    {
        await using var lab=await LabAsync(Case("F03"));
        var result=await lab.Step(new ControlledScanner(VirusScanResult.Infected,unavailable)).RunAsync(lab.Context(false),default);
        Assert.True(result.Failed);Assert.Equal(0,await lab.CountAsync("Assignments"));Assert.Empty(await lab.HashesAsync());
    }

    [RealClamAvFact]
    public async Task Migration_scans_real_clean_and_EICAR_content_before_store_and_product_commit()
    {
        var scanner=new ClamAvVirusScanner(new(){Host=Environment.GetEnvironmentVariable("CLAMAV_TEST_HOST")!});
        await using(var clean=await LabAsync(Case("F03")))
        {
            var result=await clean.Step(scanner).RunAsync(clean.Context(false),default);Assert.False(result.Failed,string.Join(';',result.Errors));
            await clean.AssertRowsAsync(Case("F03")["expected"]!["records"]!.AsObject());
        }
        var input=Case("F03");var eicar=Encoding.ASCII.GetBytes("X5O!P%@AP[4\\PZX54(P^)7CC)7}$"+"EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*");
        var hash=Convert.ToHexStringLower(SHA1.HashData(eicar)); // Moodle address only.
        input["source"]!["files"]![0]!["contenthash"]=hash;input["source"]!["files"]![0]!["filesize"]=eicar.Length;
        await using var infected=await LabAsync(input);
        var root=infected.Root+"-quarantine-source";var path=Path.Combine(root,hash[..2],hash[2..4],hash);Directory.CreateDirectory(Path.GetDirectoryName(path)!);await File.WriteAllBytesAsync(path,eicar);
        var step=new AsgGrdFileMigrationStep(infected.Target,infected.Store,new(root,true),scanner);
        var denied=await step.RunAsync(infected.Context(false),default);Assert.True(denied.Failed);Assert.Contains(denied.Errors,e=>e.Contains("malware"));
        Assert.Equal(0,await infected.CountAsync("Assignments"));Assert.Empty(await infected.HashesAsync());
        await EvidenceAsync("real-clamav",new{clean_import_passed=true,eicar_denied_before_store=true,denied,product_rows_after_eicar=0});
    }

    [Theory]
    [InlineData("m_; DROP TABLE m_assign;--")]
    [InlineData("m_\"")]
    public async Task SQL_identifier_injection_is_rejected_before_read_or_write(string prefix)
    {
        await using var lab=await LabAsync(Case("F02"));var before=await lab.SourceSnapshotAsync();
        var step=new AsgGrdFileMigrationStep(lab.Target,lab.Store,new(Path.Combine(FixtureRoot,"filedir"),true,prefix),new ControlledScanner());
        var result=await step.RunAsync(lab.Context(false),default);Assert.True(result.Failed);Assert.Contains(result.Errors,e=>e.Contains("prefix"));
        Assert.Equal(before,await lab.SourceSnapshotAsync());Assert.Equal(0,await lab.CountAsync("Assignments"));
    }

    [Fact]
    public async Task SQL_metacharacters_in_source_values_are_preserved_as_data()
    {
        var input=Case("F02");input["source"]!["assign"]![0]!["name"]="Robert'); DROP TABLE Assignments;--";
        input["expected"]!["records"]!["Assignments"]![0]!["Title"]=input["source"]!["assign"]![0]!["name"]!.DeepClone();
        await using var lab=await LabAsync(input);var result=await lab.RunnerAsync();Assert.True(result.Success,result.ToJson());
        await lab.AssertRowsAsync(input["expected"]!["records"]!.AsObject());
    }

    private async Task<Lab> LabAsync(JsonObject input,int offset=0,bool realPrerequisites=false)
    {
        var targetConnection=await database.DatabaseAsync();var sourceConnection=await database.DatabaseAsync();
        var lab=new Lab(input,NpgsqlDataSource.Create(targetConnection),new(sourceConnection),Path.Combine(AsgArchivePathTests.PhysicalTemp(),"ceren-asg-migration-"+Guid.NewGuid().ToString("N")),targetConnection,sourceConnection);
        await lab.Source.OpenAsync();
        await using(var auth=new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseNpgsql(targetConnection).Options))
        {
            await auth.Database.MigrateAsync();
            if(!realPrerequisites) foreach(var id in new[]{710,711,720})auth.Users.Add(new AppUser{Id=id+offset,UserName="synthetic"+id,NormalizedUserName="SYNTHETIC"+id,SecurityStamp=Guid.NewGuid().ToString()});
            await auth.SaveChangesAsync();
        }
        await using(var crs=new CrsDbContext(new DbContextOptionsBuilder<CrsDbContext>().UseNpgsql(targetConnection).Options))
        {
            await crs.Database.MigrateAsync();if(!realPrerequisites) {crs.Categories.Add(new(){Id=1,Name="Synthetic"});
            crs.Courses.Add(new(){Id=41+offset,CategoryId=1,FullName="Synthetic",ShortName="SYN101"});
            crs.Sections.Add(new(){Id=501+offset,CourseId=41+offset,Name="Synthetic"});
            await crs.SaveChangesAsync();}
        }
        await using(var asg=new MoodleDbContext(new DbContextOptionsBuilder<MoodleDbContext>().UseNpgsql(targetConnection).Options))await asg.Database.MigrateAsync();
        await using(var grd=new GrdDbContext(new DbContextOptionsBuilder<GrdDbContext>().UseNpgsql(targetConnection).Options))await grd.Database.MigrateAsync();
        await using(var files=lab.Files())await files.Database.MigrateAsync();
        await lab.Map.EnsureCreatedAsync(default);
        if(!realPrerequisites) {foreach(var id in new[]{710,711,720})await lab.Map.SetAsync("auth.users",id,id+offset,default);
        await lab.Map.SetAsync("crs.courses",41,41+offset,default);await lab.Map.SetAsync("crs.sections",501,501+offset,default);}
        foreach(var (name,rows) in input["source"]!.AsObject())
        {
            var all=Cases.SelectMany(c=>c!["source"]![name]!.AsArray()).Where(r=>r is not null).Concat(rows!.AsArray()).SelectMany(r=>r!.AsObject()).ToList();
            var fields=all.Select(p=>p.Key).Distinct().ToList();if(!fields.Contains("id"))fields.Add("id");
            var types=fields.ToDictionary(f=>f,f=>new[]{"grade","rawgrade","finalgrade","grademin","grademax","penalty","aggregationcoef","aggregationcoef2"}.Contains(f)?"numeric":new[]{"referencefileid","parent","iteminstance","categoryid"}.Contains(f)||all.Any(p=>p.Key==f && p.Value is JsonValue v && (v.TryGetValue<JsonElement>(out var e) && e.ValueKind==JsonValueKind.Number || v.TryGetValue<long>(out _) || v.TryGetValue<int>(out _) || v.TryGetValue<decimal>(out _)))?"bigint":"text");
            await using(var create=new NpgsqlCommand($"CREATE TABLE m_{name} ("+string.Join(',',fields.Select(f=>$"\"{f}\" {types[f]}"))+")",lab.Source))await create.ExecuteNonQueryAsync();
            foreach(var row in rows!.AsArray())
            {
                await using var insert=new NpgsqlCommand($"INSERT INTO m_{name} SELECT * FROM jsonb_populate_record(NULL::m_{name},$1)",lab.Source);
                insert.Parameters.AddWithValue(NpgsqlDbType.Jsonb,row!.ToJsonString());await insert.ExecuteNonQueryAsync();
            }
        }
        if(realPrerequisites)
        {
            await using var setup=new NpgsqlCommand("""
                CREATE TABLE m_user(id bigint,username text,password text,firstname text,lastname text,email text,suspended bigint,deleted bigint,auth text,confirmed bigint);
                INSERT INTO m_user SELECT id,'synthetic'||id,'','Synthetic','Fixture','',0,0,'manual',1 FROM unnest(ARRAY[710,711,720]) id;
                CREATE TABLE m_course_categories(id bigint,name text,parent bigint,depth bigint);
                INSERT INTO m_course_categories VALUES(1,'Synthetic',0,1);
                CREATE TABLE m_course(id bigint,category bigint,fullname text,shortname text,idnumber text,visible bigint,startdate bigint,enddate bigint);
                INSERT INTO m_course VALUES(41,1,'Synthetic','SYN101','',1,0,0);
                ALTER TABLE m_course_sections ADD COLUMN name text;
                CREATE TABLE m_config(name text,value text);
                CREATE TABLE m_role(id bigint,shortname text);
                INSERT INTO m_role VALUES(1,'student'),(2,'editingteacher');
                INSERT INTO m_context(id,contextlevel,instanceid) VALUES(9999950,50,41);
                CREATE TABLE m_role_assignments(id bigint,roleid bigint,userid bigint,contextid bigint);
                INSERT INTO m_role_assignments VALUES(1,1,710,9999950),(2,1,711,9999950),(3,2,720,9999950);
                CREATE TABLE m_enrol(id bigint,courseid bigint);
                INSERT INTO m_enrol VALUES(1,41);
                CREATE TABLE m_user_enrolments(id bigint,enrolid bigint,userid bigint,status bigint,timestart bigint,timeend bigint,timecreated bigint,modifierid bigint,timemodified bigint);
                INSERT INTO m_user_enrolments SELECT id,1,uid,0,0,0,1700000000,720,1700000000 FROM (VALUES(1,710),(2,711),(3,720)) v(id,uid);
                """,lab.Source);await setup.ExecuteNonQueryAsync();
        }
        return lab;
    }

    private static string Hash(string value)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static async Task EvidenceAsync(string name,object value)
    {
        var directory=Environment.GetEnvironmentVariable("ASG_MIGRATION_EVIDENCE_DIR");if(directory is null)return;
        Directory.CreateDirectory(directory);await File.WriteAllTextAsync(Path.Combine(directory,name+".json"),JsonSerializer.Serialize(value,EvidenceOptions));
    }
    private sealed class Failure(string checkpoint):IAsgMigrationCheckpoint
    {public Task ReachedAsync(string point,CancellationToken ct)=>point==checkpoint?Task.FromException(new IOException("Controlled staging interruption")):Task.CompletedTask;}
    private sealed class ControlledScanner(VirusScanResult result=VirusScanResult.Clean,bool unavailable=false):IVirusScanner
    {public Task<VirusScanResult> ScanAsync(Stream content,CancellationToken ct)=>unavailable?Task.FromException<VirusScanResult>(new IOException("Controlled scanner unavailable")):Task.FromResult(result);}
    private sealed class Prerequisite(string name):IMigrationStep
    {
        public string Name=>name;public IReadOnlyList<string> DependsOn=>[];
        public Task<MigrationStepResult> RunAsync(MigrationContext ctx,CancellationToken ct)=>Task.FromResult(MigrationStepResult.Empty);
    }
    private sealed class Lab(JsonObject input,NpgsqlDataSource target,NpgsqlConnection source,string root,string targetConnection,string sourceConnection):IAsyncDisposable
    {
        public JsonObject Case=>input;public NpgsqlDataSource Target=>target;public NpgsqlConnection Source=>source;public string Root=>root;
        public string TargetConnection=>targetConnection;public string SourceConnection=>sourceConnection;
        public readonly NpgsqlIdMap Map=new(target);
        public readonly LocalDiskFileStore Store=new(new FileStoreOptions(root));
        private readonly ServiceProvider services=new ServiceCollection().BuildServiceProvider();
        public AsgGrdFileMigrationStep Step(IVirusScanner? scanner=null,bool archive=false)=>new(target,Store,new(Path.Combine(FixtureRoot,"filedir"),true,ApprovedArchiveDirectory:archive?root+"-archive":null),scanner??new ControlledScanner());
        public MigrationContext Context(bool dry,ServiceProvider? alternate=null)=>new(source,dry?new DryRunIdMap(Map):Map,dry,alternate??services);
        public Task<MigrationReport> RunnerAsync()=>new MigrationRunner([new Prerequisite("auth.users"),new Prerequisite("crs.courses"),new Prerequisite("auth.roles"),new Prerequisite("crs.sections"),new Prerequisite("crs.enrolments"),Step()]).RunAsync(Context(false),default);
        public FilesDbContext Files()=>new(new DbContextOptionsBuilder<FilesDbContext>().UseNpgsql(targetConnection).Options);
        public async Task<int> CountAsync(string table){await using var c=target.CreateCommand($"SELECT count(*)::int FROM \"{table}\"");return (int)(await c.ExecuteScalarAsync())!;}
        public async Task<int> JournalCountAsync(){await using var c=target.CreateCommand("SELECT to_regclass('migration_asg_batches') IS NOT NULL");return (bool)(await c.ExecuteScalarAsync())!?await CountAsync("migration_asg_batches"):0;}
        public async Task<Dictionary<string,int>> CountsAsync(){var result=new Dictionary<string,int>();foreach(var t in Tables)result[t]=await CountAsync(t);return result;}
        public async Task<List<string>> HashesAsync(){var hashes=new List<string>();await foreach(var h in Store.ListHashesAsync())hashes.Add(h);return hashes;}
        public async Task<string> SourceSnapshotAsync()
        {
            var snapshot=new Dictionary<string,string>();foreach(var name in input["source"]!.AsObject().Select(p=>p.Key))
            {await using var c=new NpgsqlCommand($"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY id),'[]'::jsonb)::text FROM m_{name} t",source);snapshot[name]=(string)(await c.ExecuteScalarAsync())!;}
            return JsonSerializer.Serialize(snapshot);
        }
        public async Task AssertRowsAsync(JsonObject expected,bool provisioned=false)
        {
            foreach(var table in Tables)
            {
                await using var c=target.CreateCommand($"SELECT coalesce(jsonb_agg(to_jsonb(t)),'[]'::jsonb)::text FROM \"{table}\" t");
                var actual=JsonNode.Parse((string)(await c.ExecuteScalarAsync())!)!.AsArray();var wanted=expected[table]!.AsArray();
                if(provisioned && table=="grd_items" && wanted.Count==0)
                {
                    var item=Assert.Single(actual)!;
                    Assert.Equal(101,item["AssignmentId"]!.GetValue<int>());Assert.Equal(0,item["MinScore"]!.GetValue<decimal>());Assert.Equal(100,item["MaxScore"]!.GetValue<decimal>());
                    continue;
                }
                Assert.Equal(wanted.Count,actual.Count);
                foreach(var row in wanted)
                {
                    await using var compare=target.CreateCommand($"SELECT EXISTS(SELECT 1 FROM \"{table}\" t CROSS JOIN jsonb_populate_record(NULL::\"{table}\",$1) p WHERE to_jsonb(t)=to_jsonb(p))");
                    compare.Parameters.AddWithValue(NpgsqlDbType.Jsonb,row!.ToJsonString());Assert.True((bool)(await compare.ExecuteScalarAsync())!,table+": metadata/content differs");
                }
            }
        }
        public async ValueTask DisposeAsync(){await services.DisposeAsync();await source.DisposeAsync();await target.DisposeAsync();}
    }
}
