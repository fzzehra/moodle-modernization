using System.Data;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Diagnostics.CodeAnalysis;
using Moodle.Application.DataMigration;
using Npgsql;

namespace Moodle.Infrastructure.DataMigration.Asg;

public sealed record AsgMigrationOptions(string SourceFileDirectory, bool OfflineTarget = false,
    string TablePrefix = "m_", long MaxFileBytes = 50L * 1024 * 1024, string? ApprovedArchiveDirectory = null);

/// <summary>Checkpoint observer; integration tests also use it for controlled process interruption.</summary>
public interface IAsgMigrationCheckpoint
{
    Task ReachedAsync(string checkpoint, CancellationToken ct);
}

internal sealed class AsgMigrationBlocked(string reason) : Exception(reason);

internal sealed record AsgMigrationSource(Dictionary<string, List<JsonObject>> Tables)
{
    internal static readonly string[] Names = ["assign", "modules", "course_sections", "course_modules", "context",
        "assign_plugin_config", "assign_submission", "assignsubmission_onlinetext", "assignsubmission_file",
        "assign_user_flags", "assign_grades", "grade_categories", "grade_items", "grade_grades", "files", "assign_submission_events"];
    public List<JsonObject> this[string name] => Tables[name];
    public static async Task<AsgMigrationSource> ReadAsync(MigrationContext ctx, string prefix, CancellationToken ct, bool approvedArchive = false)
    {
        if (!Regex.IsMatch(prefix, "^[a-z_][a-z0-9_]{0,23}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))
            throw new AsgMigrationBlocked("D09: invalid source prefix");
        await using var snapshot = await ctx.Source.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await using (var command = ctx.Source.CreateCommand())
        {
            command.Transaction = snapshot;
            command.CommandText = "SET TRANSACTION READ ONLY";
            await command.ExecuteNonQueryAsync(ct);
        }
        var tables = new Dictionary<string, List<JsonObject>>();
        foreach (var name in Names)
        {
            await using var command = ctx.Source.CreateCommand();
            command.Transaction = snapshot;
            if(name=="assign_submission_events")
            {
                command.CommandText="SELECT to_regclass(@table) IS NOT NULL";
                var parameter=command.CreateParameter();parameter.ParameterName="table";parameter.Value=prefix+"logstore_standard_log";command.Parameters.Add(parameter);
                if(!(bool)(await command.ExecuteScalarAsync(ct))!) {tables[name]=[];continue;}
                command.Parameters.Clear();
                command.CommandText=SelectSql(prefix,"assign_submission_events");
                parameter=command.CreateParameter();parameter.ParameterName="event";parameter.Value=@"\mod_assign\event\assessable_submitted";command.Parameters.Add(parameter);
            }
            else
            // Identifiers are restricted; no source value enters SQL text.
            command.CommandText = SelectSql(prefix,name);
            await using var rows = await command.ExecuteReaderAsync(ct);
            var data = new List<JsonObject>();
            while (await rows.ReadAsync(ct)) data.Add(JsonNode.Parse(rows.GetString(0))!.AsObject());
            tables[name] = data;
        }
        if(approvedArchive)
        {
            // Known unsupported plugin payloads must never disappear behind an enabled/disabled config.
            foreach(var suffix in new[]{"assignfeedback_comments","assignfeedback_file","assignfeedback_editpdf_annot","assignfeedback_editpdf_cmnt","comments"})
            {
                await using var check=ctx.Source.CreateCommand();check.Transaction=snapshot;
                check.CommandText="SELECT to_regclass(@table) IS NOT NULL";
                var parameter=check.CreateParameter();parameter.ParameterName="table";parameter.Value=prefix+suffix;check.Parameters.Add(parameter);
                if(!(bool)(await check.ExecuteScalarAsync(ct))!)continue;
                check.Parameters.Clear();
                check.CommandText=SelectSql(prefix,suffix);
                if(Convert.ToInt64(await check.ExecuteScalarAsync(ct))!=0)
                    throw new AsgMigrationBlocked("D09: nonempty unsupported feedback payload; no archive or import success claimed");
            }
        }
        await snapshot.CommitAsync(ct);
        return new(tables);
    }

    [SuppressMessage("Security", "S2077", Justification = "Only SQL identifiers vary: prefix is strict ASCII-regex validated, table suffix is a fixed allowlist, and the identifier is provider-quoted. All data values (including event name) are parameters; table identifiers cannot be SQL parameters.")]
    private static string SelectSql(string prefix,string name)
    {
        var payload=name is "assignfeedback_comments" or "assignfeedback_file" or "assignfeedback_editpdf_annot" or "assignfeedback_editpdf_cmnt" or "comments";
        if(!payload && !Names.Contains(name,StringComparer.Ordinal))throw new AsgMigrationBlocked("D09: unknown source table");
        using var builder=new NpgsqlCommandBuilder();
        var table=builder.QuoteIdentifier(prefix+(name=="assign_submission_events"?"logstore_standard_log":name));
        if(payload)return "SELECT count(*) FROM "+table+(name=="comments"?" WHERE component='assignsubmission_comments'":"");
        return name=="assign_submission_events"
            ? $"SELECT jsonb_build_object('id',id,'objectid',objectid,'userid',userid,'contextid',contextid,'courseid',courseid,'timecreated',timecreated)::text FROM {table} WHERE eventname=@event AND objecttable='assign_submission' ORDER BY id"
            : $"SELECT to_jsonb(t)::text FROM {table} t ORDER BY id";
    }
}
