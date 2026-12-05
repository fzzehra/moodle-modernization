using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.Abstractions;
using Moodle.Infrastructure;
using Moodle.Infrastructure.Fakes;

namespace Moodle.UnitTests;

/// <summary>
/// PLAN'ın ADV arayüzleri (IPrerequisiteQuery, ICapacityQuery, IAdvisorAssignmentQuery) ADV henüz
/// yazılmadığı için yalnızca Fake'lerle karşılanıyor. Diğer Fake/gerçek çiftleriyle (ICurrentUser,
/// IAccessPolicy) aynı desen: useDevelopmentFakes açıkken Fake, kapalıyken (üretim) açıkça hata — asla
/// sessizce uydurma veri dönmez (bkz. DependencyInjection.cs, Zehra/Sinem'in K4 incelemesi).
/// </summary>
public class PlanAdvFakesConfigurationTests
{
    [Fact]
    public void Development_fakes_resolve_the_synthetic_ADV_implementations()
    {
        using var provider = new ServiceCollection().AddInfrastructure(useDevelopmentFakes: true).BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.IsType<FakePrerequisiteQuery>(scope.ServiceProvider.GetRequiredService<IPrerequisiteQuery>());
        Assert.IsType<FakeCapacityQuery>(scope.ServiceProvider.GetRequiredService<ICapacityQuery>());
        Assert.IsType<FakeAdvisorAssignmentQuery>(scope.ServiceProvider.GetRequiredService<IAdvisorAssignmentQuery>());
    }

    [Fact]
    public void Production_without_ADV_fails_fast_instead_of_serving_fake_data()
    {
        using var provider = new ServiceCollection().AddInfrastructure(useDevelopmentFakes: false).BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<IPrerequisiteQuery>());
        Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<ICapacityQuery>());
        Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<IAdvisorAssignmentQuery>());
    }
}
