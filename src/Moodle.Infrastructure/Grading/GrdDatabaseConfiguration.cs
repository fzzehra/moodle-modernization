using Microsoft.EntityFrameworkCore;
using Moodle.Infrastructure.Persistence;

namespace Moodle.Infrastructure.Grading;

/// <summary>
/// YZ destekli (Claude Code): GRD bağlantı dizesi. CRS'nin yapılandırması internal olduğundan GRD kendi sınıfını kullanır.
/// Kodda yedek kimlik bilgisi yoktur (SonarCloud S2068; CRS #116, ADV #114 ve AUTH #143 ile aynı düzeltme):
/// GRD_CONNECTION_STRING veya ConnectionStrings__Default ayarlanmadan gerçek bir bağlantı açılmaya çalışılırsa
/// anlaşılır bir hata verir; DbContext'in kendisi (bağlantı açmadan) sorunsuz oluşturulabilir.
/// </summary>
internal static class GrdDatabaseConfiguration
{
    internal const string ModuleVariable = "GRD_CONNECTION_STRING";
    internal const string SharedVariable = "ConnectionStrings__Default";

    internal const string MissingMessage =
        $"GRD veritabanı bağlantı dizesi yapılandırılmamış. {ModuleVariable} veya {SharedVariable} " +
        "ortam değişkenini ayarlayın (EF tasarım zamanı araçları için de gereklidir).";

    private static readonly UnconfiguredConnectionInterceptor Unconfigured = new(() => MissingMessage);

    /// <summary>EF tasarım zamanı için katı: yapılandırma eksikse hemen hata verir.</summary>
    internal static string ConnectionString => Resolve(Environment.GetEnvironmentVariable);

    internal static string Resolve(Func<string, string?> getVariable) =>
        TryResolve(getVariable) ?? throw new InvalidOperationException(MissingMessage);

    /// <summary>
    /// Çalışma zamanı kaydı: yapılandırma eksikse GrdDbContext yine oluşturulur (veritabanına inmeden
    /// reddedilen istekler etkilenmez); hata ilk gerçek bağlantı açılışında verilir.
    /// </summary>
    internal static void Configure(DbContextOptionsBuilder options) => Configure(options, Environment.GetEnvironmentVariable);

    internal static void Configure(DbContextOptionsBuilder options, Func<string, string?> getVariable)
    {
        var value = TryResolve(getVariable);
        if (value is not null)
            options.UseNpgsql(value);
        else
            options.UseNpgsql().AddInterceptors(Unconfigured);
    }

    private static string? TryResolve(Func<string, string?> getVariable)
    {
        foreach (var name in new[] { ModuleVariable, SharedVariable })
        {
            var value = getVariable(name);
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }

        return null;
    }
}
