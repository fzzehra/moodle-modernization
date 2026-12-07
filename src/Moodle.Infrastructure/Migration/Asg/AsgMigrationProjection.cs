using System.Security.Cryptography;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;
using Moodle.Application.DataMigration;
using Moodle.Application.Files;

namespace Moodle.Infrastructure.DataMigration.Asg;

internal sealed record AsgMigrationRow(string Table, string Entity, long SourceId, JsonObject Values, string[] Keys);
internal sealed record AsgMigrationContent(string SourcePath, string Sha256, long Size);
internal sealed class AsgMigrationProjection(MigrationContext ctx, AsgMigrationOptions options)
{
    public AsgMigrationArchive Archive { get; } = new(options);
    public long ReservedSubmissionId { get; private set; }
    public List<AsgMigrationRow> Rows { get; } = [];
    public Dictionary<string, AsgMigrationContent> Contents { get; } = new(StringComparer.Ordinal);
    private readonly Dictionary<long, int> assignments = [], courses = [];
    private readonly Dictionary<long, JsonObject> submissions = [];
    private readonly HashSet<(long, long)> learnerAssignments = [];
    private static long N(JsonObject row, string name) => row[name]?.GetValue<long>() ?? 0;
    private static string S(JsonObject row, string name) => row[name]?.GetValue<string>() ?? "";
    private static bool B(JsonObject row, string name) => N(row, name) == 1;
    private static DateTimeOffset? Time(long seconds, bool nullable = true) => nullable && seconds == 0 ? null : DateTimeOffset.FromUnixTimeSeconds(seconds);
    private static int Id(long value) => value is > 0 and < int.MaxValue ? (int)value : throw new AsgMigrationBlocked("D06: invalid identity");
    private static JsonObject Value(params (string Key, object? Value)[] fields) => new(fields.Select(f => KeyValuePair.Create(f.Key, JsonSerializer.SerializeToNode(f.Value))));
    private void Add(string table, string entity, long sourceId, JsonObject row, params string[] keys) =>
        Rows.Add(new(table, entity, sourceId, row, keys.Length == 0 ? ["Id"] : keys));
    private async Task<int> Map(string entity, long id, CancellationToken ct) => Id(await ctx.IdMap.FindAsync(entity, id, ct) ?? throw new AsgMigrationBlocked($"D06: missing {entity} #{id}"));
    private static void Require(bool test, string reason) { if (!test) throw new AsgMigrationBlocked(reason); }
    private static decimal? Score(JsonObject row, string name)
    {
        if (row[name] is null) return null;
        var value = row[name]!.GetValue<decimal>();
        Require(value >= 0 && value <= 99999.99999m && decimal.Round(value, 5) == value, "D07: score/sentinel/precision decision required");
        return value;
    }

    public async Task BuildAsync(AsgMigrationSource source, CancellationToken ct)
    {
        await Archive.PrepareAsync(source,ct);
        ReservedSubmissionId=source["assign_submission"].Select(r=>N(r,"id")).DefaultIfEmpty().Max();
        ValidateFields(source);
        ValidateGradeOrder(source);
        foreach(var row in source["assign"]) await BuildAssignmentAsync(row,source,ct);
        foreach(var row in source["assign_submission"].Where(r=>!Archive.SubmissionIds.Contains(N(r,"id")))) await BuildSubmissionAsync(row,source,ct);
        Require(source["assignsubmission_onlinetext"].All(r=>submissions.ContainsKey(N(r,"submission"))) && source["assignsubmission_file"].All(r=>submissions.ContainsKey(N(r,"submission"))),"D06: orphan submission plugin");
        foreach(var row in source["assign_user_flags"]) await BuildRuleAsync(row,source,ct);
        foreach(var row in source["assign_grades"]) await BuildAssignmentGradeAsync(row,source,ct);
        await CategoriesAsync(source,ct);
        foreach(var row in source["grade_items"]) await BuildGradeItemAsync(row,source,ct);
        foreach(var row in source["grade_grades"]) await BuildLearnerGradeAsync(row,source,ct);
        await FilesAsync(source,ct);
        Require(Rows.All(r=>r.Entity=="" || r.SourceId>0),"D06: invalid source row identity");
    }

    // No HTML decoding, trimming, sanitizing or rendering is introduced. Only literal HTML
    // whose rendered text is unchanged is supported; original format and bytes remain in source_snapshot.
    private static bool SupportedText(JsonObject row,string textField,string formatField)
    {
        var text=S(row,textField);var format=N(row,formatField);
        if(text.Contains("@@PLUGINFILE@@",StringComparison.Ordinal))return false;
        if(format==0 || format==2)return true;
        return format==1 && text==text.Trim() && !text.Contains("  ",StringComparison.Ordinal)
            && !text.Any(c=>c is '<' or '>' or '&' or '@' || char.IsControl(c) || char.IsWhiteSpace(c) && c!=' ')
            && !text.Contains("://",StringComparison.Ordinal) && !text.Contains("www.",StringComparison.OrdinalIgnoreCase);
    }

    private static void ValidateGradeOrder(AsgMigrationSource source)
    {
        foreach(var course in source["grade_items"].GroupBy(r=>N(r,"courseid")))
        {
            var items=course.ToList();
            if(items.All(r=>N(r,"sortorder")==0))continue; // Existing fixture/default: no source order is declared.
            Require(items.All(r=>N(r,"sortorder")>0) && items.Select(r=>N(r,"sortorder")).Distinct().Count()==items.Count
                && items.OrderBy(r=>N(r,"id")).Select(r=>N(r,"id")).SequenceEqual(items.OrderBy(r=>N(r,"sortorder")).Select(r=>N(r,"id"))),
                "D09: source grade order differs from existing target ID order; no renumbering or silent reordering");
        }
    }

    private static bool InactiveAssignmentSetting(JsonObject row,string field)
    {
        // Exact no-op/equivalent source settings only. Every original value stays in source_snapshot.
        // Enabling any absent target feature still blocks; an arbitrary unknown zero is not accepted.
        return field switch
        {
            "activityformat" => N(row,field)==0 && string.IsNullOrEmpty(S(row,"activity")),
            "alwaysshowdescription" => N(row,field)==1, // Existing UI always displays instructions.
            "maxattempts" => N(row,field)==1, // Existing target supports exactly Attempt=0.
            "attemptreopenmethod" => N(row,"maxattempts")==1 && S(row,field) is "none" or "manual" or "untilpass",
            "revealidentities" => N(row,"blindmarking")==0 && N(row,field) is 0 or 1,
            "timelimit" or "hidegrader" or "markercount" or "blindmarking" or "gradepenalty" or
            "nosubmissions" or "gradingduedate" or "markingworkflow" or "completionsubmit" or
            "markinganonymous" or "markingallocation" or "sendnotifications" or "optionalmarkercount" or
            "sendlatenotifications" or "submissionattachments" or "sendstudentnotifications" or
            "teamsubmissiongroupingid" or "requiresubmissionstatement" or "preventsubmissionnotingroup" or
            "requireallteammemberssubmit" => N(row,field)==0,
            _ => false
        };
    }

    private void ValidateFields(AsgMigrationSource source)
    {
        foreach (var (table, rows) in source.Tables)
        {
            var allowed = AllowedFields[table].Split(' ').ToHashSet(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                var unsupported=row.FirstOrDefault(field=>!allowed.Contains(field.Key) && field.Value is not null && !(table=="assign" && InactiveAssignmentSetting(row,field.Key)) && !Archive.CanPreserveField(table,field.Key));
                if(unsupported.Key is { } fieldName)
                    throw new AsgMigrationBlocked($"D09: unrepresented source field {table}.{fieldName}; no value discarded");
            }
        }
    }

    private async Task BuildAssignmentAsync(JsonObject row,AsgMigrationSource source,CancellationToken ct)
    {
        var id = Id(N(row,"id")); var course = await Map("crs.courses", N(row,"course"), ct);
        var moduleIds = source["modules"].Where(m => S(m,"name")=="assign").Select(m => N(m,"id")).ToHashSet();
        var modules = source["course_modules"].Where(m => moduleIds.Contains(N(m,"module")) && N(m,"instance")==id && N(m,"course")==N(row,"course")).ToList();
        Require(modules.Count==1, $"D06: assignment #{id} module relationship");
        var section = source["course_sections"].SingleOrDefault(s => N(s,"id")==N(modules[0],"section"));
        Require(section is not null && N(section,"course")==N(row,"course"), $"D06: assignment #{id} section relationship");
        var sectionId = await Map("crs.sections", N(section!,"id"), ct);
        if(Archive.Enabled)
        {
            Require(modules[0]["visible"] is null || N(modules[0],"visible")==1,"D09: hidden activity cannot silently become visible");
            Require(modules[0]["availability"] is null || S(modules[0],"availability")=="","D09: activity availability policy is not representable");
            Require(section!["visible"] is null || N(section,"visible")==1,"D09: hidden section cannot silently become visible");
        }
        Require(N(row,"teamsubmission")==0, $"D02: assignment #{id} group submission");
        Require(N(row,"submissiondrafts") is 0 or 1,"D09: unsupported confirmation flag");
        var gradeMaximum=Score(row,"grade");
        Require(gradeMaximum is not null,"D07: missing assignment grading mode");
        Require(gradeMaximum==100 || gradeMaximum==0 || source["grade_items"].Any(i=>S(i,"itemtype")=="mod" && N(i,"iteminstance")==id && Score(i,"grademax")==gradeMaximum),"D07: assignment maximum has no matching target grade item");
        Require(SupportedText(row,"intro","introformat"), $"D04: assignment #{id} rich text");
        Require(!string.IsNullOrWhiteSpace(S(row,"name")), "D09: empty assignment title");
        var plugins = source["assign_plugin_config"].Where(p => N(p,"assignment")==id).ToList();
        Require(plugins.All(p => S(p,"subtype")=="assignsubmission" && S(p,"name")=="enabled" && (S(p,"plugin") is "file" or "onlinetext") && (S(p,"value") is "0" or "1") || Archive.CanPreservePlugin(p)), "D09: unsupported plugin/configuration");
        var types = plugins.Where(p=>S(p,"subtype")=="assignsubmission" && S(p,"name")=="enabled" && (S(p,"plugin") is "file" or "onlinetext") && S(p,"value")=="1").Select(p=>S(p,"plugin")=="file"?"file":"text").Distinct().OrderBy(t=>t=="text"?0:1).ToArray();
        Require(types.Length>0, "D09: no supported submission type");
        var opens=N(row,"allowsubmissionsfromdate");var due=N(row,"duedate");var cutoff=N(row,"cutoffdate");
        Require((opens==0||due==0||opens<=due)&&(due==0||cutoff==0||due<=cutoff)&&(opens==0||cutoff==0||opens<=cutoff),"D09: invalid assignment dates");
        assignments[id]=id;courses[id]=course;
        Add("Assignments","asg.assignments",id,Value(("Id",id),("CourseId",course),("SectionId",sectionId),("Title",S(row,"name")),("Instructions",S(row,"intro")),
            ("OpensAt",Time(opens)),("DueAt",Time(due)),("CutoffAt",Time(cutoff)),("RequiresConfirmation",B(row,"submissiondrafts")),("EnabledSubmissionTypes",types),("Version",1L)));

    }

    private async Task BuildSubmissionAsync(JsonObject row,AsgMigrationSource source,CancellationToken ct)
    {
        var id=Id(N(row,"id"));var assignment=Id(N(row,"assignment"));
        Require(assignments.ContainsKey(assignment), "D06: missing submission assignment");
        Require(N(row,"groupid")==0, $"D02: submission #{id} group");
        Require(N(row,"attemptnumber")==0 && N(row,"latest")==1 && learnerAssignments.Add((assignment,N(row,"userid"))), $"D01: submission #{id} attempts");
        var submittedAt=SubmissionTime(row,source);
        var texts=source["assignsubmission_onlinetext"].Where(t=>N(t,"submission")==id).ToList();
        Require(texts.Count<=1 && texts.All(t=>N(t,"assignment")==assignment && SupportedText(t,"onlinetext","onlineformat")), "D04: unsupported submission text");
        var text=texts.Count==0?"":S(texts[0],"onlinetext");
        var files=source["files"].Where(f=>S(f,"component")=="assignsubmission_file" && S(f,"filearea")=="submission_files" && N(f,"itemid")==id && S(f,"filename")!=".").ToList();
        var count=source["assignsubmission_file"].Where(f=>N(f,"submission")==id).ToList();
        Require(count.Count<=1 && count.All(f=>N(f,"assignment")==assignment && N(f,"numfiles")==files.Count) && (files.Count==0||count.Count==1), "D12: declared file count mismatch");
        Require(!string.IsNullOrWhiteSpace(text)||files.Count>0, "D03: empty submission");
        var user=await Map("auth.users",N(row,"userid"),ct);
        var output=Value(("Id",id),("AssignmentId",assignment),("LearnerId",user),("Attempt",0),("FileCount",files.Count),("Status",S(row,"status")),("Text",text),("SubmittedAt",submittedAt),("UpdatedAt",Time(N(row,"timemodified"),false)),("Version",1L));
        submissions[id]=output;Add("Submissions","asg.submissions",id,output);

    }

    private static DateTimeOffset? SubmissionTime(JsonObject row,AsgMigrationSource source)
    {
        if(S(row,"status")=="draft")return null;
        Require(S(row,"status")=="submitted","D03/D05: unsupported submission state");
        var events=source["assign_submission_events"].Where(e=>N(e,"objectid")==N(row,"id")).ToList();
        Require(events.Count==1,"D03/D05: missing or ambiguous submission event");
        var witnessed=events[0];
        var assignment=source["assign"].Single(a=>N(a,"id")==N(row,"assignment"));
        var context=source["context"].SingleOrDefault(c=>N(c,"id")==N(witnessed,"contextid"));
        Require(N(witnessed,"userid")==N(row,"userid") && N(witnessed,"courseid")==N(assignment,"course") && N(witnessed,"timecreated")>0,"D05: submission event identity/course/time mismatch");
        Require(context is not null && N(context,"contextlevel")==70 && source["course_modules"].Any(m=>N(m,"id")==N(context,"instanceid") && N(m,"instance")==N(row,"assignment")),"D05: submission event context mismatch");
        return Time(N(witnessed,"timecreated"),false);
    }

    private async Task BuildRuleAsync(JsonObject row,AsgMigrationSource source,CancellationToken ct)
    {
        var a=Id(N(row,"assignment"));Require(assignments.ContainsKey(a),"D06: rule assignment");
        Require(N(row,"mailed")==0 && S(row,"workflowstate")=="", "D09: unsupported workflow flags");
        Require(N(row,"locked") is 0 or 1,"D08: unsupported rule lock flag");
        Add("SubmissionRules","",N(row,"id"),Value(("AssignmentId",a),("LearnerId",await Map("auth.users",N(row,"userid"),ct)),("Locked",B(row,"locked")),("ExtendedUntil",Time(N(row,"extensionduedate")))),"AssignmentId","LearnerId");

    }

    private async Task BuildAssignmentGradeAsync(JsonObject row,AsgMigrationSource source,CancellationToken ct)
    {
        var a=Id(N(row,"assignment"));Require(assignments.ContainsKey(a),"D06: grade assignment");
        Require(N(row,"attemptnumber")==0,"D01: grade attempt");Require(Score(row,"penalty")==0,"D09: grade penalty");
        var score=Score(row,"grade");var maximum=Score(source["assign"].Single(r=>N(r,"id")==a),"grade");
        Require(score is null || score<=maximum,"D07: assignment score outside range");
        Add("grd_assignment_grades","grd.assignment_grades",N(row,"id"),Value(("Id",Id(N(row,"id"))),("AssignmentId",a),("LearnerId",await Map("auth.users",N(row,"userid"),ct)),("GraderId",await Map("auth.users",N(row,"grader"),ct)),("Attempt",0),("Score",score),("Feedback",null),("GradedAt",Time(N(row,"timemodified"),false)),("Version",1)));

    }

    private async Task BuildGradeItemAsync(JsonObject row,AsgMigrationSource source,CancellationToken ct)
    {
        var categoryIds=source["grade_categories"].Select(r=>N(r,"id")).ToHashSet();
        Require(N(row,"gradetype")==1 && string.IsNullOrEmpty(S(row,"calculation")) && N(row,"itemnumber")==0,"D07/D09: unsupported grade item");
        foreach(var field in new[]{"aggregationcoef","aggregationcoef2","weightoverride"}) Require(row[field] is null || row[field]!.GetValue<decimal>()==0 || Archive.Enabled && field=="aggregationcoef2" && row[field]!.GetValue<decimal>() is >=0 and <=1,"D09: grade weights");
        // ValidateGradeOrder proves the existing GrdService OrderBy(Id) preserves source order.
        // Original sortorder values remain verbatim in the durable source_snapshot.
        Require(N(row,"hidden")>=0 && N(row,"locked")==0,"D08: lock timestamp has no lossless target field");
        var type=S(row,"itemtype");Require(type is "manual" or "mod" or "course" or "category","D09: grade item type");
        var assignment=type=="mod"?N(row,"iteminstance"):0;
        Require(type!="mod" || S(row,"itemmodule")=="assign" && assignments.ContainsKey(assignment),"D09: unsupported activity item");
        var category=N(row,"categoryid");Require(category==0||categoryIds.Contains(category),"D06: grade item category");

        if(Archive.Enabled)
            Require((row["needsupdate"] is null || N(row,"needsupdate")==0) && (row["multfactor"] is null || row["multfactor"]!.GetValue<decimal>()==1) && (row["plusfactor"] is null || row["plusfactor"]!.GetValue<decimal>()==0),"D09: stale/transformed grade item cannot silently change grading behavior");
        var min=Score(row,"grademin");var max=Score(row,"grademax");Require(min is not null && max is not null && min<=max,"D07: grade range");
        var course=await Map("crs.courses",N(row,"courseid"),ct);
        if(category>0) Require(source["grade_categories"].Any(c=>N(c,"id")==category && N(c,"courseid")==N(row,"courseid")),"D06: cross-course item category");
        if(assignment>0) Require(courses[assignment]==course,"D06: cross-course assignment item");
        Add("grd_items","grd.items",N(row,"id"),Value(("Id",Id(N(row,"id"))),("CourseId",course),("CategoryId",category==0?null:(object)Id(category)),("AssignmentId",assignment==0?null:(object)Id(assignment)),("Type",type=="mod"?"Assignment":type=="manual"?"Manual":type=="course"?"Course":"Category"),("Name",S(row,"itemname")),("MinScore",min),("MaxScore",max),("Hidden",N(row,"hidden")==1),("HiddenUntil",N(row,"hidden")>1?Time(N(row,"hidden")):null),("Locked",B(row,"locked")),("LockAt",Time(N(row,"locktime")))));

    }

    private async Task BuildLearnerGradeAsync(JsonObject row,AsgMigrationSource source,CancellationToken ct)
    {
        var item=source["grade_items"].SingleOrDefault(i=>N(i,"id")==N(row,"itemid"));Require(item is not null,"D06: grade item");
        Require(N(row,"hidden")>=0 && N(row,"locked")==0 && N(row,"overridden")==0,"D08: grade flag timestamp has no lossless target field");
        if(Archive.Enabled)Require(N(row,"excluded")==0,"D09: excluded grade cannot silently become included");
        var raw=Score(row,"rawgrade");var final=Score(row,"finalgrade");
        ValidateRange(item!,raw);ValidateRange(item!,final);
        Add("grd_grades","grd.grades",N(row,"id"),Value(("Id",Id(N(row,"id"))),("ItemId",Id(N(row,"itemid"))),("LearnerId",await Map("auth.users",N(row,"userid"),ct)),("RawScore",raw),("FinalScore",final),("Hidden",N(row,"hidden")==1),("HiddenUntil",N(row,"hidden")>1?Time(N(row,"hidden")):null),("Locked",B(row,"locked")),("LockAt",Time(N(row,"locktime"))),("Overridden",B(row,"overridden")),("UpdatedAt",Time(N(row,"timemodified"),false)),("Version",1)));

    }

    private static void ValidateRange(JsonObject item,decimal? value) => Require(value is null || value>=Score(item,"grademin") && value<=Score(item,"grademax"),"D07: grade outside item range");

    private async Task CategoriesAsync(AsgMigrationSource source,CancellationToken ct)
    {
        var pending=source["grade_categories"].ToList();var done=new HashSet<long>();
        while(pending.Count>0)
        {
            var ready=pending.Where(r=>N(r,"parent")==0 || done.Contains(N(r,"parent"))).ToList();
            Require(ready.Count>0,"D06: category cycle/missing parent");
            foreach(var row in ready)
            {
                Require(N(row,"aggregation")==13,"D09: category aggregation");
                if(Archive.Enabled)
                    Require(N(row,"hidden")==0 && N(row,"droplow")==0 && N(row,"keephigh")==0 && N(row,"aggregateoutcomes")==0 && (row["aggregateonlygraded"] is null || N(row,"aggregateonlygraded")==1),"D09: category visibility/aggregation behavior is not representable");
                var parent=N(row,"parent");var id=Id(N(row,"id"));
                if(parent>0) Require(source["grade_categories"].Any(p=>N(p,"id")==parent && N(p,"courseid")==N(row,"courseid")),"D06: cross-course category");
                Add("grd_categories","grd.categories",id,Value(("Id",id),("CourseId",await Map("crs.courses",N(row,"courseid"),ct)),("ParentId",parent==0?null:(object)Id(parent)),("Name",S(row,"fullname")),("Aggregation","Natural")));
                done.Add(id);pending.Remove(row);
            }
        }
    }

    private async Task FilesAsync(AsgMigrationSource source,CancellationToken ct)
    {
        foreach(var row in source["files"].Where(r=>!Archive.FileIds.Contains(N(r,"id"))))
        {
            Require(S(row,"component")=="assignsubmission_file" && S(row,"filearea")=="submission_files","D13: unsupported file area");
            Require(N(row,"referencefileid")==0,"D11: external file reference");
            Require(S(row,"filepath")=="/","D10: nested path decision required");
            Require(N(row,"status")==0,"D09: file status");
            var name=S(row,"filename");Require(name!=".","D13: directory entry decision required");
            UploadValidation.Name(name,"/");
            var submissionId=N(row,"itemid");Require(submissions.TryGetValue(submissionId,out var submission),"D06: file submission");
            var assignment=submission!["AssignmentId"]!.GetValue<int>();
            var context=source["context"].SingleOrDefault(c=>N(c,"id")==N(row,"contextid"));
            Require(context is not null && N(context,"contextlevel")==70 && source["course_modules"].Any(m=>N(m,"id")==N(context,"instanceid")&&N(m,"instance")==assignment),"D06: file context");
            var sha1=S(row,"contenthash");Require(sha1.Length==40 && sha1.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f'),"D12: invalid source hash");
            var path=Path.Combine(Path.GetFullPath(options.SourceFileDirectory),sha1[..2],sha1[2..4],sha1);
            Require(File.Exists(path),"D12: source content missing");
            var size=new FileInfo(path).Length;Require(size==N(row,"filesize") && size<=options.MaxFileBytes,"D12: source size mismatch/limit");
            await using var stream=File.OpenRead(path);
            // SHA1 verifies Moodle's legacy address only; SHA256 addresses and validates target content.
            var actualSha1=await LegacyMoodleAddressAsync(stream,ct);
            Require(actualSha1==sha1,"D12: source SHA1 mismatch");
            stream.Position=0;var sha256=Convert.ToHexStringLower(await SHA256.HashDataAsync(stream,ct));
            var owner=await Map("auth.users",N(row,"userid"),ct);
            Require(owner==submission["LearnerId"]!.GetValue<int>(),"D06: file owner mismatch");
            if(!Contents.ContainsKey(sha256))
            {
                Contents[sha256]=new(path,sha256,size);
                Add("file_blob","",0,Value(("ContentHash",sha256),("SizeBytes",size),("StorageKey",$"{sha256[..2]}/{sha256[2..4]}/{sha256}"),("CreatedAt",Time(N(row,"timecreated"),false)),("OrphanedAt",null)),"ContentHash");
            }
            Add("file_entry","file.entries",N(row,"id"),Value(("Id",N(row,"id")),("ContentHash",sha256),("ContextId",assignment),("Component","mod_assign"),("Area","submission"),("ItemId",submissionId),("Path","/"),("Name",name),("OwnerUserId",owner),("SizeBytes",size),("MimeType",S(row,"mimetype")),("Status","active"),("Source",row["source"]?.GetValue<string>()),("Author",row["author"]?.GetValue<string>()),("License",row["license"]?.GetValue<string>()),("SortOrder",N(row,"sortorder")),("ReferenceId",null),("CreatedAt",Time(N(row,"timecreated"),false)),("UpdatedAt",Time(N(row,"timemodified"),false)),("DeletedAt",null)));
        }
    }

    [SuppressMessage("Security", "S4790", Justification = "Required legacy Moodle filedir address checksum only, not authenticity or a target key. Source is an offline snapshot; target content is SHA256-verified and virus scanned. Replacing this with SHA256 would skip the required source-address integrity check.")]
    internal static async Task<string> LegacyMoodleAddressAsync(Stream stream,CancellationToken ct) =>
        Convert.ToHexStringLower(await SHA1.HashDataAsync(stream,ct));

    private static readonly Dictionary<string,string> AllowedFields=new()
    {
        ["assign"]="id course name intro introformat allowsubmissionsfromdate duedate cutoffdate submissiondrafts teamsubmission grade timemodified",
        ["modules"]="id name",["course_sections"]="id course section",["course_modules"]="id course module instance section",
        ["context"]="id contextlevel instanceid",["assign_plugin_config"]="id assignment plugin subtype name value",
        ["assign_submission"]="id assignment userid timecreated timemodified timestarted status groupid attemptnumber latest",
        ["assignsubmission_onlinetext"]="id assignment submission onlinetext onlineformat",["assignsubmission_file"]="id assignment submission numfiles",
        ["assign_user_flags"]="id userid assignment locked extensionduedate mailed workflowstate",["assign_grades"]="id assignment userid timecreated timemodified grader grade attemptnumber penalty",
        ["grade_categories"]="id courseid parent fullname aggregation",["grade_items"]="id courseid categoryid itemname itemtype itemmodule iteminstance itemnumber gradetype grademin grademax hidden locked locktime calculation sortorder aggregationcoef aggregationcoef2 weightoverride",
        ["grade_grades"]="id itemid userid rawgrade finalgrade hidden locked locktime overridden timemodified",
        ["files"]="id contenthash contextid component filearea itemid filepath filename userid filesize mimetype status source author license timecreated timemodified sortorder referencefileid"
        ,["assign_submission_events"]="id objectid userid contextid courseid timecreated"
    };
}
