using Moodle.Infrastructure.DataMigration;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Moodle.IntegrationTests;

/// <summary>migration_id_map (WBS-4): gerçek Postgres'te ekle/güncelle ve boş hedef sondası.</summary>
public sealed class NpgsqlIdMapTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder("postgres:17").Build();
    public Task InitializeAsync() => _pg.StartAsync();
    public Task DisposeAsync() => _pg.DisposeAsync().AsTask();

    [Fact]
    public async Task Eslemeyi_ekler_gunceller_ve_Any_dogru_doner()
    {
        await using var ds = NpgsqlDataSource.Create(_pg.GetConnectionString());
        var map = new NpgsqlIdMap(ds);
        await map.EnsureCreatedAsync(default);
        await map.EnsureCreatedAsync(default); // tekrar çalıştırılabilir

        Assert.False(await map.AnyAsync(default));
        Assert.Null(await map.FindAsync("auth.users", 5, default));

        await map.SetAsync("auth.users", 5, 5, default);
        await map.SetAsync("auth.users", 5, 9, default);

        Assert.Equal(9, await map.FindAsync("auth.users", 5, default));
        Assert.True(await map.AnyAsync(default));
    }

    [Fact]
    public async Task Sonda_olmayan_tabloyu_atlar_dolu_tabloyu_bulur()
    {
        await using var ds = NpgsqlDataSource.Create(_pg.GetConnectionString());
        var probe = new NpgsqlTargetDataProbe(ds, ["yok_tablo", "probe_t"]);
        Assert.False(await probe.HasDataAsync(default));

        await using (var c = ds.CreateCommand("CREATE TABLE probe_t (id int); INSERT INTO probe_t VALUES (1)"))
            await c.ExecuteNonQueryAsync();
        Assert.True(await probe.HasDataAsync(default));
    }
}
