using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.DataMigration;
using Moodle.Infrastructure.DataMigration;

namespace Moodle.UnitTests.Migration;

public class AuthCrsPlanTests
{
    [Fact]
    public void Auth_ve_Crs_adimlari_gecerli_siraya_girer_ve_sections_coursesten_sonra_gelir()
    {
        var steps = new ServiceCollection().AddAuthCrsMigration().BuildServiceProvider().GetServices<IMigrationStep>();
        var order = new MigrationRunner(steps).Plan().Select(s => s.Name).ToList();
        Assert.True(order.IndexOf("crs.courses") < order.IndexOf("crs.sections"));
        Assert.True(order.IndexOf("auth.users") < order.IndexOf("crs.enrolments"));
        Assert.True(order.IndexOf("crs.categories") < order.IndexOf("crs.courses"));
    }
}
