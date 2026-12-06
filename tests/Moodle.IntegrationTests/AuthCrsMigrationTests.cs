using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Infrastructure.Auth;
using Moodle.Infrastructure.Courses;
using Moodle.Infrastructure.DataMigration;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Moodle.IntegrationTests;

/// <summary>WBS-4: AUTH/CRS aktarım adımları (kullanıcı, rol, kategori, ders, bölüm, kayıt) gerçek Postgres'te.</summary>
public sealed class AuthCrsMigrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder("postgres:17").Build();
    public Task InitializeAsync() => _pg.StartAsync();
    public Task DisposeAsync() => _pg.DisposeAsync().AsTask();

    private const string Hash = "$6$rounds=5000$saltsalt$abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz0123456789ab";

    private const string SourceSql = $"""
        CREATE TEMP TABLE m_user (id bigint, username text, password text, firstname text, lastname text, email text,
            suspended smallint, deleted smallint, auth text, confirmed smallint);
        CREATE TEMP TABLE m_config (name text, value text);
        CREATE TEMP TABLE m_role (id bigint, shortname text);
        CREATE TEMP TABLE m_context (id bigint, contextlevel int, instanceid bigint);
        CREATE TEMP TABLE m_role_assignments (id bigint, roleid bigint, contextid bigint, userid bigint);
        CREATE TEMP TABLE m_course_categories (id bigint, name text, parent bigint, depth int);
        CREATE TEMP TABLE m_course (id bigint, category bigint, fullname text, shortname text, idnumber text,
            visible smallint, startdate bigint, enddate bigint);
        CREATE TEMP TABLE m_course_sections (id bigint, course bigint, section int, name text);
        CREATE TEMP TABLE m_enrol (id bigint, courseid bigint);
        CREATE TEMP TABLE m_user_enrolments (id bigint, enrolid bigint, userid bigint, status smallint,
            timestart bigint, timeend bigint, timecreated bigint, modifierid bigint, timemodified bigint);

        INSERT INTO m_user VALUES
          (1,'guest','','Guest','user','root@localhost',0,0,'manual',1),
          (2,'admin','{Hash}','Admin','User','admin@x.org',0,0,'manual',1),
          (3,'ogretmen1','{Hash}','Ali','Hoca','o1@x.org',0,0,'manual',1),
          (4,'ogrenci1','$2y$10$abcdefghijklmnopqrstuuABCDEFGHIJKLMNOPQRSTUVWXYZ01234','Ayşe','Öğrenci','',0,0,'manual',1),
          (5,'eski','{Hash}','Eski','Kişi','e@x.org',1,1,'nologin',1);
        INSERT INTO m_config VALUES ('siteadmins','2');
        INSERT INTO m_role VALUES (1,'manager'),(3,'editingteacher'),(4,'teacher'),(5,'student'),(9,'coursecreator');
        INSERT INTO m_context VALUES (1,10,0),(50,50,10),(51,50,11);
        INSERT INTO m_role_assignments VALUES (1,1,1,3),(2,9,1,4),(3,3,50,3),(4,5,50,4),(5,4,50,4),(6,5,51,4);
        INSERT INTO m_course_categories VALUES (1,'Fen',0,1),(2,'Bilgisayar',1,2);
        INSERT INTO m_course VALUES (1,0,'Site','site','',1,0,0),
          (10,2,'Algoritma','ALG101','A-1',1,1700000000,0),(11,1,'Fizik','FIZ101','',0,0,0);
        INSERT INTO m_course_sections VALUES (100,1,0,''),(101,10,0,''),(102,10,1,'Giriş'),(103,11,1,'');
        INSERT INTO m_enrol VALUES (1,10),(2,10),(3,11);
        INSERT INTO m_user_enrolments VALUES (1,1,3,0,0,0,1600000000,2,1600000000),(2,1,4,0,0,0,1600000001,0,1600000001),
          (3,2,4,0,0,0,1600000002,2,1600000002),(4,3,4,1,1700000000,1800000000,1600000003,3,1650000000);
        """;

    [Fact]
    public async Task Adimlar_aktarir_ayni_veriyle_ikinci_kosuda_eklemez_ve_sectionsi_esler()
    {
        var cs = _pg.GetConnectionString();
        await using (var a = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseNpgsql(cs).Options))
            await a.Database.MigrateAsync();
        await using (var c = new CrsDbContext(new DbContextOptionsBuilder<CrsDbContext>().UseNpgsql(cs).Options))
            await c.Database.MigrateAsync();

        await using var source = new NpgsqlConnection(cs);
        await source.OpenAsync();
        await using (var cmd = new NpgsqlCommand(SourceSql, source)) await cmd.ExecuteNonQueryAsync();

        await using var ds = NpgsqlDataSource.Create(cs);
        var map = new NpgsqlIdMap(ds);
        await map.EnsureCreatedAsync(default);
        await using var services = new ServiceCollection()
            .AddDbContext<AuthDbContext>(o => o.UseNpgsql(cs))
            .AddDbContext<CrsDbContext>(o => o.UseNpgsql(cs))
            .AddAuthCrsMigration().BuildServiceProvider();
        var runner = new MigrationRunner(services.GetServices<IMigrationStep>());

        // Deneme: hiçbir şey yazılmaz, ama sonraki adımlar eşlemeyi görür.
        var dry = await runner.RunAsync(new(source, new DryRunIdMap(map), true, services), default);
        Assert.True(dry.Success, dry.ToMarkdown());
        Assert.False(await map.AnyAsync(default));
        await using var chk = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseNpgsql(cs).Options);
        Assert.Equal(0, await chk.Users.CountAsync());
        Assert.Equal(3, Step(dry, "crs.sections").Inserted); // dry-run'da da eşleme zinciri çalışır

        var first = await runner.RunAsync(new(source, map, false, services), default);
        Assert.True(first.Success, first.ToMarkdown());
        Assert.Equal(4, Step(first, "auth.users").Inserted);       // guest hariç
        Assert.Equal(2, Step(first, "crs.categories").Inserted);
        Assert.Equal(2, Step(first, "crs.courses").Inserted);      // site dersi hariç
        Assert.Equal(3, Step(first, "crs.sections").Inserted);     // 100 (site dersi) atlanır
        Assert.Equal(3, Step(first, "crs.enrolments").Inserted);   // kayıt #3 aynı çiftin 2. yöntemi, atlanır
        Assert.Equal(103, await map.FindAsync("crs.sections", 103, default));

        await using var crs = new CrsDbContext(new DbContextOptionsBuilder<CrsDbContext>().UseNpgsql(cs).Options);
        var enrolments = await crs.Enrolments.AsNoTracking().OrderBy(e => e.Id).ToListAsync();
        Assert.Equal([1, 2, 4], enrolments.Select(e => e.Id).ToArray());
        Assert.Equal("EditingTeacher", enrolments.Single(e => e.Id == 1).Role);
        Assert.Equal("Teacher", enrolments.Single(e => e.Id == 2).Role); // student + teacher → en yüksek
        Assert.Equal("Student", enrolments.Single(e => e.Id == 4).Role);
        Assert.True(enrolments.Single(e => e.Id == 4).Suspended);
        // EnrolledBy ← modifierid (0 → null), EnrolledAt ← timecreated
        Assert.Equal(2, enrolments.Single(e => e.Id == 1).EnrolledBy);
        Assert.Null(enrolments.Single(e => e.Id == 2).EnrolledBy);
        Assert.Equal(3, enrolments.Single(e => e.Id == 4).EnrolledBy);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1600000000), enrolments.Single(e => e.Id == 1).EnrolledAt);
        var enrolLost = Step(first, "crs.enrolments").LostInfo;
        Assert.Contains(enrolLost, l => l.StartsWith("1 kayıtta modifierid 0"));
        Assert.Contains(enrolLost, l => l.StartsWith("1 kayıt oluşturulduktan sonra değiştirilmiş"));
        Assert.Equal("Genel", (await crs.Sections.SingleAsync(s => s.Id == 101)).Name);
        Assert.Equal("Bölüm 1", (await crs.Sections.SingleAsync(s => s.Id == 103)).Name);

        var users = await chk.Users.AsNoTracking().OrderBy(u => u.Id).ToListAsync();
        Assert.Equal([2, 3, 4, 5], users.Select(u => u.Id).ToArray());
        Assert.Equal(Hash, users[0].PasswordHash);
        Assert.Null(users.Single(u => u.Id == 4).PasswordHash);
        Assert.True(users.Single(u => u.Id == 4).RequirePasswordChange);
        Assert.True(users.Single(u => u.Id == 5).Deleted && users.Single(u => u.Id == 5).Suspended);
        var roles = await (from ur in chk.UserRoles join r in chk.Roles on ur.RoleId equals r.Id select new { ur.UserId, r.Name }).ToListAsync();
        Assert.Contains(roles, x => x.UserId == 2 && x.Name == "SiteAdmin");
        Assert.Contains(roles, x => x.UserId == 3 && x.Name == "Manager");

        // Kimlik sayaçları ilerletildi: yeni kayıt çakışmadan eklenebilir.
        crs.Sections.Add(new Moodle.Domain.Courses.CourseSection { CourseId = 10, Name = "Yeni" });
        await crs.SaveChangesAsync();

        // İkinci koşu: aynı veriyle hiçbir şey eklenmez/güncellenmez, parola ezilmez.
        await using (var upd = new NpgsqlCommand("UPDATE \"AspNetUsers\" SET \"PasswordHash\"='yeni-identity-ozeti' WHERE \"Id\"=3", ds.CreateConnection().Also(c => c.Open())))
            await upd.ExecuteNonQueryAsync();
        var second = await runner.RunAsync(new(source, map, false, services), default);
        Assert.True(second.Success, second.ToMarkdown());
        foreach (var s in second.Steps) { Assert.Equal(0, s.Result.Inserted); Assert.Equal(0, s.Result.Updated); }
        Assert.Equal("yeni-identity-ozeti", (await chk.Users.AsNoTracking().SingleAsync(u => u.Id == 3)).PasswordHash);

        // Kaynakta değişiklik: güncellenir.
        await using (var change = new NpgsqlCommand("UPDATE m_course SET fullname='Algoritmalar' WHERE id=10; UPDATE m_user SET lastname='Prof' WHERE id=3;", source))
            await change.ExecuteNonQueryAsync();
        var third = await runner.RunAsync(new(source, map, false, services), default);
        Assert.Equal(1, Step(third, "crs.courses").Updated);
        Assert.Equal(1, Step(third, "auth.users").Updated);
    }

    [Fact]
    public async Task EnrolledBy_bos_olan_eski_aktarim_kaydi_yeniden_kosuda_doldurulur_dolu_deger_ezilmez()
    {
        var cs = _pg.GetConnectionString();
        await using (var a = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseNpgsql(cs).Options))
            await a.Database.MigrateAsync();
        await using (var c = new CrsDbContext(new DbContextOptionsBuilder<CrsDbContext>().UseNpgsql(cs).Options))
            await c.Database.MigrateAsync();
        await using var source = new NpgsqlConnection(cs);
        await source.OpenAsync();
        await using (var cmd = new NpgsqlCommand(SourceSql, source)) await cmd.ExecuteNonQueryAsync();
        await using var ds = NpgsqlDataSource.Create(cs);
        var map = new NpgsqlIdMap(ds);
        await map.EnsureCreatedAsync(default);
        await using var services = new ServiceCollection()
            .AddDbContext<AuthDbContext>(o => o.UseNpgsql(cs))
            .AddDbContext<CrsDbContext>(o => o.UseNpgsql(cs))
            .AddAuthCrsMigration().BuildServiceProvider();
        var runner = new MigrationRunner(services.GetServices<IMigrationStep>());
        Assert.True((await runner.RunAsync(new(source, map, false, services), default)).Success);

        // Eski kodla aktarılmış gibi: #1 boş, #4 elle değiştirilmiş.
        await using (var upd = new NpgsqlCommand(
            "UPDATE crs_enrolments SET \"EnrolledBy\" = NULL WHERE \"Id\" = 1; UPDATE crs_enrolments SET \"EnrolledBy\" = 2 WHERE \"Id\" = 4;", ds.CreateConnection().Also(c => c.Open())))
            await upd.ExecuteNonQueryAsync();

        var again = await runner.RunAsync(new(source, map, false, services), default);
        Assert.True(again.Success, again.ToMarkdown());
        Assert.Equal(1, Step(again, "crs.enrolments").Updated);
        await using var crs = new CrsDbContext(new DbContextOptionsBuilder<CrsDbContext>().UseNpgsql(cs).Options);
        Assert.Equal(2, (await crs.Enrolments.AsNoTracking().SingleAsync(e => e.Id == 1)).EnrolledBy);
        Assert.Equal(2, (await crs.Enrolments.AsNoTracking().SingleAsync(e => e.Id == 4)).EnrolledBy);
    }

    [Fact]
    public async Task Yinelenen_kisa_ad_hedefe_hicbir_sey_yazmadan_hata_verir()
    {
        var cs = _pg.GetConnectionString();
        await using (var c = new CrsDbContext(new DbContextOptionsBuilder<CrsDbContext>().UseNpgsql(cs).Options))
            await c.Database.MigrateAsync();
        await using var source = new NpgsqlConnection(cs);
        await source.OpenAsync();
        await using (var cmd = new NpgsqlCommand("""
            CREATE TEMP TABLE m_course_categories (id bigint, name text, parent bigint, depth int);
            CREATE TEMP TABLE m_course (id bigint, category bigint, fullname text, shortname text, idnumber text, visible smallint, startdate bigint, enddate bigint);
            INSERT INTO m_course_categories VALUES (1,'Fen',0,1);
            INSERT INTO m_course VALUES (10,1,'A','X1','',1,0,0),(11,1,'B','X1','',1,0,0);
            """, source)) await cmd.ExecuteNonQueryAsync();
        await using var ds = NpgsqlDataSource.Create(cs);
        var map = new NpgsqlIdMap(ds); await map.EnsureCreatedAsync(default);
        await using var services = new ServiceCollection().AddDbContext<CrsDbContext>(o => o.UseNpgsql(cs)).BuildServiceProvider();
        var runner = new MigrationRunner([new Moodle.Infrastructure.DataMigration.Crs.CrsCategoriesStep(), new Moodle.Infrastructure.DataMigration.Crs.CrsCoursesStep()]);
        var report = await runner.RunAsync(new(source, map, false, services), default);
        Assert.False(report.Success);
        Assert.Equal(0, Step(report, "crs.courses").Inserted);
        await using var crs = new CrsDbContext(new DbContextOptionsBuilder<CrsDbContext>().UseNpgsql(cs).Options);
        Assert.False(await crs.Courses.AnyAsync());
    }

    private static MigrationStepResult Step(MigrationReport r, string name) => r.Steps.Single(s => s.Name == name).Result;
}

file static class Ext { public static T Also<T>(this T x, Action<T> a) { a(x); return x; } }
