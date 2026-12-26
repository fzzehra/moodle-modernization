using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Moodle.Application.Files;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Moodle.IntegrationTests")]

namespace Moodle.Infrastructure.DataMigration.Asg;

/// <summary>Explicitly approved, private, content-verified archive. Never substitutes for live product rows.</summary>
internal sealed class AsgMigrationArchive(AsgMigrationOptions options)
{
    public bool Enabled => options.ApprovedArchiveDirectory is not null;
    public HashSet<long> SubmissionIds { get; } = [];
    public HashSet<long> FileIds { get; } = [];
    public Dictionary<string,AsgMigrationContent> Contents { get; } = new(StringComparer.Ordinal);
    private readonly List<JsonObject> d03=[],d09=[],d13=[];
    private AsgMigrationSource? source;
    private static readonly JsonSerializerOptions JsonOptions=new(){WriteIndented=true};
    private static long N(JsonObject row,string field)=>row[field]?.GetValue<long>()??0;
    private static string S(JsonObject row,string field)=>row[field]?.GetValue<string>()??"";
    // Exact known metadata from the Moodle schema. Unknown future fields still fail closed.
    private static readonly Dictionary<string,string> Metadata=new()
    {
        ["assign"]="sendstudentnotifications",
        ["modules"]="cron search visible lastcron",
        ["course_sections"]="name summary visible sequence timemodified summaryformat",
        ["course_modules"]="added score indent visible idnumber groupmode groupingid completion visibleold completionview downloadcontent showdescription completionexpected deletioninprogress completionpassgrade visibleoncoursepage availability enableai",
        ["context"]="path depth locked",
        ["grade_categories"]="path depth hidden droplow keephigh timecreated timemodified aggregateoutcomes aggregateonlygraded",
        ["grade_items"]="display gradepass multfactor plusfactor needsupdate timecreated timemodified idnumber aggregationcoef2",
        ["grade_grades"]="excluded exported rawgrademax rawgrademin deductedmark usermodified feedbackformat aggregationstatus aggregationweight informationformat timecreated",
        ["files"]="pathnamehash"
    };
    public bool CanPreserveField(string table,string field)=>Enabled && Metadata.TryGetValue(table,out var fields) && fields.Split(' ').Contains(field,StringComparer.Ordinal);
    public bool CanPreservePlugin(JsonObject row)=>Enabled &&
        (S(row,"subtype")=="assignfeedback" && S(row,"name")=="enabled" && S(row,"plugin") is "comments" or "editpdf" or "file" or "offline" && S(row,"value") is "0" or "1"
        || S(row,"subtype")=="assignsubmission" && S(row,"plugin")=="comments" && S(row,"name")=="enabled" && S(row,"value")=="0"
        || S(row,"subtype")=="assignsubmission" && S(row,"plugin")=="onlinetext" && S(row,"name") is "wordlimit" or "wordlimitenabled" && S(row,"value")=="0");

    public async Task PrepareAsync(AsgMigrationSource snapshot,CancellationToken ct)
    {
        if(!Enabled)return;
        source=snapshot;
        foreach(var row in snapshot["assign_submission"].Where(r=>S(r,"status")=="new"))
        {
            var id=N(row,"id");
            if(N(row,"groupid")!=0 || N(row,"attemptnumber")!=0 || N(row,"latest")!=1
                || snapshot["assignsubmission_onlinetext"].Any(t=>N(t,"submission")==id && !string.IsNullOrEmpty(S(t,"onlinetext")))
                || snapshot["assignsubmission_file"].Any(f=>N(f,"submission")==id && N(f,"numfiles")!=0)
                || snapshot["files"].Any(f=>S(f,"component")=="assignsubmission_file" && S(f,"filearea")=="submission_files" && N(f,"itemid")==id && S(f,"filename")!="."))
                throw new AsgMigrationBlocked("D03: only empty original new submissions are approved for archival");
            if(!snapshot["assign"].Any(a=>N(a,"id")==N(row,"assignment")))
                throw new AsgMigrationBlocked("D06: archived submission has no source assignment");
            SubmissionIds.Add(id);d03.Add((JsonObject)row.DeepClone());
        }
        foreach(var (table,rows) in snapshot.Tables)
            foreach(var row in rows)
            {
                var fields=row.Where(f=>f.Value is not null && CanPreserveField(table,f.Key)).Select(f=>f.Key).Order(StringComparer.Ordinal).ToArray();
                if(fields.Length>0 || table=="assign_plugin_config" && CanPreservePlugin(row))
                    d09.Add(new(){["table"]=table,["fields"]=JsonSerializer.SerializeToNode(fields),["source"]=row.DeepClone()});
            }
        foreach(var row in snapshot["files"])
        {
            var component=S(row,"component");var area=S(row,"filearea");
            if(!((component=="assignfeedback_editpdf" && area=="stamps") || (component=="mod_resource" && area=="content") || (component=="user" && area=="draft")))continue;
            if(N(row,"referencefileid")!=0)throw new AsgMigrationBlocked("D11: archive cannot invent external file bytes");
            var context=snapshot["context"].SingleOrDefault(c=>N(c,"id")==N(row,"contextid"));
            if(context is null)throw new AsgMigrationBlocked("D06: archived file context missing");
            FileIds.Add(N(row,"id"));
            var record=new JsonObject{["source"]=row.DeepClone(),["context"]=context.DeepClone(),["directory_metadata"]=S(row,"filename")=="."};
            if(S(row,"filename")!=".")
            {
                var content=await ReadContentAsync(row,ct);Contents.TryAdd(content.Sha256,content);
                record["moodle_sha1"]=S(row,"contenthash");record["sha256"]=content.Sha256;record["bytes"]=content.Size;
                record["archive_content"]="blobs/"+content.Sha256;
            }
            else if(N(row,"filesize")!=0)throw new AsgMigrationBlocked("D12: nonempty directory metadata");
            d13.Add(record);
        }
    }

    private async Task<AsgMigrationContent> ReadContentAsync(JsonObject row,CancellationToken ct)
    {
        var sha1=S(row,"contenthash");
        if(sha1.Length!=40 || !sha1.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f'))throw new AsgMigrationBlocked("D12: archive source address invalid");
        var path=Path.Combine(Path.GetFullPath(options.SourceFileDirectory),sha1[..2],sha1[2..4],sha1);
        await using var stream=File.OpenRead(path);
        if(stream.Length!=N(row,"filesize") || stream.Length>options.MaxFileBytes || await AsgMigrationProjection.LegacyMoodleAddressAsync(stream,ct)!=sha1)
            throw new AsgMigrationBlocked("D12: archive source SHA1/size mismatch");
        stream.Position=0;var sha256=Convert.ToHexStringLower(await SHA256.HashDataAsync(stream,ct));
        return new(path,sha256,stream.Length);
    }

    public IReadOnlyList<string> Report(string fingerprint)=>!Enabled?[]:
        [$"D03 approved archive: {d03.Count} original new rows; no live submission invented.",
         $"D09 approved archive: {NotificationCount} assignment notification rows; {d09.Count} metadata/config rows total; unsupported behavior is not activated.",
         $"D13 approved archive: {PhysicalFileCount} files, {d13.Count-PhysicalFileCount} directory metadata rows, {Contents.Count} distinct SHA256 blobs; original Moodle SHA1 retained.",
         $"Private archive format JSON UTF-8 plus content-addressed blobs; location {Path.Combine(Path.GetFullPath(options.ApprovedArchiveDirectory!),fingerprint)}; owner-only directory/file permissions on Unix. Archive integrity does not imply product behavior equivalence."];
    public int NotificationCount=>source?["assign"].Count(r=>r["sendstudentnotifications"] is not null)??0;
    public int PhysicalFileCount=>d13.Count(r=>r["directory_metadata"]!.GetValue<bool>()==false);

    public async Task EnsureAsync(string fingerprint,IVirusScanner scanner,Func<string,Task> checkpoint,CancellationToken ct)
    {
        if(!Enabled)return;
        var root=Path.GetFullPath(options.ApprovedArchiveDirectory!);
        PrepareRoot(root);
        var directory=Path.Combine(root,fingerprint);PrivateDirectory(directory);PrivateDirectory(Path.Combine(directory,"blobs"));
        var manifest=new List<object>();
        foreach(var file in Contents.Values.OrderBy(c=>c.Sha256,StringComparer.Ordinal))
        {
            await using var stream=File.OpenRead(file.SourcePath);
            if(await scanner.ScanAsync(stream,ct)!=VirusScanResult.Clean)throw new AsgMigrationBlocked("FILE: archive malware rejected");
            var bytes=await File.ReadAllBytesAsync(file.SourcePath,ct);
            if(bytes.LongLength!=file.Size || Convert.ToHexStringLower(SHA256.HashData(bytes))!=file.Sha256)throw new AsgMigrationBlocked("D12: source changed while archiving");
            await WriteVerifiedAsync(directory,"blobs/"+file.Sha256,bytes,manifest,ct);
        }
        await checkpoint("after-archive-blobs");
        var payloads=new Dictionary<string,object>{{"source.json",source!.Tables},{"d03.json",d03},{"d09.json",d09},{"d13.json",d13}};
        foreach(var (name,payload) in payloads)
            await WriteVerifiedAsync(directory,name,JsonSerializer.SerializeToUtf8Bytes(payload,JsonOptions),manifest,ct);
        // Verify the archived bytes against each original Moodle address, including deduplicated entries.
        foreach(var row in d13.Where(r=>r["directory_metadata"]!.GetValue<bool>()==false))
        {
            await using var archived=File.OpenRead(Path.Combine(directory,row["archive_content"]!.GetValue<string>()));
            if(await AsgMigrationProjection.LegacyMoodleAddressAsync(archived,ct)!=row["moodle_sha1"]!.GetValue<string>())throw new AsgMigrationBlocked("D12: archived bytes do not match Moodle SHA1");
        }
        await WriteVerifiedAsync(directory,"manifest.json",JsonSerializer.SerializeToUtf8Bytes(new{format="ceren-asg-archive-v1",fingerprint,files=manifest},JsonOptions),[],ct);
        await checkpoint("before-archive-complete");
        await WriteVerifiedAsync(directory,"archive-complete.json",JsonSerializer.SerializeToUtf8Bytes(new{fingerprint,d03_rows=d03.Count,d09_notification_rows=NotificationCount,d09_metadata_rows=d09.Count,d13_files=PhysicalFileCount,d13_directory_rows=d13.Count-PhysicalFileCount,distinct_blobs=Contents.Count},JsonOptions),[],ct);
    }

    internal static void PrepareRoot(string root)
    {
        for(var parent=new DirectoryInfo(root);parent is not null;parent=parent.Parent)
            if(parent.Exists && parent.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new AsgMigrationBlocked("D09: archive parent symbolic link rejected");
        PrivateDirectory(root);
    }

    private static void PrivateDirectory(string path)
    {
        if(File.Exists(path) || Directory.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new AsgMigrationBlocked("D09: archive path must not be a file or symbolic link");
        Directory.CreateDirectory(path);
        if(!OperatingSystem.IsWindows())File.SetUnixFileMode(path,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
    }
    private static async Task WriteVerifiedAsync(string directory,string relative,byte[] bytes,List<object> manifest,CancellationToken ct)
    {
        var path=Path.Combine(directory,relative);
        if(File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new AsgMigrationBlocked("D09: archive entry symbolic link rejected");
        if(!File.Exists(path))
        {
            var temporary=path+".partial-"+Guid.NewGuid().ToString("N");
            var settings=new FileStreamOptions{Mode=FileMode.CreateNew,Access=FileAccess.Write,Share=FileShare.None};
            if(!OperatingSystem.IsWindows())settings.UnixCreateMode=UnixFileMode.UserRead|UnixFileMode.UserWrite;
            await using(var file=new FileStream(temporary,settings)){await file.WriteAsync(bytes,ct);await file.FlushAsync(ct);file.Flush(true);}
            File.Move(temporary,path,false);
        }
        var actual=await File.ReadAllBytesAsync(path,ct);
        if(!bytes.AsSpan().SequenceEqual(actual))throw new AsgMigrationBlocked("D12: existing archive entry differs; never overwritten");
        if(!OperatingSystem.IsWindows())File.SetUnixFileMode(path,UnixFileMode.UserRead|UnixFileMode.UserWrite);
        manifest.Add(new{path=relative,bytes=bytes.LongLength,sha256=Convert.ToHexStringLower(SHA256.HashData(bytes))});
    }
}
