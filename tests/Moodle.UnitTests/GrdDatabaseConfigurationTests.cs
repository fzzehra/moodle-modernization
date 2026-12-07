using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moodle.Infrastructure;
using Moodle.Infrastructure.Grading;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code): GRD bağlantı dizesi önceliği ve kodda yedek kimlik bilgisi olmaması
/// (SonarCloud S2068 düzeltmesi, K6; AUTH/CRS/ADV ile aynı desen, bkz. AuthDatabaseConfigurationTests).
/// </summary>
public class GrdDatabaseConfigurationTests
{
    private const string Module = "Host=grd-db;Database=grd";
    private const string Shared = "Host=shared-db;Database=shared";

    private static Func<string, string?> Env(string? module, string? shared) => name => name switch
    {
        GrdDatabaseConfiguration.ModuleVariable => module,
        GrdDatabaseConfiguration.SharedVariable => shared,
        _ => null,
    };

    [Fact]
    public void GRD_K6_S2068_Module_specific_connection_string_wins_over_the_shared_one() =>
        Assert.Equal(Module, GrdDatabaseConfiguration.Resolve(Env(Module, Shared)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GRD_K6_S2068_Shared_connection_string_is_used_when_the_module_one_is_missing_or_blank(string? module) =>
        Assert.Equal(Shared, GrdDatabaseConfiguration.Resolve(Env(module, Shared)));

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData(" ", null)]
    public void GRD_K6_S2068_Missing_configuration_fails_with_a_message_naming_only_the_variables(string? module, string? shared)
    {
        var error = Assert.Throws<InvalidOperationException>(() => GrdDatabaseConfiguration.Resolve(Env(module, shared)));

        Assert.Contains(GrdDatabaseConfiguration.ModuleVariable, error.Message);
        Assert.Contains(GrdDatabaseConfiguration.SharedVariable, error.Message);
        Assert.DoesNotContain("Host=", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static GrdDbContext CreateRuntimeContext(Func<string, string?> getVariable)
    {
        var options = new DbContextOptionsBuilder<GrdDbContext>();
        GrdDatabaseConfiguration.Configure(options, getVariable);
        return new GrdDbContext(options.Options);
    }

    [Theory]
    [InlineData(Module, Shared, Module)]
    [InlineData(" ", Shared, Shared)]
    public void GRD_K6_S2068_Runtime_configuration_keeps_the_connection_string_priority(string? module, string? shared, string expected)
    {
        using var db = CreateRuntimeContext(Env(module, shared));
        Assert.Equal(expected, db.Database.GetConnectionString());
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(" ", "")]
    public async Task GRD_K6_S2068_Runtime_context_is_created_without_configuration_and_fails_when_a_connection_opens(
        string? module, string? shared)
    {
        await using var db = CreateRuntimeContext(Env(module, shared));
        await AssertOpeningFailsAsync(db);
    }

    internal static async Task AssertOpeningFailsAsync(GrdDbContext db)
    {
        var errors = new[]
        {
            Assert.Throws<InvalidOperationException>(() => db.Database.OpenConnection()),
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.Database.OpenConnectionAsync()),
            Assert.Throws<InvalidOperationException>(() => db.AssignmentGrades.Any()),
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.AssignmentGrades.AnyAsync()),
        };

        foreach (var error in errors)
        {
            Assert.Equal(GrdDatabaseConfiguration.MissingMessage, error.Message);
            Assert.Null(error.InnerException);
        }
    }
}

[CollectionDefinition(nameof(GrdDatabaseEnvironmentTests), DisableParallelization = true)]
public sealed class GrdDatabaseEnvironmentCollection;

/// <summary>
/// YZ destekli (Claude Code): DI kaydı ortam değişkeni yokken GrdDbContext'i oluşturur, bağlantı açılışında
/// hata verir; EF tasarım zamanı fabrikası katı kalır. Süreç ortamını değiştirdiği için paralel çalışmaz.
/// </summary>
[Collection(nameof(GrdDatabaseEnvironmentTests))]
public sealed class GrdDatabaseEnvironmentTests : IDisposable
{
    private readonly string? _originalModule = Environment.GetEnvironmentVariable(GrdDatabaseConfiguration.ModuleVariable);
    private readonly string? _originalShared = Environment.GetEnvironmentVariable(GrdDatabaseConfiguration.SharedVariable);

    public GrdDatabaseEnvironmentTests() => Configure(null, null);

    [Fact]
    public async Task GRD_K6_S2068_Runtime_registration_resolves_the_context_and_fails_only_when_a_connection_opens()
    {
        using var provider = new ServiceCollection().AddInfrastructure().BuildServiceProvider();
        using var scope = provider.CreateScope();

        await GrdDatabaseConfigurationTests.AssertOpeningFailsAsync(scope.ServiceProvider.GetRequiredService<GrdDbContext>());
    }

    [Fact]
    public void GRD_K6_S2068_Design_time_factory_still_fails_immediately()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new GrdDbContextFactory().CreateDbContext([]));
        Assert.Equal(GrdDatabaseConfiguration.MissingMessage, error.Message);
    }

    public void Dispose() => Configure(_originalModule, _originalShared);

    private static void Configure(string? module, string? shared)
    {
        Environment.SetEnvironmentVariable(GrdDatabaseConfiguration.ModuleVariable, module);
        Environment.SetEnvironmentVariable(GrdDatabaseConfiguration.SharedVariable, shared);
    }
}
