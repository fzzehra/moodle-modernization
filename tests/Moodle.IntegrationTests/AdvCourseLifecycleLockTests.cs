using Microsoft.EntityFrameworkCore;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.Courses;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Moodle.IntegrationTests;

public sealed class AdvCourseLifecycleLockTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();
    private const string TestPassword = "u8-fixture-only";

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var admin = await OpenAdminAsync();
        await using var setup = new NpgsqlCommand("""
            CREATE ROLE u8_adv LOGIN PASSWORD 'u8-fixture-only';
            CREATE ROLE u8_crs LOGIN PASSWORD 'u8-fixture-only';
            CREATE TABLE crs_courses ("Id" integer PRIMARY KEY);
            CREATE TABLE adv_prerequisite_rules ("CourseId" integer NOT NULL, "RequiredCourseId" integer NOT NULL);
            GRANT SELECT, UPDATE, DELETE ON crs_courses TO u8_crs;
            GRANT SELECT, INSERT ON adv_prerequisite_rules TO u8_adv;
            INSERT INTO crs_courses VALUES (11), (22), (33);
            """, admin);
        await setup.ExecuteNonQueryAsync();
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task Prerequisite_write_waits_for_crs_outcome_even_when_adv_disconnects(
        bool commit, bool disconnectAdv)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var ct = timeout.Token;
        await using var admin = await OpenAdminAsync(ct);
        await using var guard = Adv();
        await using var crs = Crs();
        await using var guardTx = await guard.Database.BeginTransactionAsync(ct);
        await using var crsTx = await crs.Database.BeginTransactionAsync(ct);
        await AdvCourseLifecycleLock.AcquireForDeletionAsync(guard, crs, 11, ct);
        Assert.False(await HasIncomingRuleAsync(guard, 11, ct));

        // Simulate CRS deletion after its protected prerequisite check.
        await crs.Database.ExecuteSqlAsync($"""DELETE FROM crs_courses WHERE "Id" = {11}""", ct);

        if (disconnectAdv)
        {
            var pid = await BackendPidAsync(guard, ct);
            await using var terminate = new NpgsqlCommand("SELECT pg_terminate_backend($1, 5000)", admin);
            terminate.Parameters.AddWithValue(pid);
            Assert.True(Assert.IsType<bool>(await terminate.ExecuteScalarAsync(ct)));
        }

        var writerPid = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var writer = AttemptPrerequisiteWriteAsync(33, 11, writerPid, ct);
        var pidWaiting = await writerPid.Task.WaitAsync(ct);
        // While K1 lives it blocks the writer first. Once the ADV backend is gone,
        // only the CRS-owned transaction lock can protect the already-checked delete.
        await WaitForLockAsync(admin, pidWaiting,
            disconnectAdv ? AdvCourseLifecycleLock.Namespace : AdvCourseCapacityLock.Namespace, 11, ct);
        Assert.False(writer.IsCompleted);

        if (commit)
            await crsTx.CommitAsync(ct);
        else
            await crsTx.RollbackAsync(ct);
        if (!disconnectAdv)
            await guardTx.CommitAsync(ct);

        Assert.Equal(!commit, await writer.WaitAsync(ct));
        await using var check = Adv();
        Assert.Equal(!commit, await HasIncomingRuleAsync(check, 11, ct));
    }

    [Fact]
    public async Task Deletion_waits_for_a_preceding_prerequisite_write_and_sees_its_commit()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var ct = timeout.Token;
        await using var admin = await OpenAdminAsync(ct);
        await using var writer = Adv();
        await using var writerLookup = Crs();
        await using var writerTx = await writer.Database.BeginTransactionAsync(ct);
        await AdvCourseLifecycleLock.AcquireForWriteAsync(writer, writerLookup, [33, 22], ct);
        // The ADV role cannot read CRS tables itself; this read uses the CRS login.
        Assert.True(await CourseExistsAsync(writerLookup, 22, ct));
        await writer.Database.ExecuteSqlAsync($"""
            INSERT INTO adv_prerequisite_rules ("CourseId", "RequiredCourseId") VALUES ({33}, {22})
            """, ct);

        await using var guard = Adv();
        await using var crs = Crs();
        await using var guardTx = await guard.Database.BeginTransactionAsync(ct);
        await using var crsTx = await crs.Database.BeginTransactionAsync(ct);
        var pid = await BackendPidAsync(guard, ct);
        var deletion = AdvCourseLifecycleLock.AcquireForDeletionAsync(guard, crs, 22, ct);
        await WaitForLockAsync(admin, pid, AdvCourseCapacityLock.Namespace, 22, ct);
        await writerTx.CommitAsync(ct);
        await deletion.WaitAsync(ct);
        Assert.True(await HasIncomingRuleAsync(guard, 22, ct));
        Assert.True(await CourseExistsAsync(crs, 22, ct));
    }

    [Fact]
    public async Task Transaction_ownership_is_required_before_taking_k1()
    {
        await using var adv = Adv();
        await using var crs = Crs();
        await using var advTx = await adv.Database.BeginTransactionAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => AdvCourseLifecycleLock.AcquireForDeletionAsync(adv, crs, 11));
        await using var observer = Adv();
        await using var observerTx = await observer.Database.BeginTransactionAsync();
        var free = await observer.Database.SqlQuery<bool>($"""
            SELECT pg_try_advisory_xact_lock({AdvCourseCapacityLock.Namespace}, {11}) AS "Value"
            """).SingleAsync();
        Assert.True(free);
    }

    private async Task<bool> AttemptPrerequisiteWriteAsync(
        int courseId, int required, TaskCompletionSource<int> pid, CancellationToken ct)
    {
        await using var adv = Adv();
        await using var crs = Crs();
        await using var transaction = await adv.Database.BeginTransactionAsync(ct);
        pid.SetResult(await BackendPidAsync(adv, ct));
        await AdvCourseLifecycleLock.AcquireForWriteAsync(adv, crs, [courseId, required], ct);
        if (!await CourseExistsAsync(crs, required, ct))
            return false;
        await adv.Database.ExecuteSqlAsync($"""
            INSERT INTO adv_prerequisite_rules ("CourseId", "RequiredCourseId") VALUES ({courseId}, {required})
            """, ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private async Task<NpgsqlConnection> OpenAdminAsync(CancellationToken ct = default)
    {
        var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        try
        {
            await connection.OpenAsync(ct);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private string Connection(string username) => new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
    {
        Username = username, Password = TestPassword
    }.ConnectionString;

    private AdvDbContext Adv() =>
        new(new DbContextOptionsBuilder<AdvDbContext>().UseNpgsql(Connection("u8_adv")).Options);

    private CrsDbContext Crs() =>
        new(new DbContextOptionsBuilder<CrsDbContext>().UseNpgsql(Connection("u8_crs")).Options);

    private static Task<int> BackendPidAsync(DbContext db, CancellationToken ct) =>
        db.Database.SqlQuery<int>($"""SELECT pg_backend_pid() AS "Value" """).SingleAsync(ct);

    private static Task<bool> HasIncomingRuleAsync(AdvDbContext db, int id, CancellationToken ct) =>
        db.Database.SqlQuery<int>($"""
            SELECT 1 AS "Value" FROM adv_prerequisite_rules WHERE "RequiredCourseId" = {id}
            """).AnyAsync(ct);

    private static Task<bool> CourseExistsAsync(CrsDbContext db, int id, CancellationToken ct) =>
        db.Database.SqlQuery<int>($"""
            SELECT 1 AS "Value" FROM crs_courses WHERE "Id" = {id}
            """).AnyAsync(ct);

    private static async Task WaitForLockAsync(NpgsqlConnection admin, int pid, int lockNamespace, int courseId,
        CancellationToken ct)
    {
        await using var query = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM pg_locks WHERE pid = $1 AND locktype = 'advisory' AND NOT granted
                    AND classid::bigint = $2 AND objid::bigint = $3 AND objsubid = 2
            )
            """, admin);
        query.Parameters.AddWithValue(pid);
        query.Parameters.AddWithValue((long)lockNamespace);
        query.Parameters.AddWithValue((long)courseId);
        while (!(bool)(await query.ExecuteScalarAsync(ct))!)
            await Task.Delay(TimeSpan.FromMilliseconds(25), ct);
    }
}
