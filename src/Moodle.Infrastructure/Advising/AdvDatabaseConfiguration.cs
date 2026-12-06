using Microsoft.EntityFrameworkCore;
using Moodle.Infrastructure.Persistence;

namespace Moodle.Infrastructure.Advising;

/// <summary>
/// ADV bağlantı dizesi. K1: ADV kontenjan kilidi PostgreSQL danışma kilidi olduğundan ADV ile CRS aynı
/// veritabanını kullanmalıdır; varsayılanlar (ConnectionStrings__Default) bunu sağlar.
/// Öncelik: ADV_CONNECTION_STRING, sonra ConnectionStrings__Default. Kodda yedek kimlik bilgisi yoktur;
/// ikisi de eksik ya da boşsa değer içermeyen bir hata verilir.
/// </summary>
internal static class AdvDatabaseConfiguration
{
    internal const string ModuleVariable = "ADV_CONNECTION_STRING";
    internal const string SharedVariable = "ConnectionStrings__Default";

    internal const string MissingMessage =
        $"ADV veritabanı bağlantı dizesi yapılandırılmamış. {ModuleVariable} veya {SharedVariable} " +
        "ortam değişkenini ayarlayın (EF tasarım zamanı araçları için de gereklidir).";

    private static readonly UnconfiguredConnectionInterceptor Unconfigured = new(() => MissingMessage);

    /// <summary>EF tasarım zamanı için katı: yapılandırma eksikse hemen hata verir.</summary>
    internal static string ConnectionString => Resolve(Environment.GetEnvironmentVariable);

    internal static string Resolve(Func<string, string?> getVariable) =>
        TryResolve(getVariable) ?? throw new InvalidOperationException(MissingMessage);

    /// <summary>
    /// Çalışma zamanı kaydı: yapılandırma eksikse AdvDbContext yine oluşturulur (veritabanına inmeden reddedilen
    /// istekler etkilenmez); hata ilk gerçek bağlantı açılışında verilir.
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
