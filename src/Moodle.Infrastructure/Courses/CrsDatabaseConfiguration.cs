using Microsoft.EntityFrameworkCore;
using Moodle.Infrastructure.Persistence;
using Npgsql;

namespace Moodle.Infrastructure.Courses;

internal static class CrsDatabaseConfiguration
{
    private const string ModuleVariable = "CRS_CONNECTION_STRING";
    private const string SharedVariable = "ConnectionStrings__Default";

    private static readonly UnconfiguredConnectionInterceptor Unconfigured =
        new(() => Resolve().Error ?? $"Configure the CRS database using {ModuleVariable} or {SharedVariable}.");

    /// <summary>EF tasarım zamanı için katı: yapılandırma eksik ya da geçersizse hemen hata verir.</summary>
    internal static string ConnectionString
    {
        get
        {
            var (value, error) = Resolve();
            return value ?? throw new InvalidOperationException(error);
        }
    }

    /// <summary>
    /// Çalışma zamanı kaydı: yapılandırma eksik ya da geçersizse DbContext yine oluşturulur (veritabanına
    /// inmeden reddedilen istekler etkilenmez); hata ilk gerçek bağlantı açılışında verilir.
    /// </summary>
    internal static void Configure(DbContextOptionsBuilder options)
    {
        var (value, _) = Resolve();
        if (value is not null)
            options.UseNpgsql(value);
        else
            options.UseNpgsql().AddInterceptors(Unconfigured);
    }

    private static (string? Value, string? Error) Resolve()
    {
        var value = Environment.GetEnvironmentVariable(ModuleVariable);
        var variable = ModuleVariable;
        if (string.IsNullOrWhiteSpace(value))
        {
            variable = SharedVariable;
            value = Environment.GetEnvironmentVariable(variable);
        }

        if (string.IsNullOrWhiteSpace(value))
            return (null, $"Configure the CRS database using {ModuleVariable} or {SharedVariable}.");

        try
        {
            if (!string.IsNullOrWhiteSpace(new NpgsqlConnectionStringBuilder(value).Host))
                return (value, null);
        }
        catch (ArgumentException)
        {
            // Parser exceptions can contain configuration values.
        }

        return (null, $"The CRS connection string in {variable} must be a valid PostgreSQL connection string with a host.");
    }
}
