using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moodle.Domain.Courses;
using Moodle.Infrastructure.Courses;
using Npgsql;
using static Moodle.IntegrationTests.CrsApiTestSupport;

namespace Moodle.IntegrationTests;

/// <summary>
/// YZ destekli (Claude Code): ADV-BR-01 / U-10. Elle kayıtta kaydı yapan kullanıcı ve kayıt zamanı
/// (EnrolledBy/EnrolledAt) yalnızca oluşturma sırasında, sunucu tarafında yazılır; güncellemeler bu bilgiyi
/// değiştirmez; alanlardan önceki kayıtlar geçmiş bilgi uydurulmadan null kalır.
/// </summary>
public sealed class CrsEnrolmentAuditPostgresTests(CrsApiFixture fixture) : IClassFixture<CrsApiFixture>
{
    private static readonly DateTimeOffset Start = new(2026, 9, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2027, 1, 31, 17, 0, 0, TimeSpan.Zero);

    private async Task<(HttpClient Client, Course Course)> CreateCourseForAsync(int userId = 42)
    {
        var client = fixture.CreateFactory(userId: userId).CreateClient();
        var category = await CreateCategoryAsync(client);
        return (client, await CreateCourseAsync(client, category.Id));
    }

    private async Task<CourseEnrolment> StoredAsync(int id)
    {
        await using var db = fixture.Database.CreateContext();
        return await db.Enrolments.AsNoTracking().SingleAsync(x => x.Id == id);
    }

    private static async Task<CourseEnrolment> PatchOkAsync(HttpClient client, string path, object body)
    {
        var response = await client.PatchAsJsonAsync(path, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CourseEnrolment>())!;
    }

    [Fact]
    public async Task ADV_BR_01_Manual_enrolment_records_the_acting_user_and_server_time()
    {
        var (client, course) = await CreateCourseForAsync(userId: 77);
        var path = $"/api/v1/courses/{course.Id}/enrolments";

        var before = DateTimeOffset.UtcNow;
        var response = await client.PostAsJsonAsync(path, new { userId = 501, role = "Student" });
        var after = DateTimeOffset.UtcNow;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CourseEnrolment>())!;
        Assert.Equal(77, created.EnrolledBy); // Oturumdaki kullanıcı, kaydedilen öğrenci değil.
        Assert.NotNull(created.EnrolledAt);
        Assert.InRange(created.EnrolledAt.Value, before.AddMilliseconds(-1), after.AddMilliseconds(1));

        var stored = await StoredAsync(created.Id);
        Assert.Equal(77, stored.EnrolledBy);
        Assert.Equal(created.EnrolledAt, stored.EnrolledAt); // Yanıt veritabanı hassasiyetindedir.

        // Okuma uçları (önbellekli kopya dahil) aynı bilgiyi döndürür.
        for (var i = 0; i < 2; i++)
        {
            var single = (await client.GetFromJsonAsync<CourseEnrolment>($"{path}/{created.Id}"))!;
            Assert.Equal(77, single.EnrolledBy);
            Assert.Equal(created.EnrolledAt, single.EnrolledAt);
            var listed = Assert.Single((await client.GetFromJsonAsync<List<CourseEnrolment>>(path))!);
            Assert.Equal(77, listed.EnrolledBy);
            Assert.Equal(created.EnrolledAt, listed.EnrolledAt);
        }
    }

    /// <summary>U-10: sabit sunucu saati; mikrosaniye altı kısım veritabanı hassasiyetine kırpılmalıdır.</summary>
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly DateTimeOffset ClockNow = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero).AddTicks(1_234_567);
    private static readonly DateTimeOffset ClockNowAtDatabasePrecision = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero).AddTicks(1_234_560);

    [Fact]
    public async Task ADV_BR_01_Manual_enrolment_takes_EnrolledAt_from_the_registered_TimeProvider_at_database_precision()
    {
        using var factory = fixture.CreateFactory(userId: 78).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedClock(ClockNow));
        }));
        using var client = factory.CreateClient();
        var category = await CreateCategoryAsync(client);
        var course = await CreateCourseAsync(client, category.Id);

        var response = await client.PostAsJsonAsync($"/api/v1/courses/{course.Id}/enrolments", new { userId = 511, role = "Student" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CourseEnrolment>())!;
        Assert.Equal((78, ClockNowAtDatabasePrecision), (created.EnrolledBy, created.EnrolledAt));
        var stored = await StoredAsync(created.Id);
        Assert.Equal((78, ClockNowAtDatabasePrecision), (stored.EnrolledBy, stored.EnrolledAt));
    }

    [Fact]
    public async Task ADV_BR_01_Client_cannot_supply_or_change_audit_fields()
    {
        var (client, course) = await CreateCourseForAsync();
        var path = $"/api/v1/courses/{course.Id}/enrolments";

        await AssertErrorAsync(await client.PostAsJsonAsync(path,
            new { userId = 502, enrolledBy = 1, enrolledAt = Start }), HttpStatusCode.BadRequest, "bad_request");
        await using (var db = fixture.Database.CreateContext())
            Assert.False(await db.Enrolments.AnyAsync(x => x.CourseId == course.Id));

        var created = (await (await client.PostAsJsonAsync(path, new { userId = 502 }))
            .Content.ReadFromJsonAsync<CourseEnrolment>())!;
        await AssertErrorAsync(await client.PatchAsJsonAsync($"{path}/{created.Id}",
            new { suspended = true, enrolledBy = 1 }), HttpStatusCode.BadRequest, "bad_request");
        await AssertErrorAsync(await client.PatchAsJsonAsync($"{path}/{created.Id}",
            new { enrolledAt = Start }), HttpStatusCode.BadRequest, "bad_request");

        var stored = await StoredAsync(created.Id);
        Assert.Equal(42, stored.EnrolledBy);
        Assert.Equal(created.EnrolledAt, stored.EnrolledAt);
        Assert.False(stored.Suspended);
    }

    [Fact]
    public async Task ADV_BR_01_Status_role_and_date_updates_keep_the_initial_audit_fields()
    {
        var (client, course) = await CreateCourseForAsync();
        var path = $"/api/v1/courses/{course.Id}/enrolments";
        var created = (await (await client.PostAsJsonAsync(path, new { userId = 503 }))
            .Content.ReadFromJsonAsync<CourseEnrolment>())!;
        var item = $"{path}/{created.Id}";

        // Güncellemeyi başka bir yetkili kullanıcı yapsa da ilk kayıt bilgisi değişmez.
        var otherEditor = fixture.CreateFactory(userId: 99).CreateClient();
        var updated = await PatchOkAsync(otherEditor, item, new { suspended = true });
        updated = await PatchOkAsync(otherEditor, item, new { role = "Teacher" });
        updated = await PatchOkAsync(client, item, new { startsAt = Start, endsAt = End });
        updated = await PatchOkAsync(client, item, new { suspended = false, role = "Student", endsAt = (DateTimeOffset?)null });

        Assert.Equal(42, updated.EnrolledBy);
        Assert.Equal(created.EnrolledAt, updated.EnrolledAt);
        Assert.False(updated.Suspended);
        Assert.Equal("Student", updated.Role);
        Assert.Equal(Start, updated.StartsAt);
        Assert.Null(updated.EndsAt);

        var stored = await StoredAsync(created.Id);
        Assert.Equal(42, stored.EnrolledBy);
        Assert.Equal(created.EnrolledAt, stored.EnrolledAt);

        await using var db = fixture.Database.CreateContext();
        var createdFields = await db.Database.SqlQuery<string>($"""
            SELECT f AS "Value" FROM crs_events, unnest("ChangedFields") AS f
            WHERE "Kind" = 'enrolment.created' AND "EnrolmentId" = {created.Id}
            """).ToListAsync();
        Assert.Contains("EnrolledBy", createdFields);
        Assert.Contains("EnrolledAt", createdFields);
        var updatedFields = await db.Database.SqlQuery<string>($"""
            SELECT f AS "Value" FROM crs_events, unnest("ChangedFields") AS f
            WHERE "Kind" = 'enrolment.updated' AND "EnrolmentId" = {created.Id}
            """).ToListAsync();
        Assert.NotEmpty(updatedFields);
        Assert.DoesNotContain("EnrolledBy", updatedFields);
        Assert.DoesNotContain("EnrolledAt", updatedFields);
    }

    [Fact]
    public async Task ADV_BR_01_Existing_rows_without_audit_data_stay_null_after_updates()
    {
        var (client, course) = await CreateCourseForAsync();
        int id;
        await using (var db = fixture.Database.CreateContext())
        {
            // Alanlardan önce oluşmuş veya kaynağında bilgi olmayan kayıt (örnek veri yükleyicisiyle aynı yol).
            var legacy = new CourseEnrolment { CourseId = course.Id, UserId = 504, Role = "Student" };
            db.Enrolments.Add(legacy);
            await db.SaveChangesAsync();
            id = legacy.Id;
        }
        var item = $"/api/v1/courses/{course.Id}/enrolments/{id}";

        var updated = await PatchOkAsync(client, item, new { suspended = true, role = "Teacher", startsAt = Start });

        Assert.Null(updated.EnrolledBy);
        Assert.Null(updated.EnrolledAt);
        var stored = await StoredAsync(id);
        Assert.Null(stored.EnrolledBy);
        Assert.Null(stored.EnrolledAt);
        Assert.True(stored.Suspended);
        Assert.Equal("Teacher", stored.Role);
    }

    [Fact]
    public async Task ADV_BR_01_Service_ignores_caller_supplied_audit_values()
    {
        await using var db = fixture.Database.CreateContext();
        var service = new CrsService(db);
        var category = await service.SaveCategoryAsync(new() { Name = "Audit " + Guid.NewGuid() });
        var course = await service.SaveCourseAsync(new()
        {
            CategoryId = category.Id, FullName = "Audit course", ShortName = Guid.NewGuid().ToString()
        });
        var forgedAt = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

        var before = DateTimeOffset.UtcNow;
        var withActor = await service.EnrolAsync(new()
        {
            CourseId = course.Id, UserId = 601, EnrolledBy = 999, EnrolledAt = forgedAt
        }, enrolledByUserId: 5);
        var withoutActor = await service.EnrolAsync(new()
        {
            CourseId = course.Id, UserId = 602, EnrolledBy = 999, EnrolledAt = forgedAt
        });
        var after = DateTimeOffset.UtcNow;

        var first = await StoredAsync(withActor.Id);
        Assert.Equal(5, first.EnrolledBy);
        Assert.InRange(first.EnrolledAt!.Value, before.AddMilliseconds(-1), after.AddMilliseconds(1));
        // Kaydı yapan bilinmiyorsa uydurulmaz; oluşturma zamanı yine gerçek zamandır.
        var second = await StoredAsync(withoutActor.Id);
        Assert.Null(second.EnrolledBy);
        Assert.InRange(second.EnrolledAt!.Value, before.AddMilliseconds(-1), after.AddMilliseconds(1));
    }

    [Fact]
    public async Task ADV_BR_01_Migration_adds_nullable_columns_and_leaves_existing_rows_null()
    {
        string connectionString;
        await using (var admin = fixture.Database.CreateContext())
            connectionString = admin.Database.GetConnectionString()!;
        var databaseName = "crs_audit_upgrade_" + Guid.NewGuid().ToString("N");
        await using (var admin = new NpgsqlConnection(connectionString))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", admin);
            await create.ExecuteNonQueryAsync();
        }
        var upgradeConnection = new NpgsqlConnectionStringBuilder(connectionString) { Database = databaseName }.ConnectionString;
        await using var db = new CrsDbContext(new DbContextOptionsBuilder<CrsDbContext>().UseNpgsql(upgradeConnection).Options);
        var migrator = db.GetService<IMigrator>();

        // Önceki şema: kayıt alanlar eklenmeden önce oluşur.
        await migrator.MigrateAsync("20261121210130_CourseSections");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO crs_categories ("Name") VALUES ('Legacy');
            INSERT INTO crs_courses ("CategoryId", "FullName", "ShortName", "Visible")
                SELECT "Id", 'Legacy course', 'LEGACY', true FROM crs_categories;
            INSERT INTO crs_enrolments ("CourseId", "UserId", "Suspended", "Role")
                SELECT "Id", 701, false, 'Student' FROM crs_courses;
            """);

        await migrator.MigrateAsync();

        var legacy = await db.Enrolments.AsNoTracking().SingleAsync(x => x.UserId == 701);
        Assert.Null(legacy.EnrolledBy);
        Assert.Null(legacy.EnrolledAt);
        var columns = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || is_nullable || ':' || COALESCE(column_default, '') AS "Value"
            FROM information_schema.columns
            WHERE table_name = 'crs_enrolments' AND column_name IN ('EnrolledBy', 'EnrolledAt')
            ORDER BY column_name
            """).ToListAsync();
        Assert.Equal(["EnrolledAt:YES:", "EnrolledBy:YES:"], columns);
    }
}
