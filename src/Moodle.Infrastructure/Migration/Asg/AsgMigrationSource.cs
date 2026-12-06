using System.Data;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Moodle.Application.DataMigration;

namespace Moodle.Infrastructure.DataMigration.Asg;

public sealed record AsgMigrationOptions(string SourceFileDirectory, bool OfflineTarget = false,
    string TablePrefix = "m_", long MaxFileBytes = 50L * 1024 * 1024);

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
    public static async Task<AsgMigrationSource> ReadAsync(MigrationContext ctx, string prefix, CancellationToken ct)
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
                command.CommandText=$"SELECT jsonb_build_object('id',id,'objectid',objectid,'userid',userid,'contextid',contextid,'courseid',courseid,'timecreated',timecreated)::text FROM {prefix}logstore_standard_log WHERE eventname=@event AND objecttable='assign_submission' ORDER BY id";
                parameter=command.CreateParameter();parameter.ParameterName="event";parameter.Value=@"\mod_assign\event\assessable_submitted";command.Parameters.Add(parameter);
            }
            else
            // Identifiers are restricted; no source value enters SQL text.
            command.CommandText = $"SELECT to_jsonb(t)::text FROM {prefix}{name} t ORDER BY id";
            await using var rows = await command.ExecuteReaderAsync(ct);
            var data = new List<JsonObject>();
            while (await rows.ReadAsync(ct)) data.Add(JsonNode.Parse(rows.GetString(0))!.AsObject());
            tables[name] = data;
        }
        await snapshot.CommitAsync(ct);
        return new(tables);
    }
}
