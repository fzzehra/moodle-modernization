using System.Collections.Concurrent;
using Moodle.Application.DataMigration;
using Npgsql;

namespace Moodle.Infrastructure.DataMigration;

/// <summary>Bellekte eşleme; testler için.</summary>
public sealed class InMemoryIdMap : IIdMap
{
    private readonly ConcurrentDictionary<(string, long), long> _map = new();

    public Task<long?> FindAsync(string entity, long moodleId, CancellationToken ct) =>
        Task.FromResult<long?>(_map.TryGetValue((entity, moodleId), out var v) ? v : null);

    public Task SetAsync(string entity, long moodleId, long newId, CancellationToken ct)
    {
        _map[(entity, moodleId)] = newId;
        return Task.CompletedTask;
    }

    public Task<bool> AnyAsync(CancellationToken ct) => Task.FromResult(!_map.IsEmpty);
}

/// <summary>
/// Deneme modu: okumalar gerçek tablodan, yazmalar yalnızca bellekte tutulur. Böylece sonraki adımlar
/// önceki adımın eşlemelerini görür ama hedefe hiçbir şey yazılmaz.
/// </summary>
public sealed class DryRunIdMap(IIdMap inner) : IIdMap
{
    private readonly InMemoryIdMap _overlay = new();

    public async Task<long?> FindAsync(string entity, long moodleId, CancellationToken ct) =>
        await _overlay.FindAsync(entity, moodleId, ct) ?? await inner.FindAsync(entity, moodleId, ct);

    public Task SetAsync(string entity, long moodleId, long newId, CancellationToken ct) =>
        _overlay.SetAsync(entity, moodleId, newId, ct);

    public async Task<bool> AnyAsync(CancellationToken ct) =>
        await _overlay.AnyAsync(ct) || await inner.AnyAsync(ct);
}

/// <summary>migration_id_map tablosu (Npgsql, EF'siz; hiçbir modülün DbContext'ine bağlı değil).</summary>
public sealed class NpgsqlIdMap(NpgsqlDataSource target) : IIdMap
{
    public const string Table = "migration_id_map";

    public async Task EnsureCreatedAsync(CancellationToken ct)
    {
        await using var cmd = target.CreateCommand($"""
            CREATE TABLE IF NOT EXISTS {Table} (
                entity text NOT NULL,
                moodle_id bigint NOT NULL,
                new_id bigint NOT NULL,
                migrated_at timestamptz NOT NULL DEFAULT now(),
                PRIMARY KEY (entity, moodle_id))
            """);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<long?> FindAsync(string entity, long moodleId, CancellationToken ct)
    {
        await using var cmd = target.CreateCommand($"SELECT new_id FROM {Table} WHERE entity = $1 AND moodle_id = $2");
        cmd.Parameters.AddWithValue(entity);
        cmd.Parameters.AddWithValue(moodleId);
        var v = await cmd.ExecuteScalarAsync(ct);
        return v is long l ? l : null;
    }

    public async Task SetAsync(string entity, long moodleId, long newId, CancellationToken ct)
    {
        await using var cmd = target.CreateCommand($"""
            INSERT INTO {Table} (entity, moodle_id, new_id) VALUES ($1, $2, $3)
            ON CONFLICT (entity, moodle_id) DO UPDATE SET new_id = EXCLUDED.new_id, migrated_at = now()
            """);
        cmd.Parameters.AddWithValue(entity);
        cmd.Parameters.AddWithValue(moodleId);
        cmd.Parameters.AddWithValue(newId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<bool> AnyAsync(CancellationToken ct)
    {
        await using var cmd = target.CreateCommand($"SELECT EXISTS (SELECT 1 FROM {Table})");
        return (bool)(await cmd.ExecuteScalarAsync(ct))!;
    }
}

/// <summary>Verilen tablolardan en az birinde satır varsa hedef "dolu" sayılır. Olmayan tablolar atlanır.</summary>
public sealed class NpgsqlTargetDataProbe(NpgsqlDataSource target, IReadOnlyList<string> tables) : ITargetDataProbe
{
    public async Task<bool> HasDataAsync(CancellationToken ct)
    {
        foreach (var t in tables)
        {
            await using var exists = target.CreateCommand("SELECT to_regclass($1) IS NOT NULL");
            exists.Parameters.AddWithValue(t);
            if (!(bool)(await exists.ExecuteScalarAsync(ct))!) continue;
            await using var any = target.CreateCommand($"SELECT EXISTS (SELECT 1 FROM {t})");
            if ((bool)(await any.ExecuteScalarAsync(ct))!) return true;
        }
        return false;
    }
}
