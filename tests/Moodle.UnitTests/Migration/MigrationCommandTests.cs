using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Infrastructure.Advising;
using Moodle.Infrastructure.Auth;
using Moodle.Infrastructure.Courses;
using Moodle.Migration;

namespace Moodle.UnitTests.Migration;

/// <summary>Aktarım aracının komut satırı girişi ve adım kaydı (veritabanı gerekmez).</summary>
public class MigrationCommandTests
{
    [Theory]
    [InlineData]
    [InlineData("--source", "Host=eski")]
    [InlineData("--target", "Host=yeni")]
    public void Kaynak_veya_hedef_eksikse_arac_2_koduyla_cikar(params string[] args)
    {
        var exitCode = typeof(MigrationSteps).Assembly.EntryPoint!.Invoke(null, [args]);

        Assert.Equal(2, exitCode);
    }

    [Fact]
    public void Register_auth_crs_ve_adv_adimlarini_hedef_baglantisiyla_kaydeder()
    {
        const string target = "Host=hedef.invalid;Database=yeni";
        var services = new ServiceCollection();

        MigrationSteps.Register(services, target);

        using var provider = services.BuildServiceProvider();
        var names = provider.GetServices<IMigrationStep>().Select(s => s.Name).ToList();
        Assert.Superset(new HashSet<string>
        {
            "auth.users", "auth.roles", "crs.categories", "crs.courses", "crs.sections", "crs.enrolments", "adv.completed_courses"
        }, names.ToHashSet());
        Assert.Equal(names.Count, names.Distinct().Count());

        using var scope = provider.CreateScope();
        DbContext[] contexts =
        [
            scope.ServiceProvider.GetRequiredService<AuthDbContext>(),
            scope.ServiceProvider.GetRequiredService<CrsDbContext>(),
            scope.ServiceProvider.GetRequiredService<AdvDbContext>()
        ];
        Assert.All(contexts, db => Assert.Equal(target, db.Database.GetConnectionString()));
    }
}
