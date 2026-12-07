using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Application.Files;
using Npgsql;
using NpgsqlTypes;

namespace Moodle.Infrastructure.DataMigration.Asg;

/// <summary>
/// Offline, fixed-snapshot import. A blocked snapshot writes nothing. Existing nonidentical records are
/// never overwritten. Uses the shared runner/map, existing FILE store and the FILE hash-lock namespace.
/// </summary>
public sealed class AsgGrdFileMigrationStep(NpgsqlDataSource target, IFileStore store, AsgMigrationOptions options, IVirusScanner scanner) : IMigrationStep
{
    public string Name => "asg.grd_file";
    public IReadOnlyList<string> DependsOn { get; } = ["auth.users", "auth.roles", "crs.courses", "crs.sections", "crs.enrolments"];

    public async Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct)
    {
        if (!options.OfflineTarget) return new(0,0,0,0,[],["Offline target/source snapshot must be explicitly confirmed; no writes performed."]);
        var count=0;
        try
        {
            var source=await AsgMigrationSource.ReadAsync(ctx,options.TablePrefix,ct,options.ApprovedArchiveDirectory is not null);
            count=source.Tables.Where(t=>t.Key is not ("modules" or "course_sections" or "course_modules" or "context" or "assign_plugin_config" or "assignsubmission_onlinetext" or "assignsubmission_file" or "assign_submission_events")).Sum(t=>t.Value.Count);
            var projection=new AsgMigrationProjection(ctx,options);
            await projection.BuildAsync(source,ct);
            await ValidateReferencesAsync(ctx,projection,ct);
            return await ApplyAsync(ctx,source,projection,count,ct);
        }
        catch(OperationCanceledException) { throw; }
        catch(AsgMigrationBlocked ex) { return new(count,0,0,0,[],[ex.Message]); }
        catch(Exception ex) { return new(count,0,0,0,[],[$"Import failed ({ex.GetType().Name}); no successful import claimed. Inspect private diagnostic context."]); }
    }

    private async Task ValidateReferencesAsync(MigrationContext ctx,AsgMigrationProjection plan,CancellationToken ct)
    {
        // DryRunIdMap contains planned AUTH/CRS rows; these are deliberately not written yet.
        // Source relationships/maps are checked by projection; physical references are mandatory on write.
        if(ctx.DryRun)return;
        await using var connection=await target.OpenConnectionAsync(ct);
        foreach(var row in plan.Rows)
        {
            if(row.Values["CourseId"] is not null)
                await ExistsAsync(connection,"SELECT EXISTS(SELECT 1 FROM crs_courses WHERE \"Id\"=$1)",row.Values["CourseId"]!,ct);
            foreach(var field in new[]{"LearnerId","GraderId","OwnerUserId"})
                if(row.Values[field] is not null)
                    await ExistsAsync(connection,"SELECT EXISTS(SELECT 1 FROM \"AspNetUsers\" WHERE \"Id\"=$1)",row.Values[field]!,ct);
            if(row.Table=="Assignments")
            {
                await using var command=new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM crs_sections WHERE \"Id\"=$1 AND \"CourseId\"=$2)",connection);
                command.Parameters.AddWithValue(Number(row.Values["SectionId"]!));command.Parameters.AddWithValue(Number(row.Values["CourseId"]!));
                if(!(bool)(await command.ExecuteScalarAsync(ct))!) throw new AsgMigrationBlocked("D06: mapped section does not belong to mapped course");
            }
        }
    }
    private static long Number(System.Text.Json.Nodes.JsonNode node) => long.Parse(node.ToJsonString(),CultureInfo.InvariantCulture);
    private static async Task ExistsAsync(NpgsqlConnection connection,string sql,System.Text.Json.Nodes.JsonNode value,CancellationToken ct)
    {
        await using var command=new NpgsqlCommand(sql,connection);command.Parameters.AddWithValue(Number(value));
        if(!(bool)(await command.ExecuteScalarAsync(ct))!) throw new AsgMigrationBlocked("D06: mapped target reference does not exist");
    }

    private async Task<MigrationStepResult> ApplyAsync(MigrationContext ctx,AsgMigrationSource source,AsgMigrationProjection plan,int count,CancellationToken ct)
    {
        var snapshot=JsonSerializer.Serialize(source.Tables);
        var content=JsonSerializer.Serialize(plan.Contents.Values.Concat(plan.Archive.Contents.Values).DistinctBy(c=>c.Sha256).Select(c=>new{c.Sha256,c.Size}).OrderBy(c=>c.Sha256));
        var fingerprint=Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot+content)));
        var observer=ctx.Services.GetService<IAsgMigrationCheckpoint>();
        if(!ctx.DryRun) await JournalAsync(fingerprint,snapshot,content,ct);
        if(!ctx.DryRun) await NotifyAsync(observer,"after-journal",ct);
        await using var connection=await target.OpenConnectionAsync(ct);
        await using var transaction=await connection.BeginTransactionAsync(ct);
        // Offline exclusive import, still serialised with any FILE hash users in the shared database.
        if(!ctx.DryRun) await LockAsync(connection,transaction,plan,ct);
        var inserted=0;var skipped=0;var written=new List<StoredBlob>();var committing=false;
        try
        {
            (inserted,skipped)=await PreflightAsync(ctx,connection,transaction,plan,fingerprint,ct);
            if(ctx.DryRun)
            {
                await transaction.RollbackAsync(ct);
                return new(count,inserted,0,skipped,plan.Archive.Report(fingerprint),[]);
            }
            await plan.Archive.EnsureAsync(fingerprint,scanner,point=>NotifyAsync(observer,point,ct),ct);
            await StageAsync(plan,written,ct);
            await NotifyAsync(observer,"after-staging",ct);
            await PersistAsync(connection,transaction,plan,ct);
            if(plan.ReservedSubmissionId>0)
            {
                await using var reserve=new NpgsqlCommand("SELECT setval(seq,GREATEST(COALESCE(pg_sequence_last_value(seq),0),$1)) FROM (SELECT pg_get_serial_sequence('\"Submissions\"','Id')::regclass seq) s WHERE seq IS NOT NULL",connection,transaction);
                reserve.Parameters.AddWithValue(plan.ReservedSubmissionId);await reserve.ExecuteNonQueryAsync(ct);
            }
            await using(var mark=new NpgsqlCommand("UPDATE migration_asg_batches SET state='committed' WHERE fingerprint=$1",connection,transaction))
            { mark.Parameters.AddWithValue(fingerprint);await mark.ExecuteNonQueryAsync(ct); }
            await NotifyAsync(observer,"before-commit",ct);
            committing=true;await transaction.CommitAsync(ct);
            await NotifyAsync(observer,"after-commit-before-map",ct);
            // Like the shared ADV step: preserved IDs plus durable snapshot allow recovery if map publication is interrupted.
            foreach(var row in plan.Rows.Where(r=>r.Entity.Length>0)) await ctx.IdMap.SetAsync(row.Entity,row.SourceId,row.SourceId,ct);
            await NotifyAsync(observer,"after-map",ct);
            return new(count,inserted,0,skipped,plan.Archive.Report(fingerprint),[]);
        }
        catch
        {
            if(!committing)
            {
                foreach(var blob in written.Where(b=>!b.AlreadyExisted)) await store.DeleteAsync(blob.ContentHash,CancellationToken.None);
                await transaction.RollbackAsync(CancellationToken.None);
            }
            // Never delete content after a possibly committed transaction; journal identifies staged content after hard kill.
            throw;
        }
    }

    private static async Task LockAsync(NpgsqlConnection connection,NpgsqlTransaction transaction,AsgMigrationProjection plan,CancellationToken ct)
    {
            await using var tableLock=new NpgsqlCommand("LOCK TABLE \"Assignments\", \"Submissions\", \"SubmissionRules\", grd_categories, grd_items, grd_grades, grd_assignment_grades, file_blob, file_entry IN SHARE ROW EXCLUSIVE MODE",connection,transaction);
            await tableLock.ExecuteNonQueryAsync(ct);
            foreach(var hash in plan.Contents.Keys.Order(StringComparer.Ordinal))
            {
                await using var hashLock=new NpgsqlCommand("SELECT pg_advisory_xact_lock($1)",connection,transaction);
                hashLock.Parameters.AddWithValue(BinaryPrimitives.ReadInt64BigEndian(Convert.FromHexString(hash)));
                await hashLock.ExecuteNonQueryAsync(ct);
            }
            }
    private static async Task<(int Inserted,int Skipped)> PreflightAsync(MigrationContext ctx,NpgsqlConnection connection,NpgsqlTransaction transaction,AsgMigrationProjection plan,string fingerprint,CancellationToken ct)
    {
        var inserted=0;var skipped=0;
            // Check collisions/ownership before physical mutation; JSON is converted through the actual target row type.
            foreach(var row in plan.Rows)
            {
                var same=await ExistingAsync(connection,transaction,row,ct);
                if(same is false) throw new AsgMigrationBlocked($"D06: nonidentical target collision in {row.Table} #{row.SourceId}");
                if(row.Entity.Length>0)
                {
                    var mapped=await ctx.IdMap.FindAsync(row.Entity,row.SourceId,ct);
                    if(mapped is not null && mapped!=row.SourceId) throw new AsgMigrationBlocked("D06: target identity-map collision");
                    if(same is true && mapped is null && !await HasSnapshotAsync(connection,transaction,fingerprint,ct))
                        throw new AsgMigrationBlocked("D06: existing target is not owned by this migration snapshot");
                }
                if(same is true) skipped++; else inserted++;
            }
        return (inserted,skipped);
    }
    private async Task StageAsync(AsgMigrationProjection plan,List<StoredBlob> written,CancellationToken ct)
    {
            foreach(var file in plan.Contents.Values)
            {
                await using var bytes=File.OpenRead(file.SourcePath);
                if(await scanner.ScanAsync(bytes,ct)!=VirusScanResult.Clean)
                    throw new AsgMigrationBlocked("FILE: malware detected; content was not accepted");
                bytes.Position=0;
                var blob=await store.WriteAsync(bytes,ct);written.Add(blob);
                if(blob.ContentHash!=file.Sha256 || blob.SizeBytes!=file.Size) throw new AsgMigrationBlocked("D12: source changed during staging");
                await using var targetBytes=await store.OpenReadAsync(file.Sha256,ct) ?? throw new AsgMigrationBlocked("D12: target content missing");
                if(targetBytes.Length!=file.Size || Convert.ToHexStringLower(await SHA256.HashDataAsync(targetBytes,ct))!=file.Sha256)
                    throw new AsgMigrationBlocked("D12: target SHA256/size mismatch");
            }
    }
    private static async Task PersistAsync(NpgsqlConnection connection,NpgsqlTransaction transaction,AsgMigrationProjection plan,CancellationToken ct)
    {
            // file_blob must precede file_entry; all module rows and completion marker share this transaction.
            foreach(var row in plan.Rows)
                if(await ExistingAsync(connection,transaction,row,ct) is null) await InsertAsync(connection,transaction,row,ct);
            foreach(var table in plan.Rows.Where(r=>r.Keys.SequenceEqual(new[]{"Id"})).Select(r=>r.Table).Distinct())
            {
                await using var sequence=new NpgsqlCommand($"SELECT setval(seq,GREATEST(COALESCE(pg_sequence_last_value(seq),0),(SELECT MAX(\"Id\") FROM \"{table}\"))) FROM (SELECT pg_get_serial_sequence($1,'Id')::regclass seq) s WHERE seq IS NOT NULL",connection,transaction);
                sequence.Parameters.AddWithValue('"'+table+'"');await sequence.ExecuteNonQueryAsync(ct);
            }
    }
    private static Task NotifyAsync(IAsgMigrationCheckpoint? observer,string point,CancellationToken ct) => observer?.ReachedAsync(point,ct) ?? Task.CompletedTask;

    private async Task JournalAsync(string fingerprint,string snapshot,string content,CancellationToken ct)
    {
        await using var create=target.CreateCommand("""
            CREATE TABLE IF NOT EXISTS migration_asg_batches (
                fingerprint text PRIMARY KEY, source_snapshot jsonb NOT NULL, content_manifest jsonb NOT NULL,
                state text NOT NULL CHECK(state IN ('staging','committed')));
            """);
        await create.ExecuteNonQueryAsync(ct);
        await using var command=target.CreateCommand("INSERT INTO migration_asg_batches VALUES ($1,$2,$3,'staging') ON CONFLICT (fingerprint) DO NOTHING");
        command.Parameters.AddWithValue(fingerprint);command.Parameters.AddWithValue(NpgsqlDbType.Jsonb,snapshot);command.Parameters.AddWithValue(NpgsqlDbType.Jsonb,content);
        await command.ExecuteNonQueryAsync(ct);
    }
    private static async Task<bool> HasSnapshotAsync(NpgsqlConnection connection,NpgsqlTransaction transaction,string fingerprint,CancellationToken ct)
    {
        await using var command=new NpgsqlCommand("SELECT to_regclass('migration_asg_batches') IS NOT NULL",connection,transaction);
        if(!(bool)(await command.ExecuteScalarAsync(ct))!) return false;
        command.CommandText="SELECT EXISTS(SELECT 1 FROM migration_asg_batches WHERE fingerprint=$1 AND state='committed')";
        command.Parameters.AddWithValue(fingerprint);return (bool)(await command.ExecuteScalarAsync(ct))!;
    }
    private static async Task<bool?> ExistingAsync(NpgsqlConnection connection,NpgsqlTransaction transaction,AsgMigrationRow row,CancellationToken ct)
    {
        var predicate=string.Join(" AND ",row.Keys.Select(k=>$"t.\"{k}\"=p.\"{k}\""));
        var comparison=row.Table=="file_blob"?"t.\"SizeBytes\"=p.\"SizeBytes\" AND t.\"StorageKey\"=p.\"StorageKey\"":"to_jsonb(t)=to_jsonb(p)";
        await using var command=new NpgsqlCommand($"SELECT {comparison} FROM \"{row.Table}\" t CROSS JOIN jsonb_populate_record(NULL::\"{row.Table}\",$1) p WHERE {predicate}",connection,transaction);
        command.Parameters.AddWithValue(NpgsqlDbType.Jsonb,row.Values.ToJsonString());var value=await command.ExecuteScalarAsync(ct);
        return value is bool equal?equal:null;
    }
    private static async Task InsertAsync(NpgsqlConnection connection,NpgsqlTransaction transaction,AsgMigrationRow row,CancellationToken ct)
    {
        await using var command=new NpgsqlCommand($"INSERT INTO \"{row.Table}\" SELECT * FROM jsonb_populate_record(NULL::\"{row.Table}\",$1)",connection,transaction);
        command.Parameters.AddWithValue(NpgsqlDbType.Jsonb,row.Values.ToJsonString());await command.ExecuteNonQueryAsync(ct);
    }
}

public static class AsgMigrationRegistration
{
    /// <summary>Called by the shared CLI once AUTH/CRS prerequisite steps and mapped sections are available.</summary>
    public static IServiceCollection AddAsgGrdFileMigration(this IServiceCollection services,AsgMigrationOptions options) =>
        services.AddSingleton(options).AddSingleton<IMigrationStep,AsgGrdFileMigrationStep>();
}
